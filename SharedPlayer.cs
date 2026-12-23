using Cosmoteer.Modes.Career;
using HarmonyLib;

namespace CosmoteerServer;

// Career "teams" are separate players; everyone shares Player 1 with the host.
[HarmonyPatch(typeof(CareerMPModeConfigGui))]
internal static class SharedPlayer
{
    [HarmonyPostfix, HarmonyPatch(nameof(CareerMPModeConfigGui.GetNewPlayerTeam))]
    private static void NewPlayerTeam(ref int __result) => __result = 0;

    [HarmonyPostfix, HarmonyPatch(nameof(CareerMPModeConfigGui.CanPlayerJoinTeam))]
    private static void CanJoin(int team, ref bool __result) => __result = team == 0;
}
