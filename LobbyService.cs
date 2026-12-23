using System;
using Cosmoteer;
using Cosmoteer.Gui;
using Cosmoteer.Gui.Multiplayer;
using HarmonyLib;
using Halfling;
using Halfling.Logging;

namespace CosmoteerServer;

[HarmonyPatch(typeof(GameApp), nameof(GameApp.OnGameBooted))]
internal static class LobbyService
{
    private static void Postfix()
    {
        StartupSettings.Apply();
        App.Director.FrameEnded += Host;
        ConsoleService.Start();
        TpsService.Start();
    }

    private static void Host(object? sender, EventArgs e)
    {
        App.Director.FrameEnded -= Host;
        if (App.Director.PeekState() is not TitleScreen title)
        {
            Logger.Log("[server] not on the title screen, not hosting");
            return;
        }

        GameApp.InitializeNetworking();
        var lobby = new LanLobbyScreen(title.Background.Clone(showLogoShip: false));
        App.Director.PushState(lobby);
        lobby.OnHostClicked();
        AdminService.Init();
        Logger.Log("[server] LAN lobby open");
        _ = ShutdownService.Resume();
    }
}
