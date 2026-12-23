using System.Runtime.CompilerServices;
using Cosmoteer;
using Cosmoteer.Resources;
using HarmonyLib;
using Halfling.Geometry;

namespace CosmoteerOptimisations;

// The game refreshes the sprite, lighting and map dot of every moving item on every frame, on screen or not.
// This leaves that until the area an item is in gets drawn.
[HarmonyPatch]
internal static class ItemDrawing
{
    private sealed class Version { public int Value; }

    private static readonly ConditionalWeakTable<SimNuggetManager, Version> Moves = new();
    private static readonly ConditionalWeakTable<object, Version> Drawn = new();

    [HarmonyPatch(typeof(SimNuggetManager), "Cosmoteer.Resources.Nugget.ISimNuggetManagerMembers.OnVisualLocationChanged"), HarmonyPrefix]
    private static bool Moved(SimNuggetManager __instance, Nugget nugget, Vector2 oldLoc, Vector2 newLoc, int? oldHidden, int? newHidden)
    {
        if (oldHidden != newHidden || SimNuggetManager.GetBatchCell(oldLoc) != SimNuggetManager.GetBatchCell(newLoc)) return true;
        Moves.GetOrCreateValue(__instance).Value++;
        __instance._visualNuggetTree.Move(__instance._visualNuggetTreeKeys[nugget], new Circle(nugget.Location, nugget.Rules.SelectionRadius));
        return false;
    }

    private static bool IsStale(SimNuggetManager items, object batch)
    {
        var moves = Moves.GetOrCreateValue(items).Value;
        var drawn = Drawn.GetOrCreateValue(batch);
        if (drawn.Value == moves) return false;
        drawn.Value = moves;
        return true;
    }

    [HarmonyPatch(typeof(SimNuggetManager.NuggetRenderBatch), "Draw"), HarmonyPrefix]
    private static void DrawItems(SimNuggetManager.NuggetRenderBatch __instance)
    {
        var sim = __instance.Sim!;
        if (!IsStale(sim.Nuggets, __instance)) return;
        var turn = 0f - (float)(sim.Rendering.IsRenderingMiniview ? sim.Game!.Gui.Miniview.Camera.Node! : sim.Camera).WorldRotation;
        for (var i = 0; i < __instance._nuggets.Count; i++)
        {
            var item = __instance._nuggets[i];
            var center = new Vector3(item.Location, item.Rotation);
            if (__instance._quads.GetRef(i, readOnly: true).V1.Center == center) continue;
            ref var quad = ref __instance._quads.GetRef(i);
            quad.V1.Center = quad.V2.Center = quad.V3.Center = quad.V4.Center = center;
            var light = sim.Rendering.GetLightNormal(item.Location, useStandardLightHeight: true);
            light.XY = light.XY.RotateAroundOrigin(turn);
            quad.V1.LightNormal = quad.V2.LightNormal = quad.V3.LightNormal = quad.V4.LightNormal = light;
        }
    }

    [HarmonyPatch(typeof(SimNuggetManager.NuggetDotsRenderBatch), "Draw"), HarmonyPrefix]
    private static void DrawDots(SimNuggetManager.NuggetDotsRenderBatch __instance)
    {
        if (!Settings.NuggetsDots || !IsStale(__instance.Sim!.Nuggets, __instance)) return;
        var size = GameApp.Rules.Nuggets.Rarities[__instance._rarity].FogDotSprite.Size;
        for (var i = 0; i < __instance._iNuggets.Count; i++)
        {
            // Everything else in here is asleep and can't move.
            if (__instance._iNuggets[i] is not Nugget item) continue;
            var rect = Rect.CenteredOn(item.Location, size);
            var pivot = rect.Center;
            if (__instance._quads.GetRef(i, readOnly: true).V1.Pivot != pivot) __instance._quads.GetRef(i).UpdateFromRectAndPivot(rect, pivot);
        }
    }
}
