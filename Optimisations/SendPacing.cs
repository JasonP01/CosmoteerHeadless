using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Halfling.Network;
using Halfling.Timing;

namespace CosmoteerOptimisations;

// The game resends unconfirmed data after 100 ms at most, before a distant player can even confirm it, so saves go out
// several times over and choke the connection. Large transfers instead wait for the player's real ping before resending,
// and each player gets their own speed that rises until their connection shows strain.
[HarmonyPatch(typeof(NetworkMessenger))]
internal static class SendPacing
{
    private const double MinRate = 60_000, MaxRate = 4_000_000;
    // Sent at once, this still fits in the receiving PC's default 64 KB network buffer.
    private const double MaxBurst = 48_000;
    private const int BulkMessages = 64, BulkBytes = 64_000;

    private sealed class Pace
    {
        public bool Bulk, Strained;
        public double Rate = 500_000, Budget, LastTime, NextAdjust, ResendDelay;
        public int Sent, Resent;
    }

    private static readonly ConditionalWeakTable<NetworkMessenger.SessionState, Pace> Paces = new();

    [HarmonyPatch("SendPackets"), HarmonyPrefix]
    private static bool SendPackets(NetworkMessenger __instance)
    {
        double now = __instance.ClockTime;
        var sessions = __instance._sessions.ToArray();
        Random.Shared.Shuffle(sessions);
        foreach (var (id, session) in sessions)
        {
            var pace = Paces.GetOrCreateValue(session);
            pace.Bulk = session.Connection != null && session.OutgoingQueue.Count >= BulkMessages
                && session.OutgoingQueue.Sum(m => m.Data!.Length) >= BulkBytes;
            if (pace.Bulk) Update(pace, session.Connection!, now);
            pace.LastTime = now;

            var next = __instance.GetSendableMessage(session.OutgoingQueue.First);
            while (next != null && (!pace.Bulk || pace.Budget > 0))
            {
                var resend = next.Value.DontSendUntil > Time.Zero;
                var before = session.TotalBytesSent;
                next = __instance.SendPacket(id, session, next);
                pace.Budget -= session.TotalBytesSent - before;
                pace.Sent++;
                if (resend) pace.Resent++;
            }
        }
        return false;
    }

    [HarmonyPatch("GetResendDelay"), HarmonyPostfix]
    private static void GetResendDelay(NetworkMessenger.SessionState ss, ref Time __result)
    {
        if (Paces.TryGetValue(ss, out var pace) && pace.Bulk) __result = pace.ResendDelay;
    }

    private static void Update(Pace pace, NetworkMessenger.InternalRemoteConnection connection, double now)
    {
        var pings = PingStats.For(connection);
        // A ping still on its way says more about the current delay than the last one that returned.
        var ping = connection.HasReceivedPingReturn ? pings.Average : Math.Max(pings.Average, now - connection.LastPingSentTime);
        pace.ResendDelay = Math.Clamp(ping + 4 * pings.Deviation + 0.05, 0.1, 3);
        pace.Budget = Math.Min(pace.Budget + pace.Rate * Math.Min(now - pace.LastTime, 0.1), MaxBurst);

        if (now < pace.NextAdjust) return;
        if (pace.Resent > 5 && pace.Resent > pace.Sent * 0.1) (pace.Rate, pace.Strained) = (pace.Rate * 0.7, true);
        else if (ping > pings.Lowest * 1.5 + 0.06) (pace.Rate, pace.Strained) = (pace.Rate * 0.8, true);
        else pace.Rate *= pace.Strained ? 1.15 : 2;
        pace.Rate = Math.Clamp(pace.Rate, MinRate, MaxRate);
        pace.Sent = pace.Resent = 0;
        pace.NextAdjust = now + Math.Max(pings.Average, 0.1);
    }
}
