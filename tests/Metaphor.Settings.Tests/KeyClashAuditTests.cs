using Metaphor.Core.Input;
using Metaphor.Core.Settings;
using Metaphor.Features.Battle;
using Metaphor.Features.Dialogue;
using Metaphor.Features.Field;
using Metaphor.Features.Menus;

namespace Metaphor.Settings.Tests;

/// <summary>#1716: the audit over every mod binding. Mod keys against each other and against the game's keyboard
/// defaults are <see cref="KeyClashes.Find"/> and <see cref="GameKeyClashTests"/>; this adds the pad side (each mod
/// chord against the game's default pad buttons, <see cref="GameKeyUses.ClashingPad"/>, from
/// docs/raw-sources/action-default-pad-masks-by-log-2026-12-01c.md, game build 548ddc95, Steam 18330018), every mod
/// pad chord against every other per context, and the number keys listed for the maintainer. The idea of the audit
/// comes from Unseen Desire 0.2.0 (docs/raw-sources/unseen-desire-0.2.0-2026-12-06.md; CREDITS.md).</summary>
[Trait("Category", "Unit")]
public sealed class KeyClashAuditTests
{
    // The pad overlaps left: the setting path and why it stands. Chords with a held button (LT and RT for the settings
    // and help buttons, a bumper or a trigger for the others) are not audited against the game's single buttons: the
    // first button of a chord still reaches the game as it goes down (PadChordAliases, #1188), so every chord shares its
    // buttons with the game by design, and F2's clash question says so. Only single-button bindings are audited here;
    // chords are audited against each other.
    private static readonly Dictionary<string, string> AllowedPadOverlaps = new()
    {
        ["battle.statusButtons"] = "L3 is the game's Retry in a battle; kept on purpose, changeable in F2 (#925, #1166).",
        ["battle.commandWheelHoldButton"] =
            "R3 is the game's Auto Battle; the wheel is held, not tapped, so a tap stays the game's (#1094).",
    };

    // The number keys the mod binds by default (0x30 to 0x39): the setting path and a note for the maintainer.
    private static readonly Dictionary<string, string> NumberKeys = new()
    {
        ["dialogue.flagKey"] = "8 is the description flag key (#1021); the maintainer hit it reaching for F8 in run 3 " +
            "(2026-12-05). Whether 8 stays is the maintainer's call.",
        ["battle.partySlot1Key"] = "1 to 4 say the party members when held (#1739); a tap of 1 to 3 is the game's.",
        ["battle.partySlot2Key"] = "As partySlot1Key.",
        ["battle.partySlot3Key"] = "As partySlot1Key.",
        ["battle.partySlot4Key"] = "As partySlot1Key; 4 is no battle key in the game's table, so it acts at once.",
        ["field.overviewKey"] = "6 says the area overview (#2169), testing: no game action has 6, and a press by " +
            "mistake only speaks.",
        ["field.collectablesListSecondKey"] = "5 lists the chests and items (#2407): the game's only 5 is Assist, " +
            "in a battle.",
        ["battle.commandWheelSecondKey"] = "9 says the command wheel (#2407): the game's only 9 is Royal Virtues, " +
            "in the field.",
    };

    // #1739: no mod key, whether it shares by hold or tap or not, takes a key the game holds or repeats (movement, cursor
    // cycling) where both are live, on the keyboard or as a pad binding with no held-back button.
    [Fact]
    public void NoModBindingSharesAKeyTheGameHoldsOrRepeats()
    {
        var keys = Active.Where(entry => entry.Key.Key is not null && !entry.Key.WithCtrl)
            .Select(entry => (Path: $"{entry.Key.Key!.Group}.{entry.Key.Key.Name}",
                Uses: GameKeyUses.Clashing(entry.Key.Key.Default, entry.Places, BoundKeys.Defaults)));
        var pads = Active.Where(entry => PadMask(entry.Key) is var mask && mask != 0 &&
                (mask & ShoulderTaps.Holdable) == 0)
            .Select(entry => (Path: $"{entry.Key.Button!.Group}.{entry.Key.Button.Name}",
                Uses: GameKeyUses.ClashingPad(PadMask(entry.Key), entry.Places, BoundKeys.Defaults)));
        var held = keys.Concat(pads)
            .Where(pair => pair.Uses.Any(use => use.Held))
            .Select(pair => $"{pair.Path} ({GameKeyUses.Said([.. pair.Uses.Where(use => use.Held)])})")
            .Distinct()
            .ToList();

        Assert.True(held.Count == 0, string.Join("; ", held));
    }

    // #1739: a key that shares by hold or tap overlaps only keys the game acts on as a tap, and the party keys share
    // 1 to 3 with the game's battle keys while 4 is free.
    [Fact]
    public void ThePartyKeysShareOneToThreeByHoldOrTap()
    {
        var shared = Active.Where(entry => entry.Key.HoldOrTap).ToList();
        var shares = shared.Select(entry =>
            GameKeyUses.Share(GameKeyUses.Clashing(entry.Key.Key!.Default, entry.Places, BoundKeys.Defaults))).ToList();

        Assert.Equal([0x31, 0x32, 0x33, 0x34], shared.Select(entry => entry.Key.Key!.Default));
        Assert.Equal([KeyShare.HoldOrTap, KeyShare.HoldOrTap, KeyShare.HoldOrTap, KeyShare.Free], shares);
    }

    // #2055: the dev-mode map jump's keys and chords, on no list since players never have them, clash with nothing: it
    // answers everywhere, so it is audited against every place, and against the hidden keys and the story jump's too.
    [Fact]
    public void TheMapJumpsKeysAndChordsAreFree()
    {
        int[] keys = [MapJumpControl.NextKey, MapJumpControl.JumpKey];
        int[] chords = [MapJumpControl.NextChord, MapJumpControl.JumpChord];
        var places = Enum.GetValues<KeyPlaces>().Aggregate((all, place) => all | place);
        var taken = Entries.Where(entry => entry.Key.Fixed is null).ToList();

        Assert.All(keys, key =>
        {
            Assert.True(BindingNames.Listed(key));
            Assert.DoesNotContain(key, taken.Where(entry => entry.Key.Key is not null).Select(entry => entry.Key.Key!.Default));
            Assert.Empty(GameKeyUses.Clashing(key, places, BoundKeys.Defaults));
            Assert.DoesNotContain(key, new List<int> { StoryJumpControl.NextKey, StoryJumpControl.PreviousKey });
        });
        Assert.All(chords, chord =>
        {
            Assert.DoesNotContain(chord, taken.Select(entry => PadMask(entry.Key)));
            Assert.DoesNotContain(chord, new List<int>
            {
                StoryJumpControl.HoldButtons | StoryJumpControl.NextButton,
                StoryJumpControl.HoldButtons | StoryJumpControl.PreviousButton,
            });
        });
    }

    private static IEnumerable<KeyEntry> Entries =>
        [.. MenuKeys.All, .. DialogueKeys.All, .. FieldKeys.All, .. BattleKeys.All];

    private static IEnumerable<KeyEntry> Active =>
        Entries.Where(entry => !entry.Key.Hidden && entry.Key.Fixed is null);

    private static int PadMask(ModKey key)
    {
        var hold = key.Hold?.Default ?? 0;
        return key.Button is null || key.Button.Default == 0 || (key.Hold is not null && hold == 0)
            ? 0
            : hold | key.Button.Default;
    }

    // #1721: a chord of more than one button with a held-back button in it (a trigger, as the mark chord's LT and RT) is
    // built by holding that button first, so only its last button completes it and nothing reaches the game early.
    private static bool HeldBack(ModKey key) =>
        key.Button is { Default: var mask } && (mask & (mask - 1)) != 0 && (mask & ShoulderTaps.Holdable) != 0;

    [Fact]
    public void TheMarkChordIsAHeldBackChordNotAnAllowedOverlap()
    {
        var mark = Active.Single(entry => entry.Key.Button?.Name == "markButtons").Key;

        Assert.True(HeldBack(mark));
        Assert.DoesNotContain("report.markButtons", AllowedPadOverlaps.Keys);
    }

    [Fact]
    public void NoModPadChordSharesAGameDefaultButtonInAContextWhereBothAreLive()
    {
        var clashes = Active
            .Where(entry => PadMask(entry.Key) != 0 && entry.Key.Hold is null && !HeldBack(entry.Key))
            .DistinctBy(entry => (entry.Key.Button!.Group, entry.Key.Button.Name))
            .Select(entry => (Path: $"{entry.Key.Button!.Group}.{entry.Key.Button.Name}",
                Uses: GameKeyUses.ClashingPad(entry.Key.Button.Default, entry.Places, BoundKeys.Defaults)))
            .Where(pair => pair.Uses.Count > 0 && !AllowedPadOverlaps.ContainsKey(pair.Path))
            .Select(pair => $"{pair.Path} ({GameKeyUses.Said(pair.Uses)})")
            .ToList();

        Assert.True(clashes.Count == 0, string.Join("; ", clashes));
    }

    // The allowlist is only what still clashes: an entry that no longer does is deleted.
    [Fact]
    public void EveryAllowedPadOverlapStillOverlaps()
    {
        var live = Active
            .Where(entry => entry.Key.Button is not null && entry.Key.Hold is null)
            .Where(entry => GameKeyUses.ClashingPad(entry.Key.Button!.Default, entry.Places, BoundKeys.Defaults).Count > 0)
            .Select(entry => $"{entry.Key.Button!.Group}.{entry.Key.Button.Name}")
            .ToHashSet();

        Assert.All(AllowedPadOverlaps.Keys, path => Assert.Contains(path, live));
    }

    [Fact]
    public void NoTwoModPadChordsClashInOnePlace()
    {
        var chords = Active.Where(entry => PadMask(entry.Key) != 0).ToList();
        var clashes = new List<string>();
        for (var i = 0; i < chords.Count; i++)
        {
            for (var j = i + 1; j < chords.Count; j++)
            {
                if (chords[i].Key.Button == chords[j].Key.Button && chords[i].Key.Hold == chords[j].Key.Hold)
                {
                    continue;
                }
                if (KeyClashes.Overlap(chords[i].Places, chords[j].Places) &&
                    KeyClashes.PadsClash(PadMask(chords[i].Key), PadMask(chords[j].Key)))
                {
                    clashes.Add($"{chords[i].Key.Button!.Name} and {chords[j].Key.Button!.Name}");
                }
            }
        }

        Assert.True(clashes.Count == 0, string.Join("; ", clashes));
    }

    // #1787: the keys with no pad binding of their own, by setting path, and why. Every other player action has a pad
    // button or chord, so a pad-only player reaches it (the maintainer's rule on #1787).
    private static readonly Dictionary<string, string> KeyOnly = new()
    {
        ["field.reloadSoundsKey"] = "A dev aid for sound designers: reloads the navigation sound files (#1787 allows it).",
        ["field.cursorKey"] = "Held for the arrow keys; on the pad the cursor is LB held with the right stick, a stick.",
        ["battle.partyDetailPreviousKey"] = "The detail before in a cycle of four: the pad's next (LB with View) " +
            "reaches every detail, and the battle's LB layer has no button left.",
    };

    [Fact]
    public void EveryPlayerActionWithAKeyHasAPadBinding()
    {
        var padded = Active.Where(entry => PadMask(entry.Key) != 0).ToList();
        var missing = Active
            // A second key (#2407) is its F-key's action, whose own entry has the pad binding.
            .Where(entry => entry.Key.Key is { Default: not 0 } && !entry.Key.IsSecondKey)
            .Where(entry => PadMask(entry.Key) == 0 && !padded.Any(other =>
                other.Key.Does == entry.Key.Does && KeyClashes.Overlap(other.Places, entry.Places)))
            .Select(entry => $"{entry.Key.Key!.Group}.{entry.Key.Key.Name}")
            .Where(path => !KeyOnly.ContainsKey(path))
            .Distinct()
            .ToList();

        Assert.True(missing.Count == 0, "No pad binding: " + string.Join(", ", missing));
    }

    // The mod's settings menu's own pad buttons (KeyRebinding.SettingsMenuButtons): A, B, X, the D-pad, the shoulders
    // and the triggers. A pad binding that works in the settings menu may hold the triggers but must end on another
    // button, or F2 refuses to reset it and the menu takes the press (#1787's review: LT+RT+B closed the menu).
    private const int SettingsMenuButtons = 0x4000 | 0x2000 | 0x8000 | 0x0010 | 0x0040 | 0x0080 | 0x0020 | 0x0400 |
        0x0800 | 0x0100 | 0x0200;

    [Fact]
    public void NoPadBindingInTheSettingsMenuEndsOnOneOfItsOwnButtons()
    {
        var taken = Active
            .Where(entry => entry.Places.HasFlag(KeyPlaces.SettingsMenu) && entry.Key.Button is { Default: not 0 })
            .Where(entry => (entry.Key.Button!.Default & ~ShoulderTaps.Triggers & SettingsMenuButtons) != 0)
            .Select(entry => $"{entry.Key.Button!.Group}.{entry.Key.Button.Name}")
            .ToList();

        Assert.True(taken.Count == 0, string.Join(", ", taken));
    }

    // The allowlist is only keys still without a pad binding.
    [Fact]
    public void EveryKeyOnlyActionStillHasNoPadBinding()
    {
        var keyOnly = Active.Where(entry => entry.Key.Key is not null && PadMask(entry.Key) == 0)
            .Select(entry => $"{entry.Key.Key!.Group}.{entry.Key.Key.Name}")
            .ToHashSet();

        Assert.All(KeyOnly.Keys, path => Assert.Contains(path, keyOnly));
    }

    // Number keys are the ones the maintainer reached for by mistake (run 3, 2026-12-05); every one the mod binds is
    // listed here with its note, so a new one fails until it is seen.
    [Fact]
    public void EveryNumberKeyTheModBindsIsListed()
    {
        var found = Active
            .Where(entry => entry.Key.Key is { Default: >= 0x30 and <= 0x39 })
            .Select(entry => $"{entry.Key.Key!.Group}.{entry.Key.Key.Name}")
            .Distinct()
            .Order()
            .ToList();

        Assert.Equal(NumberKeys.Keys.Order(), found);
    }
}
