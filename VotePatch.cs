using Cosmoteer.Game;
using Cosmoteer.Game.Multiplayer;
using Cosmoteer.Gui.Multiplayer;
using Cosmoteer.Ships.Commands;
using HarmonyLib;

namespace CosmoteerServer;

[HarmonyPatch(typeof(VoteWindow), nameof(VoteWindow.ShowVote))]
internal static class VotePatch
{
    private static void Postfix(GameRoot game, CommandID voteID)
    {
        if (game.NetManager is MPHostManager)
            game.NetManager.EnqueueInput(new VoteWindow.MPPlayerVoteInput(voteID, true));
    }
}
