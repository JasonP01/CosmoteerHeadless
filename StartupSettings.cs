using Cosmoteer;
using Cosmoteer.Backgrounds;
using Halfling;
using Halfling.Logging;
using Halfling.Timing;

namespace CosmoteerServer;

// Applied on every boot; anything not listed here keeps its current value.
internal static class StartupSettings
{
    public static void Apply()
    {
        Settings.PlayerNameOverride = "Host";

        Settings.AutoDisableMods = false;
        Settings.ShowNewsOnStartup = false;
        Settings.ShowNewsAlerts = false;
        Settings.ShowTutorials = false;
        Settings.ShowTipsOnStartup = false;
        Settings.EnableDesyncDebugging = false;
        Settings.AutoPauseOnLostFocus = false;
        Settings.CycleMainMenuBackground = false;

        // Shared by all players; SendPacing keeps each one within what their connection can take.
        Settings.MaxSendRate = 10000;

        Settings.TargetFps = FpsTargetMode.FpsTarget30;
        Settings.ResolutionScale = 0.5f;
        Settings.PlanetResolutionScale = 0.5f;
        Settings.AnimateBackgrounds = false;
        Settings.FancyLighting = false;
        Settings.FancyParticles = false;
        Settings.FancyUIEffects = false;
        Settings.FancyNebulas = false;
        Settings.ScreenShake = false;
        Settings.UIAnimations = false;
        Settings.BackgroundGridStyle = GridRenderer.GridStyle.Off;

        Settings.MasterVolume = 0f;

        Settings.AutoTrackOnScreenShips = false;
        Settings.MiniviewInCombatMode = MiniviewCombatMode.DontShow;
        Settings.MiniviewNotInCombatMode = MiniviewNonCombatMode.DontShow;

        Settings.AutoSave = true;
        Settings.AutoSaveInterval = Time.FromMinutes(5.0);
        Settings.FtlAutoSave = true;
        Settings.AutoSavesToKeep = 10;
        Settings.SaveLostShips = true;
        Settings.LostShipsToKeep = 10;

        Logger.Log("[server] startup settings applied");
    }
}
