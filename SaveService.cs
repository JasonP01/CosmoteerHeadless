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

    public static void Load(Action<string> reply, string? number)
    {
        if (int.TryParse(number, out var i) && _listed.ElementAtOrDefault(i - 1) is { } path) SessionService.Load(reply, path);
        else reply("Run !listsaves, then !loadsave <number>.");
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
