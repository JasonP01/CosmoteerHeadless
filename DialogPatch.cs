using System.Threading.Tasks;
using Cosmoteer.Localization;
using HarmonyLib;
using Halfling.Gui.Dialogs;

namespace CosmoteerServer;

[HarmonyPatch(typeof(OneButtonDialog), nameof(OneButtonDialog.Show), typeof(string), typeof(string))]
internal static class DialogPatch
{
    private static bool Prefix(string message, ref Task __result)
    {
        if (message != Strings.GetText("Misc/SteamNotInitialized")) return true;
        __result = Task.CompletedTask;
        return false;
    }
}
