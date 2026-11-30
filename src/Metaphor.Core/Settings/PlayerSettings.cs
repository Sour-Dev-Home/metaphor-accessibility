using System.Globalization;
using Metaphor.Core.Cues;

namespace Metaphor.Core.Settings;

/// <summary>A change to the settings file: <see cref="Path"/>, object names from the top, set to <see cref="Json"/>.
/// </summary>
public sealed record SettingChange(IReadOnlyList<string> Path, string Json);

/// <summary>One setting a player can change, as the settings menu lists it (#754): its section, the name it is said
/// by, what it does, its value said aloud, and the change a press makes. The rows come from the same declarations the
/// settings reference is generated from (ADR 0022), so the menu and the page can't drift apart.</summary>
public abstract record PlayerSetting(string Section, string Spoken, string Description)
{
    /// <summary>A feature still waiting for its by-ear check (#783): the menu says "testing".</summary>
    public bool Testing { get; init; }

    /// <summary>The sub-group it sits in within a long section (#1098), such as "Hits and enemies" in Battle; null in a
    /// section short enough to stay flat (<see cref="PlayerSettings.SubGroupsOver"/> rows or fewer).</summary>
    public string? SubGroup { get; init; }

    /// <summary>Listed only while "Show advanced settings" is on (#1174, <see cref="SettingsLayout"/>).</summary>
    public bool Advanced { get; init; }

    /// <summary>The settings it needs on, from its description's "Needs `x`." (#1174): while one is off, the menu says
    /// "needs" and its name after the value.</summary>
    public IReadOnlyList<SettingNeed> Needs { get; init; } = [];

    /// <summary>What <see cref="SettingsLayout"/> places it by: its path in the file joined with dots, such as
    /// <c>speech.dialogue</c>, or a name of its own for a row with no path.</summary>
    public virtual string Key => Spoken;

    /// <summary>Its value now, as said: "on", "auto", "50".</summary>
    public abstract string Value(ModSettings settings);

    /// <summary>The change moving it <paramref name="steps"/> along makes, right positive; null when it can't change
    /// here (a key binding, or a setting already at that end). Every kind follows one rule (#959): left is off, the
    /// first choice or less, right is on, the last choice or more, and a move never wraps past an end.</summary>
    public abstract SettingChange? Change(ModSettings settings, int steps);

    /// <summary>The change Enter or A makes: a toggle turns over, a choice steps on and wraps round, a number moves one
    /// step up. Null when it can't change.</summary>
    public virtual SettingChange? Activate(ModSettings settings) => Change(settings, 1);
}

/// <summary>A setting that is <c>true</c> or <c>false</c>: left turns it off, right on (#959), and Enter turns it
/// over.</summary>
public sealed record ToggleSetting(
    string Section, string Spoken, string Description, IReadOnlyList<string> Path, Func<ModSettings, bool> Read)
    : PlayerSetting(Section, Spoken, Description)
{
    public override string Key => string.Join('.', Path);

    public override string Value(ModSettings settings) => Read(settings) ? "on" : "off";

    public override SettingChange? Change(ModSettings settings, int steps) =>
        steps == 0 || (steps > 0) == Read(settings) ? null : new(Path, steps > 0 ? "true" : "false");

    public override SettingChange? Activate(ModSettings settings) => new(Path, Read(settings) ? "false" : "true");
}

/// <summary>A setting that is one of a few words (<paramref name="Names"/>, as the file writes them, said as
/// <paramref name="SaidAs"/>): a move steps through them and stops at either end (#959); Enter steps on and wraps.
/// </summary>
public sealed record ChoiceSetting(
    string Section, string Spoken, string Description, IReadOnlyList<string> Path, IReadOnlyList<string> Names,
    IReadOnlyList<string> SaidAs, Func<ModSettings, int> Read)
    : PlayerSetting(Section, Spoken, Description)
{
    /// <summary>How many of the names the settings offer, from the first; all when null (a gated level, #664).
    /// </summary>
    public Func<ModSettings, int>? Offered { get; init; }

    public override string Key => string.Join('.', Path);

    public override string Value(ModSettings settings) => SaidAs[Read(settings)];

    public override SettingChange? Change(ModSettings settings, int steps)
    {
        var now = Read(settings);
        var next = Math.Clamp(now + Math.Sign(steps), 0, Count(settings) - 1);
        return next == now ? null : new(Path, $"\"{Names[next]}\"");
    }

    public override SettingChange? Activate(ModSettings settings) =>
        new(Path, $"\"{Names[(Read(settings) + 1) % Count(settings)]}\"");

    private int Count(ModSettings settings) => Offered?.Invoke(settings) ?? Names.Count;
}

/// <summary>A whole number from <paramref name="Min"/> to <paramref name="Max"/>, moved by <paramref name="Step"/>.
/// </summary>
public sealed record NumberSetting(
    string Section, string Spoken, string Description, IReadOnlyList<string> Path, int Min, int Max, int Step,
    Func<ModSettings, int> Read)
    : PlayerSetting(Section, Spoken, Description)
{
    public override string Key => string.Join('.', Path);

    public override string Value(ModSettings settings) => Read(settings).ToString(CultureInfo.InvariantCulture);

    public override SettingChange? Change(ModSettings settings, int steps)
    {
        var now = Read(settings);
        var next = Math.Clamp(now + (steps * Step), Min, Max);
        return next == now ? null : new(Path, next.ToString(CultureInfo.InvariantCulture));
    }
}

/// <summary>A key binding, said but not changed here (#754's decision: "edit settings.json to change" until #564).
/// </summary>
public sealed record KeySetting(string Section, string Spoken, Func<ModSettings, string> Read)
    : PlayerSetting(Section, Spoken, "Keys are changed in settings.json, in its keys object.")
{
    /// <summary>The <see cref="PlayerSetting.Key"/> every key row shares.</summary>
    public const string RowsKey = "keys";

    public override string Key => RowsKey;

    public override string Value(ModSettings settings) => Read(settings);

    public override SettingChange? Change(ModSettings settings, int steps) => null;
}

/// <summary>The settings a player can change, grouped and ordered as the settings reference
/// (<c>docs/players/reference/settings.md</c>) lists them (#754).</summary>
public static class PlayerSettings
{
    /// <summary>The general settings' section.</summary>
    public const string General = "General";

    /// <summary>The cues' section.</summary>
    public const string Sounds = "Sounds";

    /// <summary>The sliders' section.</summary>
    public const string Limits = "Limits";

    /// <summary>The key bindings' section.</summary>
    public const string Keys = "Keys";

    private static readonly string[] VoicedNames = ["auto", "nameOnly", "fullLine", "nothing"];

    /// <summary>The settings at the top of the file. <c>welcomed</c> is the mod's own flag, so it isn't one.</summary>
    public static IReadOnlyList<PlayerSetting> GeneralSettings { get; } =
    [
        new ChoiceSetting(General, "Voiced lines", "What is said for lines the actors speak: auto, name only, full " +
            "line or nothing.", ["voicedLines"], VoicedNames, ["auto", "name only", "full line", "nothing"],
            settings => (int)settings.VoicedLines),
        new ToggleSetting(General, "Update check", "Whether the mod asks GitHub once per launch for a newer release.",
            ["checkForUpdates"], settings => settings.CheckForUpdates),
        new ToggleSetting(General, "Sound cues", "Whether the mod plays its sound cues at all.", ["soundCues"],
            settings => settings.SoundCues),
        new NumberSetting(General, "Sound cue volume", "How loud the sound cues are, a whole number from 0, silent, " +
            "to 100.", ["soundCueVolume"], 0, 100, 5, settings => settings.SoundCueVolume),
    ];

    /// <summary>Every row, in the reference's order: the general settings, each feature group's toggles then its
    /// choices, the sounds, the limits, then <paramref name="keys"/>, read-only; each in its file group's section, with
    /// the settings it needs (#1174). <see cref="SettingsLayout.Arrange"/> puts them in the menu's sections. A feature
    /// in <paramref name="hidden"/> isn't listed.</summary>
    public static IReadOnlyList<PlayerSetting> Rows(
        SettingCatalogue catalogue, IEnumerable<PlayerSetting> keys, Func<Enum, bool>? hidden = null)
    {
        ArgumentNullException.ThrowIfNull(catalogue);
        ArgumentNullException.ThrowIfNull(keys);
        List<PlayerSetting> rows = [.. GeneralSettings];
        var features = catalogue.Features.Where(feature => hidden?.Invoke(feature) != true)
            .Select(feature => (Feature: feature, Key: SettingKey.Of(feature))).ToList();
        // Grouped in the order the groups first appear, as the reference's sections are; a choice in a group none of
        // whose features is listed comes after them.
        var groups = features.Select(pair => pair.Key.Group).Concat(catalogue.Choices.Select(choice => choice.Group))
            .Distinct(StringComparer.Ordinal);
        foreach (var group in groups)
        {
            var section = SectionOf(group);
            rows.AddRange(features.Where(pair => pair.Key.Group == group).Select(pair => new ToggleSetting(
                section, pair.Key.Spoken, pair.Key.Description, [group, pair.Key.Name],
                settings => settings.IsOn(pair.Feature))
            {
                Testing = pair.Key.Testing,
                Needs = SettingNeed.Of(pair.Key.Description, group, catalogue),
            }));
            rows.AddRange(catalogue.Choices.Where(choice => choice.Group == group).Select(choice => new ChoiceSetting(
                section, choice.Spoken, choice.Description, [group, choice.Name], choice.Names, choice.SaidAs,
                choice.From)
            {
                Offered = choice.Available,
                Needs = SettingNeed.Of(choice.Description, group, catalogue),
            }));
        }
        foreach (var cue in Enum.GetValues<Cue>())
        {
            var key = SettingKey.Of(cue);
            var needs = SettingNeed.Of(key.Description, key.Group, catalogue);
            rows.Add(new ToggleSetting(Sounds, key.Spoken, key.Description, ["sounds", key.Name, "on"],
                settings => settings.Sound(cue).On)
            {
                Needs = needs,
            });
            rows.Add(new NumberSetting(Sounds, $"{key.Spoken} volume", $"How loud it is, as a share of the sound cue " +
                "volume.", ["sounds", key.Name, "volume"], 0, 100, 5, settings => settings.Sound(cue).Volume)
            {
                Needs = needs,
            });
        }
        rows.AddRange(catalogue.Limits.Select(limit => new NumberSetting(
            Limits, limit.Spoken, limit.Description, ["limits", limit.Group, limit.Name], limit.Min, limit.Max,
            limit.Step, limit.From)
        {
            Needs = SettingNeed.Of(limit.Description, limit.Group, catalogue),
        }));
        rows.AddRange(keys);
        return rows;
    }

    /// <summary>A section with more rows than this is split into its rows' sub-groups (#1098); a shorter one stays
    /// flat.</summary>
    public const int SubGroupsOver = 15;

    /// <summary>The name a row without a declared sub-group is listed under in a split section.</summary>
    public const string OtherSubGroup = "Other";

    /// <summary>One section's rows as the menu lists them (#1098): flat when there are <see cref="SubGroupsOver"/> or
    /// fewer, each sub-group cleared; else each sub-group's rows together, the sub-groups in the order they first
    /// appear and the rows in theirs, a row without one under <see cref="OtherSubGroup"/>.</summary>
    public static IEnumerable<PlayerSetting> SubGrouped(IReadOnlyList<PlayerSetting> section)
    {
        ArgumentNullException.ThrowIfNull(section);
        return section.Count <= SubGroupsOver
            ? section.Select(row => row with { SubGroup = null })
            : section.Select(row => row with { SubGroup = row.SubGroup ?? OtherSubGroup })
                .GroupBy(row => row.SubGroup, StringComparer.Ordinal).SelectMany(group => group);
    }

    /// <summary>The section a feature group's toggles sit in: its name with a capital, as the reference's headings.
    /// </summary>
    public static string SectionOf(string group)
    {
        ArgumentException.ThrowIfNullOrEmpty(group);
        return string.Concat(char.ToUpperInvariant(group[0]).ToString(), group[1..]);
    }
}
