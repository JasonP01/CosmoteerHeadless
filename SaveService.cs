using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Cosmoteer;
using Cosmoteer.Game;
using Cosmoteer.Modes.Career;
using Halfling.Serialization;

namespace CosmoteerServer;

internal static class SaveService
{
    private static readonly string CareerMode =
        typeof(CareerGameModeManager).GetCustomAttribute<SerialDerivedTypeAttribute>(false)?.TypeName ?? nameof(CareerGameModeManager);

    private static string[] _listed = [];

    public static void List(Action<string> reply)
    {
        _listed = Recent(10);

        if (_listed.Length == 0) reply("No career saves found.");
        for (var i = 0; i < _listed.Length; i++)
            reply($"{i + 1}. {Path.GetFileNameWithoutExtension(_listed[i])} ({File.GetLastWriteTime(_listed[i]):dd MMM HH:mm})");
    }

    public static string[] Recent(int count) => Directory.Exists(Paths.SavedGamesFolder)
        ? Directory.EnumerateFiles(Paths.SavedGamesFolder, "*.savedgame", SearchOption.AllDirectories)
            .OrderByDescending(File.GetLastWriteTime)
            .Where(IsCareer)
            .Take(count)
            .ToArray()
        : [];

    public static void Load(Action<string> reply, string? number, bool force)
    {
        if (!int.TryParse(number, out var i) || _listed.ElementAtOrDefault(i - 1) is not { } path)
        {
            reply("Run !listsaves, then !loadsave <number>.");
            return;
        }
        // Loading something that only a missing mod has can crash the server.
        var missing = GameRoot.GetHeaderInfo(path).Mods?.Where(m => !m.IsLoaded).Select(m => m.Name).ToArray() ?? [];
        if (missing.Length > 0 && !force) reply($"That save uses mods this server doesn't have: {string.Join(", ", missing)}. Add them, or use !loadsave {i} force to try anyway.");
        else SessionService.Load(reply, path);
    }

    private static bool IsCareer(string path)
    {
        try
        {
            return GameRoot.GetHeaderInfo(path).Mode == CareerMode;
        }
        catch
        {
            return false;
        }
    }
}
