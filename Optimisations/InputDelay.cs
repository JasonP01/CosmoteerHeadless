using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.CompilerServices;
using Cosmoteer.Game.Multiplayer;
using HarmonyLib;
using Halfling.Network;

namespace CosmoteerOptimisations;

// Everyone's commands run a fixed time after they are given, long enough to reach every player first; a late one freezes the round.
// The game sizes that time by the two players with the lowest ping, so one nearby player makes it too short for distant ones,
// and it leaves no room for lag spikes. This uses the two most distant players and adds the lateness seen in recent freezes.
internal sealed class InputDelay
{
    // Longer freezes are a player loading or saving, which no delay can hide.
    private const double LongestLag = 1;
    private const double MaxSpike = 0.5, Margin = 0.05, ForgetPerSecond = 0.1 / 60;
    // This many in ten seconds, with the delay already raised, means a PC that cannot keep up; more delay would only slow commands.
    private const int TooManyFreezes = 20;
    private readonly Queue<double> _freezes = new();
    private double _spike, _lastTime;

    // Commands travel through the server, so the longest route is between the two most distant players.
    public int Calculate(IEnumerable<RemoteConnection> connections, double now, int min, int max, float ticksPerSecond)
    {
        _spike = Math.Max(0, _spike - (now - _lastTime) * ForgetPerSecond);
        _lastTime = now;
        while (_freezes.TryPeek(out var time) && time < now - 10) _freezes.Dequeue();
        if (_freezes.Count > TooManyFreezes) _spike = 0;
        var pings = connections.Select(PingStats.For).ToArray();
        if (pings.Length == 0) return min;
        var route = pings.Select(p => p.Lowest / 2).OrderDescending().Take(2).Sum();
        _spike = Math.Max(_spike, Math.Min(pings.Max(p => p.Percentile(0.9) - p.Lowest), MaxSpike));
        return Math.Clamp((int)Math.Ceiling((route + _spike + Margin) * ticksPerSecond), min, max);
    }

    public void Froze(double seconds)
    {
        if (seconds > LongestLag) return;
        _freezes.Enqueue(_lastTime);
        _spike = Math.Min(_spike + seconds, MaxSpike);
    }

    private static readonly ConditionalWeakTable<BaseMPManager, InputDelay> All = new();
    private long? _frozenSince;

    [HarmonyPatch(typeof(MPHostManager), "CalculateInputTickDelay")]
    private static class CalculatePatch
    {
        private static bool Prefix(MPHostManager __instance, ref int __result)
        {
            var rules = __instance.Rules;
            __result = All.GetOrCreateValue(__instance).Calculate(__instance._connections, Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency,
                rules.MinInputTickDelay, rules.MaxInputTickDelay, rules.InputTicksPerSecond);
            return false;
        }
    }

    [HarmonyPatch(typeof(BaseMPManager), "IsReadyForTick")]
    private static class FreezePatch
    {
        private static void Postfix(BaseMPManager __instance, bool __result)
        {
            if (__instance is not MPHostManager) return;
            var delay = All.GetOrCreateValue(__instance);
            if (!__result)
            {
                delay._frozenSince ??= Stopwatch.GetTimestamp();
            }
            else if (delay._frozenSince is { } since)
            {
                delay._frozenSince = null;
                delay.Froze(Stopwatch.GetElapsedTime(since).TotalSeconds);
            }
        }
    }
}
