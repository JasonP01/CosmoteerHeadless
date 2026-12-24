using System;
using System.IO;
using System.Linq;
using Cosmoteer;
using Cosmoteer.Game;
using Cosmoteer.Game.Multiplayer;
using Cosmoteer.Gui.Multiplayer;
using Cosmoteer.Modes.Career;
using Halfling;
using Halfling.IO;
using Halfling.Logging;

namespace CosmoteerServer;

internal static class SessionService
{
    public static GameRoot? Game => App.Director.States.OfType<GameRoot>().FirstOrDefault();
    public static GameSetupScreen? Setup => App.Director.States.OfType<GameSetupScreen>().FirstOrDefault();

    public static async void Load(Action<string> reply, string path)
    {
        if (Game?.NetManager is MPHostManager host)
        {
            if (!await ShutdownService.TrySave("before-load", 60))
            {
                reply("Couldn't save the current round, not loading.");
                return;
            }
            // The round can end while it saves.
            if (host.IsEnded) reply("The round just ended, use !loadsave again in the lobby.");
            else host.LoadGame(path);
        }
        else if (Setup?._curModeConfigGui is CareerMPModeConfigGui config)
        {
            config._loadGamePath = new AbsolutePath(path);
            config._setLoadGameNameRpc!(config._loadGamePath.FilenameWithoutExtension);
            config.InvokeReadySettingChanged();
            config._clearLoadedGameBtn!.SelfActive = true;
            reply("Save selected. Ready up, then !play.");
        }
        else
        {
            reply("Can't load right now.");
        }
    }

    public static async void Lobby(Action<string> reply)
    {
        if (Game?.NetManager is not MPHostManager host) return;
        if (await ShutdownService.TrySave("lobby", 60))
            host.ReturnToGameSetupScreen(showMessageOnClient: true);
        else
            reply("Couldn't save the round, staying in it.");
    }

    public static void NewGame(Action<string> reply)
    {
        if (Setup?._curModeConfigGui is not CareerMPModeConfigGui config)
        {
            reply("Only in a career lobby.");
            return;
        }
        if (config._loadGamePath is not null) config.OnClearLoadedGameClicked(null, EventArgs.Empty);
        reply("No save selected, this will be a new game.");
    }

    public static async void Save(Action<string> reply, string name)
    {
        if (Game is not { NetManager: MPHostManager } game) return;
        if (ShutdownService.IsSaving)
        {
            reply("Already saving, try again in a moment.");
            return;
        }
        name = string.Join('_', name.Split(Path.GetInvalidFileNameChars())).Trim();
        if (name.Length == 0) name = $"server-{DateTime.Now:yyyy-MM-dd_HH-mm-ss}";
        var saved = await ShutdownService.TrySave(game, name, 120);
        reply(saved ? $"Saved as {name}." : "Save failed, see the server log.");
    }

    public static void Play(Action<string> reply)
    {
        if (Setup is not { } setup) return;
        if (setup._startBtn is { SelfActive: true, SelfInputActive: true })
            setup.OnStartClicked(null, EventArgs.Empty);
        else if (!setup._playersByID[GameApp.Messenger.UniqueID].CanReady)
            reply("Pick a starting ship first with !settings ship <name>, or load a save.");
        else
            reply("Not everyone is ready.");
    }
}
