using System;
using System.IO;
using System.Linq;
using System.Runtime.Loader;
using CosmoteerServer;
using Halfling.Application.Bases;
using HarmonyLib;

// run-server.ps1 lists this DLL in DOTNET_STARTUP_HOOKS, which makes .NET call Initialize before the game's Main.
internal static class StartupHook
{
    public static void Initialize()
    {
        // The game starts a second copy of itself to report freezes, and that one inherits the variable.
        if (Environment.GetCommandLineArgs().Contains("--freezelog")) return;

        var harmony = Path.Combine(Path.GetDirectoryName(typeof(StartupHook).Assembly.Location)!, "0Harmony.dll");
        AssemblyLoadContext.Default.Resolving += (context, name) => name.Name == "0Harmony" ? context.LoadFromAssemblyPath(harmony) : null;
        ServerMod.Start();
    }
}

namespace CosmoteerServer
{
    internal static class ServerMod
    {
        private const string Id = "pt.cosmoteer_server";

        public static void Start()
        {
            HiddenWindow.Install();
            new Harmony(Id + ".start").Patch(AccessTools.Method(typeof(GenericApp), nameof(GenericApp.ApplicationMain)),
                prefix: new HarmonyMethod(typeof(ServerMod), nameof(ApplyPatches)));
        }

        // The rest waits until the game has set itself up.
        private static void ApplyPatches() => CosmoteerOptimisations.Patches.Apply(Id, "server");
    }
}
