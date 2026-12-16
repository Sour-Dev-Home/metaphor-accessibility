namespace Metaphor.Core.Settings;

/// <summary>Where each row sits in the settings menu (#1174): sections by the player's task, from the proposed tree in
/// <c>docs/contributors/explanation/settings-menu-review.md</c>. The settings file keeps its groups (<c>speech</c>,
/// <c>field</c>); a row's section here is how F2 lists it, by its <see cref="PlayerSetting.Key"/>. Start repeats a
/// fixed list of rows from their home sections, advanced rows are listed only while "Show advanced settings" is on,
/// and a testing row goes to the end of its group.</summary>
public static partial class SettingsLayout
{
    /// <summary>The new player's rows, each also in its home section.</summary>
    public const string Start = "Start";

    public const string Dialogue = "Dialogue and story";

    public const string Menus = "Menus";

    public const string Battle = "Battle";

    public const string Exploring = "Exploring";

    public const string Sounds = "Sounds and volume";

    public const string Controls = "Controls and keys";

    public const string Help = "Help and tips";

    /// <summary>The <see cref="PlayerSetting.Key"/> of the "Preset" row (<see cref="PresetRow"/>).</summary>
    public const string PresetKey = "preset";

    /// <summary>The <see cref="PlayerSetting.Key"/> of the "Replay tips" row.</summary>
    public const string ReplayTipsKey = "replayTips";

    /// <summary>The <see cref="PlayerSetting.Key"/> of the "Hear what's new" row (#2078).</summary>
    public const string WhatsNewKey = "whatsNew";

    /// <summary>The <see cref="PlayerSetting.Key"/> of the row that runs the first-launch setup again.</summary>
    public const string SetupKey = "setup";

    /// <summary>The <see cref="PlayerSetting.Key"/> of the "Hear the key list" row.</summary>
    public const string KeyListKey = "keyList";

    /// <summary>The <see cref="PlayerSetting.Key"/> of the "Reset all keys" row (#1166).</summary>
    public const string ResetAllKeysKey = "resetAllKeys";

    /// <summary>The <see cref="PlayerSetting.Key"/> F2's key rows share in each sub-group (#1166): where the key works,
    /// <c>menus</c> (anywhere, menus or the settings menu), <c>dialogue</c>, <c>field</c> or <c>battle</c>.</summary>
    public static string KeyRowsKey(string where) => $"keyRows.{where}";

    /// <summary>The <see cref="PlayerSetting.Key"/> every "Hear the sounds" preview row shares.</summary>
    public const string HearTheSoundsKey = "hearTheSounds";

    /// <summary>The "Show advanced settings" row's key: its path in the file.</summary>
    public const string AdvancedKey = "speech.settingsMenuAdvanced";

    /// <summary>The sections in F2's order.</summary>
    public static IReadOnlyList<string> Sections { get; } =
        [Start, Dialogue, Menus, Battle, Exploring, Sounds, Controls, Help];

    /// <summary>Where a row with <paramref name="Key"/> lives: its section, its sub-group (null for none) and whether it
    /// is advanced.</summary>
    public sealed record Place(string Key, string Section, string? SubGroup, bool Advanced);

    /// <summary>Every home place, in F2's order; Start's rows are <see cref="StartKeys"/>.</summary>
    public static IReadOnlyList<Place> Places { get; } = [.. Tree.SelectMany(block =>
        block.Common.Select(key => new Place(key, block.Section, block.SubGroup, false))
            .Concat(block.Advanced.Select(key => new Place(key, block.Section, block.SubGroup, true))))];

    private static readonly Dictionary<string, (int Order, Place Place)> ByKey =
        Places.Select((place, order) => (place, order)).ToDictionary(
            pair => pair.place.Key, pair => (pair.order, pair.place), StringComparer.Ordinal);

    /// <summary>The home place of the row with <paramref name="key"/>; null for a key the tree doesn't place.</summary>
    public static Place? PlaceOf(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        return ByKey.TryGetValue(key, out var entry) ? entry.Place : null;
    }

    /// <summary><paramref name="rows"/> as F2 lists them: each in its home section and sub-group in the tree's order,
    /// Start's rows first, advanced rows only while <paramref name="advanced"/>. A section of
    /// <see cref="PlayerSettings.SubGroupsOver"/> rows or fewer stays flat (#1098), and a testing row goes to the end of
    /// its group. A row the tree doesn't place keeps its own section, after the tree's.</summary>
    public static IReadOnlyList<PlayerSetting> Arrange(IEnumerable<PlayerSetting> rows, bool advanced)
    {
        ArgumentNullException.ThrowIfNull(rows);
        List<string> unplaced = [];
        var homed = rows.Select((row, at) =>
            {
                if (ByKey.TryGetValue(row.Key, out var entry))
                {
                    var place = entry.Place;
                    var section = IndexOf(place.Section);
                    return (Row: row with { Section = place.Section, SubGroup = place.SubGroup, Advanced = place.Advanced },
                        Section: section, entry.Order, At: at);
                }
                if (!unplaced.Contains(row.Section))
                {
                    unplaced.Add(row.Section);
                }
                return (Row: row, Section: Sections.Count + unplaced.IndexOf(row.Section), Order: 0, At: at);
            })
            .ToList()
            .OrderBy(entry => entry.Section).ThenBy(entry => entry.Order).ThenBy(entry => entry.At)
            .Select(entry => entry.Row)
            .Where(row => advanced || !row.Advanced)
            .ToList();
        var start = StartKeys.Select(key => homed.FirstOrDefault(row => row.Key == key))
            .OfType<PlayerSetting>()
            .Select(row => row with { Section = Start, SubGroup = null });
        return [.. start.Concat(homed)
            .GroupBy(row => row.Section, StringComparer.Ordinal)
            .SelectMany(section => PlayerSettings.SubGrouped([.. section]))
            .GroupBy(row => (row.Section, row.SubGroup))
            .SelectMany(group => group.OrderBy(row => row.Testing))];
    }

    private static int IndexOf(string section)
    {
        for (var i = 0; i < Sections.Count; i++)
        {
            if (Sections[i] == section)
            {
                return i;
            }
        }
        throw new InvalidOperationException($"{section} is not a section");
    }

    // A run of keys in one section and sub-group: the common ones, then the advanced ones.
    private sealed record Block(string Section, string? SubGroup, string[] Common, string[] Advanced);
}
