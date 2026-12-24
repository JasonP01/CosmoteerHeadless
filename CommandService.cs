using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Halfling.Logging;

namespace CosmoteerServer;

internal static partial class CommandService
{
    // Blocked gives the reason a command can't run right now, which also hides it from !help.
    private record Command(string Usage, bool Admin, Action<CommandSource, string[]> Run, bool ConsoleOnly = false,
        Func<CommandSource, string?>? Blocked = null, bool RawText = false);

    private static readonly Dictionary<string, Command> Commands = new(StringComparer.OrdinalIgnoreCase)
    {
        ["help"] = new("!help", false, (s, _) => Help(s)),
        ["claim"] = new("!claim <code>", false, (s, a) => s.Reply(AdminService.Claim(s.Player!.Value, a.FirstOrDefault())),
            Blocked: s => !s.Verified ? "Use that in the game chat; lobby chat can't identify you." : s.IsAdmin ? "You are already an admin." : null),
        ["admin"] = new("!admin <player name>", true, (s, a) => AdminService.Grant(s, a[0]), RawText: true),
        ["unadmin"] = new("!unadmin", true, (s, _) =>
        {
            AdminService.Remove(s.Player!.Value);
            s.Reply("You are no longer an admin.");
        }, Blocked: s => s.IsHost ? "The server itself is always an admin." : null),
        ["tps"] = new("!tps", false, (s, _) => s.Reply(TpsService.Describe()), Blocked: InGame),
        ["say"] = new("!say <text>", true, (s, a) =>
        {
            var text = string.Join(' ', a);
            Logger.Log($"[server] Host: {text}");
            ChatService.Say(text);
        }),
        ["listsaves"] = new("!listsaves", false, (s, _) => SaveService.List(s.Reply)),
        ["loadsave"] = new("!loadsave <number>", true, (s, a) => SaveService.Load(s.Reply, a.FirstOrDefault(), a.ElementAtOrDefault(1) == "force")),
        ["settings"] = new("!settings [key] [value]", false, SettingsService.Run, Blocked: InLobby),
        ["lobby"] = new("!lobby", true, (s, _) => SessionService.Lobby(s.Reply), Blocked: InGame),
        ["play"] = new("!play", true, (s, _) => SessionService.Play(s.Reply), Blocked: InLobby),
        ["newgame"] = new("!newgame", true, (s, _) => SessionService.NewGame(s.Reply), Blocked: InLobby),
        ["savegame"] = new("!savegame [name]", true, (s, a) => SessionService.Save(s.Reply, string.Join(' ', a)), Blocked: InGame),
        ["restartgame"] = new("!restartgame", true, (s, _) => ShutdownService.Restart(s.Reply)),
        ["stop"] = new("stop [force]", true, (s, a) => ShutdownService.Stop(s.Reply, a.FirstOrDefault() == "force"), ConsoleOnly: true),
    };

    private static string? InLobby(CommandSource _) => SessionService.Setup is null ? "Must be in the lobby to use that command." : null;
    private static string? InGame(CommandSource _) => SessionService.Game is null ? "Must be in a game to use that command." : null;

    [GeneratedRegex("\"([^\"]*)\"|(\\S+)")]
    private static partial Regex Token();

    // Chat commands arrive with a "!" prefix; the console may use it or not.
    public static void Run(CommandSource source, string line)
    {
        var parts = Token().Matches(line.Trim().TrimStart('!'))
            .Select(m => m.Groups[1].Success ? m.Groups[1].Value : m.Value).ToArray();
        if (parts.Length == 0 || !Commands.TryGetValue(parts[0], out var command))
        {
            if (parts.Length > 0) source.Reply($"Unknown command '{parts[0]}'. Try !help.");
            return;
        }

        if (command.ConsoleOnly && !source.Console)
        {
            source.Reply("Only the server console can do that.");
            return;
        }

        if (command.Admin && !source.IsAdmin)
        {
            source.Reply("Admins only.");
            return;
        }

        if (command.Blocked?.Invoke(source) is { } reason)
        {
            source.Reply(reason);
            return;
        }

        try
        {
            command.Run(source, command.RawText ? [line.Trim().TrimStart('!').TrimStart()[parts[0].Length..].Trim()] : parts[1..]);
        }
        catch (Exception e)
        {
            Logger.Log($"[server] {command.Usage} failed: {e}");
            source.Reply("Command failed, see the server log.");
        }
    }

    private static void Help(CommandSource source) =>
        source.Reply(string.Join(", ", Commands.Values.Where(c => (source.IsAdmin || !c.Admin) && (source.Console || !c.ConsoleOnly) && c.Blocked?.Invoke(source) is null).Select(c => c.Usage)));
}
