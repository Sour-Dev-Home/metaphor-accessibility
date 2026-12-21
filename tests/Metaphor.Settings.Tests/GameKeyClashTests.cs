using Metaphor.Core.Settings;
using Metaphor.Features.Battle;
using Metaphor.Features.Dialogue;
using Metaphor.Features.Field;
using Metaphor.Features.Menus;

namespace Metaphor.Settings.Tests;

/// <summary>#1575: a mod keyboard default may share a game default only where the two are never live in the same
/// context. The F key was the details and description key and the game's fast-forward and Change Name (by ear
/// 2026-12-04). The game's defaults are those recorded in
/// docs/raw-sources/action-default-keys-by-log-2026-12-01c.md (game build 548ddc95, Steam 18330018) as virtual-key
/// codes; where each is live is from Key Configuration's keyboard table read aloud (the maintainer's comment on #1503,
/// 2026-12-04) and the maintainer's research of 2026-12-04, each row <c>[NEEDS VERIFICATION]</c> by ear where noted.
/// </summary>
[Trait("Category", "Unit")]
public sealed class GameKeyClashTests
{
    private const KeyPlaces Everywhere = KeyPlaces.Anywhere | KeyPlaces.Dialogue | KeyPlaces.Menu | KeyPlaces.Field |
        KeyPlaces.Battle | KeyPlaces.SettingsMenu;

    // Each game default key and where one of its actions is live. Keys the game's actions hold that way everywhere:
    // Everywhere. Camera rotation (I, J, K, L) is on Key Configuration's Common tab but not the Battle tab, so Field.
    // GameLive is the keyboard table (GameKeyTable, #1503) plus the log-only keys below, where both name a key the
    // places are joined.
    private static Dictionary<int, KeyPlaces> GameLive => Merge(GameKeyTable.LiveByKey(), LogRecorded);

    private static Dictionary<int, KeyPlaces> Merge(Dictionary<int, KeyPlaces> table, Dictionary<int, KeyPlaces> log)
    {
        var merged = new Dictionary<int, KeyPlaces>(table);
        foreach (var (key, places) in log)
        {
            merged[key] = merged.GetValueOrDefault(key) | places;
        }
        return merged;
    }

    private static readonly Dictionary<int, KeyPlaces> LogRecorded = new()
    {
        [0x57] = Everywhere,
        [0x53] = Everywhere,
        [0x44] = Everywhere,
        [0x41] = Everywhere, // W S D A
        [0x20] = Everywhere,
        [0x43] = Everywhere,
        [0x09] = Everywhere,                      // Space, C, Tab
        [0x33] = Everywhere,
        [0x31] = Everywhere,
        [0x46] = Everywhere,                      // 3, 1, F
        [0x4C] = KeyPlaces.Field,
        [0x4A] = KeyPlaces.Field,
        [0x49] = KeyPlaces.Field,
        [0x4B] = KeyPlaces.Field,
        [0x48] = KeyPlaces.Field | KeyPlaces.Battle,                                        // H: System Commands, Raise Defences
        [0x42] = Everywhere,                                                                // B: Log (Common)
        [0x26] = Everywhere,
        [0x28] = Everywhere,
        [0x25] = Everywhere,
        [0x27] = Everywhere,
        [0x58] = Everywhere,
        [0xA2] = Everywhere,
        [0x30] = Everywhere,
        [0x4D] = KeyPlaces.Field,                                                           // M: Map (Field, Dungeon)
        [0x51] = KeyPlaces.Battle,
        [0xA0] = Everywhere,                                     // Q: Synthesis
        [0x52] = KeyPlaces.Field | KeyPlaces.Battle,                                        // R: Lock On, Use Item
        [0x56] = KeyPlaces.Field,                                                           // V: Blade-ride, Engage
        [0x32] = Everywhere,
        // 9: action 56 only, Royal Virtues, a prompt of the field's bar alone (GamePrompts.Field, the game's own prompt
        // lists, docs/findings/prompt-bar-sets-from-guide-tables.md). That a battle ignores it is [NEEDS VERIFICATION].
        [0x39] = KeyPlaces.Field,
        [0x4E] = Everywhere,                                                                // N: Travellers' Voices (Common)
        [0x37] = Everywhere,
        [0x54] = KeyPlaces.Battle,                                                          // T: Analyse (61 unknown)
        [0x47] = KeyPlaces.Field,                                                           // G: Fae Sight
        [0x34] = Everywhere,
        [0x45] = Everywhere,
        // 5: action 92 only, Assist, on Key Configuration's Battle tab (GameKeyTable).
        [0x35] = KeyPlaces.Battle,
    };

    // The overlaps left: the setting path and why it stands.
    private static readonly Dictionary<string, string> KnownOverlaps = new()
    {
        ["field.nearbyKey"] = "N is Travellers' Voices (Common): checked by ear before it moves (#1575 decision 4).",
        ["field.nextKey"] = "K rotates the field camera: kept on purpose, documented for players (#1575 decision 3).",
        ["field.previousKey"] = "J rotates the field camera: kept on purpose, documented for players (#1575 decision 3).",
        ["field.placeKey"] = "L rotates the field camera: kept on purpose, documented for players (#1575 decision 3).",
        ["field.walkKey"] = "H is System Commands in the field; a testing feature, off by default, moves before it leaves testing.",
        ["field.cursorKey"] = "V is Blade-ride and Engage Squad Battle; a testing feature, off by default, moves before it leaves testing.",
        ["field.bookmarkKey"] = "B is Log, but the mod acts on B only as a chord with the map cursor held out (testing).",
        ["battle.statusKey"] = "B is Log (Common): whether Log opens in a battle is NEEDS VERIFICATION by ear.",
    };

    private static IEnumerable<KeyEntry> Entries => [.. MenuKeys.All, .. DialogueKeys.All, .. FieldKeys.All, .. BattleKeys.All];

    // A key that shares by hold or tap (#1739) may share a tap-only game key; KeyClashAuditTests checks it never shares
    // one the game holds or repeats.
    [Fact]
    public void NoModKeyDefaultSharesAGameKeyInAContextWhereBothAreLive()
    {
        var clashes = Entries
            .Where(entry => !entry.Key.Hidden && entry.Key.Fixed is null && entry.Key.Key is not null &&
                !entry.Key.HoldOrTap)
            .Select(entry => (Binding: entry.Key.Key!, entry.Places))
            .DistinctBy(pair => (pair.Binding.Group, pair.Binding.Name))
            .Where(pair => GameLive.TryGetValue(pair.Binding.Default, out var live) && (live & Expand(pair.Places)) != 0)
            .Select(pair => $"{pair.Binding.Group}.{pair.Binding.Name}=0x{pair.Binding.Default:X2}")
            .Where(clash => !KnownOverlaps.ContainsKey(clash[..clash.IndexOf('=')]))
            .ToList();

        Assert.True(clashes.Count == 0, string.Join(", ", clashes));
    }

    // #1503: the table's rows are the ones read aloud, per tab.
    [Fact]
    public void TheKeyboardTableHoldsTheRowsReadAloudOnEachTab()
    {
        var perTab = GameKeyTable.All.GroupBy(row => row.Tab).ToDictionary(group => group.Key, group => group.Count());

        Assert.Equal(
            new Dictionary<string, int> { ["Common"] = 22, ["Event"] = 3, ["Field"] = 6, ["Dungeon"] = 9, ["Battle"] = 10 },
            perTab);
        Assert.Equal(GameKeyTable.All.Count, GameKeyTable.All.Select(row => (row.Tab, row.Row)).Distinct().Count());
    }

    // #1503: keys only the table (not the 2026-12-01c log) puts in a place the mod's keys then clash with.
    [Fact]
    public void TheTableAloneMarksTheFieldAndEventKeysLive()
    {
        var live = GameKeyTable.LiveByKey();

        Assert.Equal(KeyPlaces.Field, live[0x47]);                       // G: Fae Sight
        Assert.True(live[0xA2].HasFlag(KeyPlaces.Dialogue) && live[0xA2].HasFlag(KeyPlaces.Field)); // Ctrl
        Assert.True(live[0x58].HasFlag(KeyPlaces.Dialogue));             // X: Auto Advance
        Assert.True(live[0x30].HasFlag(KeyPlaces.Field));                // 0: Reset Camera
    }

    // #1503: every mod default key that shares a key with the table, listed so a new one is a decision.
    [Fact]
    public void TheModKeysThatShareATableKeyAreTheseOnes()
    {
        var live = GameKeyTable.LiveByKey();
        var sharing = Entries
            .Where(entry => !entry.Key.Hidden && entry.Key.Fixed is null && entry.Key.Key is not null)
            .Where(entry => live.TryGetValue(entry.Key.Key!.Default, out var game) && (game & Expand(entry.Places)) != 0)
            .Select(entry => $"{entry.Key.Key!.Group}.{entry.Key.Key.Name}{(entry.Key.HoldOrTap ? " (hold or tap)" : "")}")
            .Distinct()
            .Order()
            .ToList();

        // Each is in KnownOverlaps above, or shares by hold or tap (#1739) a tap-only key.
        Assert.Equal(
            "battle.partySlot1Key (hold or tap), battle.partySlot3Key (hold or tap), battle.statusKey, " +
            "field.bookmarkKey, field.cursorKey, field.nearbyKey, field.nextKey, field.placeKey, field.previousKey, " +
            "field.walkKey",
            string.Join(", ", sharing));
    }

    // #1029: the screen keys key works anywhere, so it is checked against every game default and every mod key.
    [Fact]
    public void TheScreenKeysKeyIsListedAndClashesWithNothing()
    {
        var entry = Assert.Single(Entries, entry => entry.Key == MenuKeys.ScreenKeys);
        var key = entry.Key.Key!.Default;

        Assert.Equal(0x7A, key);
        Assert.False(GameLive.ContainsKey(key));
        Assert.Single(Entries, other => other.Key.Key?.Default == key);
        Assert.Empty(KeyClashes.Find(ModSettings.Defaults.WithTesting(true), Entries));
    }

    // The allowlist is only what still clashes: an entry that no longer overlaps is deleted.
    [Fact]
    public void EveryKnownOverlapStillOverlaps()
    {
        var live = Entries
            .Where(entry => entry.Key.Key is not null)
            .Where(entry => GameLive.TryGetValue(entry.Key.Key!.Default, out var game) && (game & Expand(entry.Places)) != 0)
            .Select(entry => $"{entry.Key.Key!.Group}.{entry.Key.Key.Name}")
            .ToHashSet();

        Assert.All(KnownOverlaps.Keys, path => Assert.Contains(path, live));
    }

    // The settings menu and Anywhere keys work where any of the others do.
    private static KeyPlaces Expand(KeyPlaces places) => places.HasFlag(KeyPlaces.Anywhere) ? Everywhere : places;
}
