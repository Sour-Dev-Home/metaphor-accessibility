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
        ["report.markButtons"] = "View+Menu is a two-button chord with no held button, so its first button reaches the game's View or Menu: filed as #1721.",
    };

    // The number keys the mod binds by default (0x30 to 0x39): the setting path and a note for the maintainer.
    private static readonly Dictionary<string, string> NumberKeys = new()
    {
        ["dialogue.flagKey"] = "8 is the description flag key (#1021); the maintainer hit it reaching for F8 in run 3 " +
            "(2026-12-05). Whether 8 stays is the maintainer's call.",
    };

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

    [Fact]
    public void NoModPadChordSharesAGameDefaultButtonInAContextWhereBothAreLive()
    {
        var clashes = Active
            .Where(entry => PadMask(entry.Key) != 0 && entry.Key.Hold is null)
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
