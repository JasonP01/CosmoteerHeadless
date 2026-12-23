using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Threading.Tasks;
using Cosmoteer;
using Cosmoteer.Game;
using Cosmoteer.Multiplayer;
using HarmonyLib;
using Halfling;
using Halfling.Graphics;
using Halfling.IO;
using Halfling.Logging;
using Halfling.ObjectBits;
using Halfling.Serialization;

namespace CosmoteerOptimisations;

// The game stops the round, and every client with it, until a save is on disk. This only stops it to copy the game state;
// compressing and writing happen in the background.
[HarmonyPatch(typeof(GameSaveHandler), nameof(GameSaveHandler.TrySaveAsAsync))]
internal static class QuickSave
{
    private static bool Prefix(GameSaveHandler __instance, string filepath, ref Task<bool> __result)
    {
        __result = Save(__instance, filepath);
        return false;
    }

    private static async Task<bool> Save(GameSaveHandler handler, string path)
    {
        try
        {
            // An FTL autosave starts in the middle of a tick.
            await App.Director.UntilNewFrame();
            var game = handler._game;
            if (handler.IsGameSavingBlocked || !game.Mode.AllowSaveGame) throw new InvalidOperationException("Saving isn't possible right now.");
            handler.LastSaveTime = App.Clock.Time;

            var info = new GameSaveHandler.SaveHeaderInfo
            {
                Mode = game.Mode.GetType().GetCustomAttribute<SerialDerivedTypeAttribute>(inherit: false)!.TypeName,
                ThumbnailData = Thumbnail(game),
            };
            await App.Director.UntilNewFrame();

            game.Mode.FillSaveHeaderInfo(info);
            if (GameApp.Assets.LoadedGameplayMods.Count > 0) info.Mods = new List<ModData>(GameApp.Assets.LoadedGameplayMods);
            var header = new OBNode();
            App.ObjectBitsSerializer.Write(header, info);
            var state = new OBNode();
            handler.SaveTo(state, ignoreSaveBlocks: false);
            App.Clock.ResetThisFrameElapsedTime();

            await Task.Run(() => Write(path, header, state));
            Logger.Log($"Saved game as \"{Path.GetFileNameWithoutExtension(path)}\".");
            handler.LastSaveFile = new AbsolutePath(path);
            return true;
        }
        catch (Exception e)
        {
            Logger.Log($"[server] save failed: {e}");
            return false;
        }
    }

    private static byte[] Thumbnail(GameRoot game)
    {
        var size = GameSaveHandler.THUMBNAIL_SIZE;
        using var image = game.CaptureScreenShot(size, (float)size.X / size.Y);
        using var stream = new MemoryStream();
        image.SaveTo(stream, ImageFileFormat.Jpeg);
        return stream.ToArray();
    }

    // Same layout as GameSaveHandler.SaveTo(Stream).
    private static void Write(string path, OBNode header, OBNode state)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = Path.GetTempFileName();
        using (var file = File.Create(temp))
        {
            file.WriteHeader(GameSaveHandler.SAVE_FILE_HEADER);
            header.WriteTo(file);
            using var zip = new GZipStream(file, CompressionMode.Compress);
            using var writer = new BinaryWriter(zip);
            state.WriteTo(writer);
        }
        File.Move(temp, path, overwrite: true);
    }
}
