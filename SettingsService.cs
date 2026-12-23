using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Cosmoteer.Gui.Multiplayer;
using Cosmoteer.Modes;
using Halfling;
using Halfling.Gui;
using Halfling.Gui.Components.Text;
using Halfling.Logging;
using HarmonyLib;

namespace CosmoteerServer;

internal enum SettingKind { Choice, Number, Toggle, Seed }

internal sealed class LobbySetting(object owner, string id, ITextProvider name, SettingKind kind, object wrapper)
{
    private readonly PropertyInfo _value = wrapper.GetType().GetProperty("Value")!;

    public object Owner { get; } = owner;
    public string Id { get; } = id;
    public ITextProvider Name { get; } = name;
    public SettingKind Kind { get; } = kind;
    public string[] Aliases { get; init; } = [];
    public IReadOnlyList<object> Values { get; init; } = [];
    public Func<object, string> LabelOf { get; init; } = v => v.ToString() ?? "";
    public decimal Min { get; init; }
    public decimal Max { get; init; }

    public object? Value
    {
        get => _value.GetValue(wrapper);
        set => _value.SetValue(wrapper, value);
    }

    public IEnumerable<(string Label, object Value)> Options => Values.Select(v => (LabelOf(v), v));

    public string Current => Kind switch
    {
        SettingKind.Choice => Value is { } v ? LabelOf(v) : "(none)",
        SettingKind.Toggle => Value is true ? "on" : "off",
        _ => Value?.ToString() ?? "",
    };
}

internal static class SettingsService
{
    private static readonly List<LobbySetting> All = [];
    private static readonly Dictionary<string, List<(string Label, object Value)>> Pending = [];

    public static void Register(LobbySetting setting)
    {
        All.RemoveAll(s => ReferenceEquals(s.Owner, setting.Owner) && s.Id == setting.Id);
        All.Add(setting);
    }

    // Settings of a replaced mode screen or lobby are dropped here.
    private static List<LobbySetting> Current(GameSetupScreen setup)
    {
        All.RemoveAll(s => !ReferenceEquals(s.Owner, setup) && !ReferenceEquals(s.Owner, setup._curModeConfigGui));
        return [.. DropWrapper.Scan(setup), .. All];
    }

    public static string[] Snapshot(GameSetupScreen setup) =>
        [.. Current(setup).Select(s => $"{s.Id}\t{s.Current}"), $"ship\t{ShipService.Current(setup)}"];

    public static void Restore(GameSetupScreen setup, string[] state)
    {
        var silent = new CommandSource(null, _ => { });
        foreach (var line in state)
        {
            var parts = line.Split('\t', 2);
            if (parts.Length != 2 || Current(setup).FirstOrDefault(s => s.Id == parts[0]) is not { } setting) continue;
            if (setting.Current == parts[1]) continue;
            try { Set(silent, setting, parts[1]); }
            catch (Exception e) { Logger.Log($"[server] couldn't restore {parts[0]}: {e.Message}"); }
        }
    }

    public static void RestoreShip(GameSetupScreen setup, string[] state)
    {
        var ship = state.FirstOrDefault(l => l.StartsWith("ship\t"))?[5..];
        if (ship is not (null or "none" or "set"))
            ShipService.Run(new CommandSource(null, text => Logger.Log($"[server] > {text}")), setup, [ship]);
    }

    public static void Run(CommandSource src, string[] args)
    {
        var setup = SessionService.Setup!;
        var settings = Current(setup);
        if (args.Length == 0)
        {
            foreach (var line in Wrap("", settings.Select(s => $"{s.Id}={s.Current}").Append("ship=" + ShipService.Current(setup))))
                src.Reply(line);
            src.Reply("!settings <key> shows the options, !settings <key> <value> sets one.");
            return;
        }

        if (args[0].Equals("ship", StringComparison.OrdinalIgnoreCase))
        {
            ShipService.Run(src, setup, args[1..]);
            return;
        }

        if (args[0].Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            foreach (var s in settings) Describe(src, s);
            return;
        }

        var matches = Find(settings, args[0]);
        if (matches.Count == 0)
        {
            src.Reply($"No setting '{args[0]}'. Run !settings to see them.");
            return;
        }
        if (matches.Count > 1 && args.Length > 1)
        {
            var value = string.Join(' ', args[1..]);
            var accepting = matches.Where(m => Accepts(m, value)).ToList();
            if (accepting.Count > 0) matches = accepting;
        }
        if (matches.Count > 1)
        {
            src.Reply($"'{args[0]}' could be: {string.Join(", ", matches.Select(m => m.Id))}.");
            return;
        }

        if (args.Length == 1)
        {
            Describe(src, matches[0]);
            return;
        }
        if (!src.IsAdmin)
        {
            src.Reply("Admins only.");
            return;
        }
        Set(src, matches[0], string.Join(' ', args[1..]));
    }

    private static string Norm(string text) => new string(text.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();

    private static List<LobbySetting> Find(List<LobbySetting> settings, string key)
    {
        var k = Norm(key);
        IEnumerable<string> Keys(LobbySetting s) => new[] { s.Id, s.Name.Text }.Concat(s.Aliases).Select(Norm);
        foreach (var test in new Func<string, bool>[] { n => n == k, n => n.StartsWith(k), n => n.Contains(k) })
        {
            var found = settings.Where(s => Keys(s).Any(test)).ToList();
            if (found.Count > 0) return found;
        }
        return [];
    }

    private static bool Accepts(LobbySetting s, string input) => s.Kind switch
    {
        SettingKind.Choice => s.Options.Any(o => o.Label.Contains(input, StringComparison.OrdinalIgnoreCase)
            || (o.Value is string raw && raw.Equals(input, StringComparison.OrdinalIgnoreCase))),
        SettingKind.Toggle => input.ToLowerInvariant() is "on" or "off" or "true" or "false" or "yes" or "no" or "1" or "0",
        SettingKind.Number => int.TryParse(input, out var n) && n >= s.Min && n <= s.Max,
        _ => input.Equals("random", StringComparison.OrdinalIgnoreCase) || ulong.TryParse(input, out _),
    };

    private static void Describe(CommandSource src, LobbySetting s)
    {
        src.Reply($"{s.Id} ({s.Name.Text}) [{s.Kind}] = {s.Current}");
        switch (s.Kind)
        {
            case SettingKind.Choice:
                var options = s.Options.ToList();
                Pending[s.Id] = options;
                foreach (var line in Wrap("  ", options.Select((o, i) => $"{i + 1} {o.Label}"), ", ")) src.Reply(line);
                break;
            case SettingKind.Number or SettingKind.Seed:
                src.Reply($"  number from {s.Min} to {s.Max}");
                break;
            default:
                src.Reply("  on or off");
                break;
        }
    }

    private static void Set(CommandSource src, LobbySetting s, string input)
    {
        switch (s.Kind)
        {
            case SettingKind.Choice:
                SetChoice(src, s, input);
                return;
            case SettingKind.Toggle:
                var on = input.ToLowerInvariant() switch
                {
                    "on" or "true" or "yes" or "1" => true,
                    "off" or "false" or "no" or "0" => false,
                    _ => (bool?)null,
                };
                if (on is null) src.Reply("Use on or off.");
                else Apply(src, s, on.Value);
                return;
            case SettingKind.Number:
                if (int.TryParse(input, out var n) && n >= s.Min && n <= s.Max) Apply(src, s, n);
                else src.Reply($"Enter a number from {s.Min} to {s.Max}.");
                return;
            default:
                if (input.Equals("random", StringComparison.OrdinalIgnoreCase)) Apply(src, s, (ulong)Random.Shared.NextInt64());
                else if (ulong.TryParse(input, out var seed)) Apply(src, s, seed);
                else src.Reply("Enter a number, or 'random'.");
                return;
        }
    }

    private static void Apply(CommandSource src, LobbySetting s, object value)
    {
        s.Value = value;
        src.Reply($"{s.Id} is now {s.Current}.");
    }

    private static void SetChoice(CommandSource src, LobbySetting s, string input)
    {
        var options = s.Options.ToList();
        bool Is(string? text) => string.Equals(text, input, StringComparison.OrdinalIgnoreCase);

        var picks = options.Where(o => Is(o.Label) || (o.Value is string raw && Is(raw))).ToList();
        if (picks.Count == 0 && int.TryParse(input, out var index))
        {
            var list = Pending.GetValueOrDefault(s.Id) ?? options;
            if (index >= 1 && index <= list.Count) picks = [list[index - 1]];
        }
        if (picks.Count == 0) picks = options.Where(o => o.Label.Contains(input, StringComparison.OrdinalIgnoreCase)).ToList();

        if (picks.Count == 0)
        {
            src.Reply($"No option '{input}' for {s.Id}. Run !settings {s.Id} to see them.");
            return;
        }
        if (picks.Count > 1)
        {
            Pending[s.Id] = picks;
            src.Reply($"Several match. Run !settings {s.Id} <number>:");
            foreach (var line in Wrap("  ", picks.Select((o, i) => $"{i + 1} {o.Label}"), ", ")) src.Reply(line);
            return;
        }

        Pending.Remove(s.Id);
        Apply(src, s, picks[0].Value);
    }

    public static IEnumerable<string> Wrap(string prefix, IEnumerable<string> items, string separator = ", ", int width = 150)
    {
        var line = prefix;
        var empty = true;
        foreach (var item in items)
        {
            if (!empty && line.Length + separator.Length + item.Length > width)
            {
                yield return line;
                line = "  " + item;
            }
            else
            {
                line += (empty ? "" : separator) + item;
            }
            empty = false;
        }
        yield return line;
    }
}

internal sealed class DropWrapper(DropList<ListItem> list)
{
    public object? Value
    {
        get => list.SelectedWidget;
        set => ((ListItem)value!).IsSelected = true;
    }

    public static IEnumerable<LobbySetting> Scan(GameSetupScreen setup)
    {
        var seen = new HashSet<object>();
        foreach (var box in setup._optionsBox.GetChainedWidgets(true).Prepend(setup._optionsBox))
        {
            var kids = box.GetChainedWidgets(false).ToList();
            if (!box.SelfActive || kids.OfType<Label>().FirstOrDefault() is not { } label) continue;
            if (kids.OfType<DropList<ListItem>>().FirstOrDefault() is not { } list || !seen.Add(list)) continue;

            var name = label.TextProvider ?? new SimpleTextProvider(label.Text, label);
            yield return new(setup, name.Text.Trim().ToLowerInvariant().Replace(' ', '-'), name, SettingKind.Choice, new DropWrapper(list))
            {
                Values = [.. list.ListBox.Children],
                LabelOf = v => TextOf((ListItem)v),
            };
        }
    }

    private static string TextOf(ListItem item) => item.TextProvider?.Text ?? item.Text;
}

[HarmonyPatch(typeof(MPModeConfigGui), "CreateSyncedNumberBox")]
internal static class NumberBoxPatch
{
    private static void Postfix(MPModeConfigGui __instance, Wrapper<int>? __result, ITextProvider name, int minValue, int maxValue, string syncName)
    {
        if (__result is null) return;
        SettingsService.Register(new(__instance, syncName, name, SettingKind.Number, __result) { Min = minValue, Max = maxValue });
    }
}

[HarmonyPatch(typeof(MPModeConfigGui), "CreateSyncedUInt64NumberBox")]
internal static class SeedBoxPatch
{
    private static void Postfix(MPModeConfigGui __instance, Wrapper<ulong>? __result, ITextProvider name, ulong minValue, ulong maxValue, string syncName)
    {
        if (__result is null) return;
        SettingsService.Register(new(__instance, syncName, name, SettingKind.Seed, __result) { Min = minValue, Max = maxValue });
    }
}

[HarmonyPatch(typeof(MPModeConfigGui), "CreateSyncedToggleButton")]
internal static class ToggleButtonPatch
{
    private static void Postfix(MPModeConfigGui __instance, Wrapper<bool>? __result, ITextProvider name, string syncName)
    {
        if (__result is null) return;
        SettingsService.Register(new(__instance, syncName, name, SettingKind.Toggle, __result));
    }
}
