using System.Linq;
using Cosmoteer.Game;
using Cosmoteer.Game.Multiplayer;
using Cosmoteer.Modes.Creative.MPInputs;
using HarmonyLib;

namespace CosmoteerServer;

// A jump waits for everyone in the round, and that includes the server.
[HarmonyPatch(typeof(MPReadyFtlJumpInput), nameof(MPReadyFtlJumpInput.Execute))]
internal static class JumpPatch
{
    private static void Postfix(GameRoot game)
    {
        if (game.NetManager is not MPHostManager host || game.IsDoingNodeJump) return;
        var waiting = game.HumanPlayersByID.Keys.Where(id => !game.PlayersReadyToJump.Contains(id));
        if (waiting.SequenceEqual([host.LocalPlayerID])) host.EnqueueInput(new MPReadyFtlJumpInput());
    }
}
