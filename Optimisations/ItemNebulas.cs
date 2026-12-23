using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cosmoteer.Nebulas;
using Cosmoteer.Resources;
using HarmonyLib;

namespace CosmoteerOptimisations;

// The game works out how deep inside a nebula every moving item is on every tick. This skips it where no nebula is close enough to matter.
[HarmonyPatch(typeof(SimNebulasManager))]
internal static class ItemNebulas
{
    private static readonly ConditionalWeakTable<SimNebulasManager, Dictionary<TriCoord, bool>> Near = new();

    [HarmonyPatch(nameof(SimNebulasManager.RefreshNuggetHiddenInNebula)), HarmonyPrefix]
    private static bool Refresh(SimNebulasManager __instance, Nugget nugget)
    {
        if (nugget is null || IsNear(__instance, __instance.GetCoordUnderWorldPoint(nugget.DetWorldLocation))) return true;
        ((SimNebulasManager.INuggetMembers)nugget).IsHiddenToSight = null;
        return false;
    }

    [HarmonyPatch("AddNebula"), HarmonyPostfix]
    private static void Added(SimNebulasManager __instance) => Near.GetOrCreateValue(__instance).Clear();

    [HarmonyPatch("RemoveNebula"), HarmonyPostfix]
    private static void Removed(SimNebulasManager __instance) => Near.GetOrCreateValue(__instance).Clear();

    private static bool IsNear(SimNebulasManager nebulas, TriCoord tri)
    {
        var grid = nebulas._grid;
        if (grid.Count == 0) return false;
        var known = Near.GetOrCreateValue(nebulas);
        if (known.TryGetValue(tri, out var near)) return near;

        // The same triangles SimNebulasManager.GetInsideTypes looks at, for each corner a point could be closest to.
        near = grid.ContainsKey(tri);
        for (var i = 0; i < 3 && !near; i++)
        {
            SimNebulasManager.GetNearestCorner(tri, tri.GetCorner(i), 1, out _, out _, out _, out var opposite, out var left, out var right, out var leftsRight, out var rightsLeft);
            near = grid.ContainsKey(opposite) || grid.ContainsKey(left) || grid.ContainsKey(right) || grid.ContainsKey(leftsRight) || grid.ContainsKey(rightsLeft);
        }
        return known[tri] = near;
    }
}
