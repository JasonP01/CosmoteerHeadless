using Cosmoteer.Data;
using HarmonyLib;
using Halfling;
using Halfling.Windows;

namespace CosmoteerServer;

// Runs at up to 60 FPS; Settings.TargetFps is the separate minimum below which the simulation slows down.
// The loading screen sets its own limit and restores the old one when it closes, so this has to come after it.
[HarmonyPatch(typeof(Assets), nameof(Assets.DeactivatedDelayed))]
internal static class FrameRate
{
    private static void Postfix()
    {
        App.Window.FpsLimit = 60f;
        App.Window.UnfocusedFpsLimit = null;
        // With VSync on, Windows holds a hidden window to about 30 FPS.
        App.Window.VSync = VSyncMode.Off;
    }
}
