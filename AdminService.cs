using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using Cosmoteer;
using Cosmoteer.Game.Multiplayer;
using Cosmoteer.Gui.Multiplayer;
using HarmonyLib;
using Halfling.Logging;
using Halfling.Network;

namespace CosmoteerServer;

// Admins last until they leave or the server closes. They are tracked by connection: a LAN player key is only an IP address, which players can share.
internal static class AdminService
{
    private static readonly HashSet<MessengerID> Admins = [];
    private static string _code = "";

    public static void Init() => NewCode();

    public static bool IsAdmin(MessengerID player) => Admins.Contains(player);

    public static string Claim(MessengerID player, string? code)
    {
        if (code != _code) return "Wrong code.";
        Admins.Add(player);
        NewCode();
        return "You are now an admin.";
    }

    public static void Grant(CommandSource source, string name)
    {
        if (name.Length == 0)
        {
            source.Reply("Usage: !admin <exact player name>");
            return;
        }
        // The game shortens names to 20 characters, so do the same to what was typed.
        name = TextUtils.SanitizePlayerName(name);
        var matches = Players().Where(p => p.Name == name).ToList();
        if (matches.Count == 0)
        {
            var names = string.Join(", ", Players().Select(p => p.Name));
            source.Reply($"No player named '{name}'. {(names.Length > 0 ? $"Players: {names}" : "Nobody else is connected.")}");
        }
        else if (matches.Count > 1) source.Reply($"{matches.Count} players are named '{name}', so one of them has to rename first.");
        else if (!Admins.Add(matches[0].ID)) source.Reply($"{name} is already an admin.");
        else
        {
            Logger.Log($"[server] {name} is now an admin");
            ChatService.Say($"{name} is now an admin.");
        }
    }

    public static void Remove(MessengerID player) => Admins.Remove(player);

    private static IEnumerable<(MessengerID ID, string Name)> Players()
    {
        var players = SessionService.Game?.NetManager is MPHostManager host
            ? host.Players.Where(p => !p.HasLeftGame).Select(p => (p.PlayerID, p.Name))
            : SessionService.Setup?._playersByID.Values.Where(p => !p.IsAIPlayer).Select(p => (p.PlayerID, p.PlayerName)) ?? [];
        return players.Where(p => p.Item1 != GameApp.Messenger.UniqueID);
    }

    private static void NewCode()
    {
        _code = RandomNumberGenerator.GetInt32(100_000, 1_000_000).ToString();
        Logger.Log($"[server] admin code: {_code}");
    }
}

// The setup screen keeps listening for disconnects while a round is running.
[HarmonyPatch(typeof(GameSetupScreen), nameof(GameSetupScreen.OnClientLeft))]
internal static class ClientLeftPatch
{
    private static void Prefix(ConnectionClosedEventArgs<RemoteConnection> e) => AdminService.Remove(e.Connection.TargetID);
}
