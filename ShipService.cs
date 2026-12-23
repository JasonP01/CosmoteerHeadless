using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cosmoteer;
using Cosmoteer.Gui.Multiplayer;
using Cosmoteer.Ships;
using Halfling.Collections;
using Halfling.Graphics;
using Halfling.Network.Rpc;

namespace CosmoteerServer;

internal static class ShipService
{
    private record Candidate(string Name, string Library, string Path);

    private static List<Candidate> _pending = [];
    private static string? _last;

    public static string Current(GameSetupScreen setup) =>
        setup._playersByID[GameApp.Messenger.UniqueID].Ships.Children.FindIndex(b => b.HasShip) >= 0 ? _last ?? "set" : "none";

    public static void Run(CommandSource src, GameSetupScreen setup, string[] args)
    {
        if (args.Length == 0)
        {
            src.Reply($"ship = {Current(setup)}. Use !settings ship \"exact name\".");
            return;
        }
        if (!src.IsAdmin)
        {
            src.Reply("Admins only.");
            return;
        }

        var query = string.Join(' ', args);
        var all = Ships().ToList();
        var picks = all.Where(c => c.Name.Equals(query, StringComparison.OrdinalIgnoreCase)).ToList();
        if (picks.Count == 0 && int.TryParse(query, out var index) && index >= 1 && index <= _pending.Count)
            picks = [_pending[index - 1]];
        if (picks.Count == 0) picks = all.Where(c => c.Name.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();

        if (picks.Count == 0)
        {
            src.Reply($"No ship named '{query}'.");
            return;
        }
        if (picks.Count > 1)
        {
            _pending = picks;
            src.Reply($"{picks.Count} ships match. Run !settings ship <number>:");
            foreach (var line in SettingsService.Wrap("  ", picks.Take(15).Select((c, i) => $"{i + 1} {c.Name} ({c.Library})"), " | "))
                src.Reply(line);
            if (picks.Count > 15) src.Reply("  ...be more specific to narrow it down.");
            return;
        }
        Add(src, setup, picks[0]);
    }

    private static IEnumerable<Candidate> Ships() =>
        ShipLibrary.Libraries
            .Where(l => l.ShowInLibrary && l.Folder != null && Directory.Exists(l.Folder))
            .SelectMany(l => Directory.EnumerateFiles(l.Folder!, "*.ship.png", SearchOption.AllDirectories)
                .Select(p => new Candidate(Ship.GetNameFromFilename(p) ?? Path.GetFileName(p), l.Name.Text, p)));

    private static void Add(CommandSource src, GameSetupScreen setup, Candidate candidate)
    {
        var id = GameApp.Messenger.UniqueID;
        var player = setup._playersByID[id];
        var config = setup._curModeConfigGui!;

        using var ship = Ship.TryLoad(candidate.Path, showErrorDialog: false, blueprintsOnly: true);
        if (ship is null)
        {
            src.Reply($"Couldn't load {candidate.Name}.");
            return;
        }

        var children = player.Ships.Children;
        var existing = children.FindIndex(b => b.HasShip);
        var slot = existing >= 0 ? existing : children.FindIndex(b => !b.HasShip);
        if (slot < 0)
        {
            src.Reply("No free ship slot.");
            return;
        }
        if (!config.IsShipLegal(player, slot, ship))
        {
            src.Reply($"{candidate.Name} isn't allowed with these settings.");
            return;
        }

        var cost = ship.GetTotalBlueprintCost();
        if (config.IncludeShipTechsCost()) cost += GameApp.Rules.CareerMode.GetTotalTechsCost(ship);
        var funds = config.GetPlayerRemainingFunds(player);
        if (existing >= 0 && funds < int.MaxValue) funds += children[existing].ShipCost;
        if (cost > funds)
        {
            src.Reply($"{candidate.Name} costs {cost}, only {funds} available.");
            return;
        }

        using var design = new MemoryStream();
        ship.SaveDesign(design);
        using var texture = TextureData.LoadFrom(candidate.Path);
        using var icon = new MemoryStream();
        texture.Resize(64, 64, ResizeMode.Stretch);
        texture.SaveTo(icon, ImageFileFormat.Png);

        uint? replace = existing >= 0 ? children[existing].ShipKey : null;
        setup._requestAddShipRpc(id, replace, design.ToArray(), icon.ToArray(), ship.Metadata.PlainShipName, RpcReceivers.Server);
        _last = candidate.Name;
        src.Reply($"Ship set to {candidate.Name}.");
    }
}
