using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Cosmoteer.Data;
using Cosmoteer.Resources;
using HarmonyLib;
using Halfling.Geometry;
using Halfling.Geometry.Containers2D;

namespace CosmoteerOptimisations;

// Every moving item is taken out of the game's search tree and put back on every tick. The order crews collect items in depends
// on how the tree was built, so it has to go through the same steps as in a game without this mod. They run in the background,
// and whatever needs the tree waits for them.
[HarmonyPatch(typeof(SimNuggetManager))]
internal sealed class ItemMoves
{
    // Below this, starting a background task costs more than it saves.
    private const int MinMoves = 200;

    private static readonly ConditionalWeakTable<SimNuggetManager, ItemMoves> All = new();

    private List<(Nugget Item, Vector2 Position)> _moved = new(), _applying = new();
    private Task? _work;
    private bool _collecting;

    private static void Finish(SimNuggetManager items)
    {
        if (All.TryGetValue(items, out var moves)) moves._work?.Wait();
    }

    private static void Apply(SimNuggetManager items, List<(Nugget Item, Vector2 Position)> moved)
    {
        GeoTree<Nugget, Vector2>? tree = null;
        ID<ResourceRules> type = default;
        foreach (var (item, position) in moved)
        {
            if (tree is null || item.ResourceType != type) tree = items._detNuggetTreesByType[type = item.ResourceType];
            tree.Move(items._detNuggetTreeKeys[item], position);
        }
        moved.Clear();
    }

    [HarmonyPatch("FixedUpdate"), HarmonyPrefix]
    private static void BeforeTick(SimNuggetManager __instance)
    {
        var moves = All.GetOrCreateValue(__instance);
        moves._work?.Wait();
        moves._collecting = true;
    }

    [HarmonyPatch("FixedUpdate"), HarmonyPostfix]
    private static void AfterTick(SimNuggetManager __instance)
    {
        var moves = All.GetOrCreateValue(__instance);
        moves._collecting = false;
        (moves._moved, moves._applying) = (moves._applying, moves._moved);
        moves._work = null;
        if (moves._applying.Count < MinMoves) Apply(__instance, moves._applying);
        else moves._work = Task.Run(() => Apply(__instance, moves._applying));
    }

    [HarmonyPatch("Cosmoteer.Resources.Nugget.ISimNuggetManagerMembers.OnDetLocationChanged"), HarmonyPrefix]
    private static bool Moved(SimNuggetManager __instance, Nugget nugget)
    {
        if (!All.TryGetValue(__instance, out var moves)) return true;
        if (!moves._collecting)
        {
            moves._work?.Wait();
            return true;
        }
        moves._moved.Add((nugget, nugget.DetWorldLocation));
        SimNuggetManager.INuggetDotInfo dot = nugget;
        if (__instance.IsUsingDots && !dot.IsScanned && __instance._addableDotsTreeKeys.TryGetValue(nugget, out var key))
            __instance._addableDotsTree.Move(key, nugget.DetWorldLocation);
        return false;
    }

    [HarmonyPatch(nameof(SimNuggetManager.AddNugget)), HarmonyPrefix]
    private static void Add(SimNuggetManager __instance) => Finish(__instance);

    [HarmonyPatch(nameof(SimNuggetManager.RemoveNugget)), HarmonyPrefix]
    private static void Remove(SimNuggetManager __instance) => Finish(__instance);

    [HarmonyPatch(typeof(SimNuggetManager))]
    private static class Searches
    {
        private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            foreach (var name in new[] { nameof(SimNuggetManager.DetFindIntersectingWith), nameof(SimNuggetManager.DetCountIntersectingWith) })
            foreach (var shape in new[] { typeof(Circle), typeof(Rect), typeof(RotRect) })
                yield return AccessTools.Method(typeof(SimNuggetManager), name).MakeGenericMethod(shape);
        }

        private static void Prefix(SimNuggetManager __instance) => Finish(__instance);
    }
}
