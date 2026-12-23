using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Halfling.Network;

namespace CosmoteerOptimisations;

// Ping history per player. The game only keeps an average, which hides lag spikes.
internal sealed class PingStats
{
    private const double Window = 30;
    private static readonly ConditionalWeakTable<RemoteConnection, PingStats> All = new();
    private readonly Queue<(double Time, double Ping)> _samples = new();

    public double Average { get; private set; } = 0.2;
    public double Deviation { get; private set; } = 0.05;
    public double Lowest { get; private set; } = 0.2;

    public static PingStats For(RemoteConnection connection) => All.GetOrCreateValue(connection);

    public double Percentile(double fraction)
    {
        if (_samples.Count == 0) return Average;
        var sorted = _samples.Select(s => s.Ping).Order().ToArray();
        return sorted[(int)((sorted.Length - 1) * fraction)];
    }

    private void Add(double time, double ping)
    {
        if (_samples.Count == 0) (Average, Deviation) = (ping, ping / 4);
        Deviation += (Math.Abs(ping - Average) - Deviation) / 4;
        Average += (ping - Average) / 8;
        _samples.Enqueue((time, ping));
        while (_samples.Peek().Time < time - Window) _samples.Dequeue();
        Lowest = _samples.Min(s => s.Ping);
    }

    [HarmonyPatch(typeof(NetworkMessenger.InternalRemoteConnection), nameof(NetworkMessenger.InternalRemoteConnection.ReceivePingReturn))]
    private static class Patch
    {
        private static void Postfix(NetworkMessenger.InternalRemoteConnection __instance, Halfling.Timing.Time elapsed) =>
            For(__instance).Add(__instance.LocalMessenger.ClockTime, elapsed);
    }
}
