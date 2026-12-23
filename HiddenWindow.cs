using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using System.Windows.Forms;
using Cosmoteer;
using Cosmoteer.Game;
using HarmonyLib;

namespace CosmoteerServer;

// With --headless the game still runs in its window, but the window is never shown, so it has no taskbar entry and can't take focus.
[HarmonyPatch(typeof(GameRoot), "Draw")]
internal static class HiddenWindow
{
    private const long DrawInterval = 500;
    private static readonly bool Hidden = Environment.GetCommandLineArgs().Contains("--headless");
    private static long _nextDraw;

    // Called by the loader before GameApp.Main; GameLoadInitializer runs after the window already exists.
    private static void AssemblyLoadInitializer()
    {
        if (!Hidden) return;
        var harmony = new Harmony("pt.cosmoteer_server.window");
        // The game has its own unfinished --headless, which crashes while starting.
        harmony.Patch(AccessTools.Method(typeof(GameApp), "CreatePlatform"), transpiler: new HarmonyMethod(typeof(HiddenWindow), nameof(IgnoreFlag)));
        harmony.Patch(AccessTools.Method(typeof(Form), "SetVisibleCore"), prefix: new HarmonyMethod(typeof(HiddenWindow), nameof(StayHidden)));
    }

    private static IEnumerable<CodeInstruction> IgnoreFlag(IEnumerable<CodeInstruction> code)
    {
        var flag = AccessTools.PropertyGetter(typeof(GameApp), nameof(GameApp.IsHeadlessMode));
        return code.Select(c => c.Calls(flag) ? new CodeInstruction(OpCodes.Ldc_I4_0).MoveLabelsFrom(c) : c);
    }

    private static void StayHidden(Form __instance, ref bool value)
    {
        if (__instance.GetType().FullName == "Halfling.Windows.D3D11.D3D11Window+CustomForm") value = false;
    }

    // Nobody sees the round, but some of the game's animations wait for the next drawn frame, so it still draws now and then.
    // Without a drawParent this is the picture for a save.
    private static bool Prefix(Action? drawParent)
    {
        if (!Hidden || drawParent is null) return true;
        if (Environment.TickCount64 < _nextDraw) return false;
        _nextDraw = Environment.TickCount64 + DrawInterval;
        return true;
    }
}
