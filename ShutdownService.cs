using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Cosmoteer;
using Cosmoteer.Game;
using Cosmoteer.Game.Multiplayer;
using Cosmoteer.Modes;
using Halfling;
using Halfling.Logging;

namespace CosmoteerServer;

// Stop and restart: save the round, return to the lobby, then exit. run-server.ps1 relaunches if restart.flag exists.
internal static class ShutdownService
{
    private static string FlagFile => Path.Combine(Paths.RootSavePath, "restart.flag");
    private static string StateFile => Path.Combine(Paths.RootSavePath, "restart-state.txt");

    private static bool _busy, _restart, _stopRequested;
    private static Task<bool>? _saving;

    public static bool IsSaving => _saving is { IsCompleted: false };

    public static void Stop(Action<string> reply, bool force)
    {
        _stopRequested = true;
        _restart = false;
        if (force) _ = ForceStop(reply);
        else if (!_busy) _ = Run(reply);
    }

    public static void Restart(Action<string> reply)
    {
        if (_busy || _stopRequested)
        {
            reply("Already shutting down.");
            return;
        }
        _restart = true;
        _ = Run(reply);
    }

    // Saves the running round, if any, giving up after the timeout. A save already in progress is waited on, not repeated.
    public static async Task<bool> TrySave(string prefix, int seconds)
    {
        if (SessionService.Game is not { NetManager: MPHostManager } game) return true;
        return await TrySave(game, $"{prefix}-{DateTime.Now:yyyy-MM-dd_HH-mm-ss}", seconds);
    }

    public static async Task<bool> TrySave(GameRoot game, string name, int seconds)
    {
        try
        {
            if (_saving is null or { IsCompleted: true }) _saving = Save(game, name);
            var saving = _saving;
            if (await Task.WhenAny(saving, App.Clock.UntilElapsed((float)seconds)) == saving) return await saving;
            Logger.Log($"[server] save timed out after {seconds}s");
        }
        catch (Exception e)
        {
            Logger.Log($"[server] save failed: {e}");
        }
        return false;
    }

    // Backstop for a hung game loop, run off the main thread.
    public static void Watchdog(int seconds, bool restart)
    {
        new Thread(() =>
        {
            Thread.Sleep(TimeSpan.FromSeconds(seconds));
            Logger.Log("[server] shutdown hung, killing the process");
            if (!restart) File.Delete(FlagFile);
            else if (!_stopRequested)
            {
                if (!File.Exists(StateFile)) File.WriteAllText(StateFile, "");
                File.WriteAllText(FlagFile, "");
            }
            Process.GetCurrentProcess().Kill();
        }) { IsBackground = true, Name = "server-watchdog" }.Start();
    }

    private static async Task ForceStop(Action<string> reply)
    {
        reply("Saving (30s limit), then exiting.");
        ChatService.Say("Server stopping...");
        await TrySave("stop", 30);
        File.Delete(FlagFile);
        File.Delete(StateFile);
        Exit();
    }

    private static async Task Run(Action<string> reply)
    {
        _busy = true;
        try
        {
            var notice = _restart ? "Server restarting..." : "Server stopping...";
            reply(notice);
            ChatService.Say(notice);

            var saved = await TrySave(_restart ? "restart" : "stop", _restart ? 60 : 120);
            if (!saved && !_restart)
            {
                Abort(reply, "Save failed, not stopping. 'stop force' exits anyway.");
                return;
            }

            if (SessionService.Game is { NetManager: MPHostManager host })
            {
                host.ReturnToGameSetupScreen(showMessageOnClient: true);
                if (!await Until(() => SessionService.Game is null, 30) && !_restart)
                {
                    Abort(reply, "Saved, but couldn't return to the lobby.");
                    return;
                }
            }

            if (_restart)
            {
                File.WriteAllLines(StateFile, SessionService.Setup is { } setup ? SettingsService.Snapshot(setup) : []);
                File.WriteAllText(FlagFile, "");
            }
            await App.Clock.UntilElapsed(1f);
            if (!_restart)
            {
                File.Delete(FlagFile);
                File.Delete(StateFile);
            }
            Exit();
        }
        catch (Exception e)
        {
            Logger.Log($"[server] shutdown failed: {e}");
            // A restart is often the way out of a broken state, so it goes ahead regardless.
            if (!_restart)
            {
                Abort(reply, "Shutdown failed, see the server log.");
                return;
            }
            File.WriteAllText(FlagFile, "");
            Exit();
        }
    }

    private static void Abort(Action<string> reply, string message)
    {
        _busy = _stopRequested = _restart = false;
        reply(message);
    }

    private static void Exit()
    {
        Logger.Log("[server] exiting");
        App.Director.Exit();
    }

    // Missing in 0.30.3.
    private static readonly MethodInfo? IsIronman = typeof(GameModeManager).GetProperty("IsIronmanModeEnabled")?.GetMethod;
    private static readonly MethodInfo? SaveIronman = typeof(GameRoot).GetMethod("TrySaveIfIronmanAsync");

    private static async Task<bool> Save(GameRoot game, string name)
    {
        if (!game.Mode.AllowSaveGame) return true;
        while (game.IsGameSavingBlocked)
        {
            await App.Clock.UntilElapsed(0.1f);
            // A resync replaces the round, and the old one stays blocked for good.
            if (SessionService.Game is { } current) game = current;
            else if (SessionService.Setup is not null) return false;
        }
        if (IsIronman?.Invoke(game.Mode, null) is true) return await (Task<bool>)SaveIronman!.Invoke(game, [false])!;

        var path = Path.Combine(Paths.SavedGamesFolder, name + ".savedgame");
        var saved = await game._saveHandler.TrySaveAsAsync(path, showSavingDialog: true, showErrorDialog: false)
            && File.Exists(path);
        Logger.Log($"[server] save {(saved ? "written" : "failed")}: {path}");
        return saved;
    }

    // Selects the newest save without starting it, or puts the previous lobby settings back if there is none.
    public static async Task Resume()
    {
        if (!File.Exists(StateFile)) return;
        try
        {
            var state = File.ReadAllLines(StateFile);
            File.Delete(StateFile);
            if (!await Until(() => SessionService.Setup?._curModeConfigGui is not null, 30)) return;

            // Twice: changing the game mode in the first pass rebuilds the other settings.
            for (var pass = 0; pass < 2; pass++)
            {
                SettingsService.Restore(SessionService.Setup!, state);
                await App.Clock.UntilElapsed(0.5f);
            }

            var save = SaveService.Recent(1).FirstOrDefault();
            if (save is not null) SessionService.Load(text => Logger.Log($"[server] > {text}"), save);
            else SettingsService.RestoreShip(SessionService.Setup!, state);
            Logger.Log($"[server] restarted, {(save is null ? "lobby settings restored" : "selected " + Path.GetFileName(save))}");
        }
        catch (Exception e)
        {
            Logger.Log($"[server] restart restore failed: {e}");
        }
    }

    private static async Task<bool> Until(Func<bool> condition, int seconds)
    {
        for (var i = 0; i < seconds * 10; i++)
        {
            if (condition()) return true;
            await App.Clock.UntilElapsed(0.1f);
        }
        return condition();
    }
}
