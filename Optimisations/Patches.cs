using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Halfling.Logging;

namespace CosmoteerOptimisations;

internal static class Patches
{
    // One failing patch shouldn't stop the rest.
    public static void Apply(string id, string tag)
    {
        var harmony = new Harmony(id);
        foreach (var type in typeof(Patches).Assembly.GetTypes().Where(t => t.GetCustomAttributes<HarmonyPatch>().Any()))
        {
            try
            {
                harmony.CreateClassProcessor(type).Patch();
            }
            catch (Exception e)
            {
                Logger.Log($"[{tag}] patch {type.Name} failed: {e}");
            }
        }
        Logger.Log($"[{tag}] loaded");
    }
}
