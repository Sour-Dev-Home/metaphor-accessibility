using Metaphor.Core.Input;
using Metaphor.Core.Settings;
using Metaphor.Features.Battle;
using Metaphor.Features.Dialogue;
using Metaphor.Features.Field;
using Metaphor.Features.Menus;

namespace Metaphor.Settings.Tests;

/// <summary>#1037, the maintainer's audit of 2026-12-19: F3 is "tell me more" in every place, and R3 is never two things
/// in one. Every mod binding on F3 or R3, alone or in a chord, is pinned here by place, so a new one fails until it is
/// checked against this table and the game's own R3 (Reset Camera in the field, #828; Auto Battle in a battle, #1094;
/// the game's pad defaults in docs/raw-sources/action-default-pad-masks-by-log-2026-12-01c.md, game build 548ddc95,
/// Steam build 18330018). Mod against mod in one place is <see cref="KeyClashes.Find"/>'s, held empty by
/// <see cref="GameKeyClashTests"/>; mod chords against each other are <see cref="KeyClashAuditTests"/>'.</summary>
[Trait("Category", "Unit")]
public sealed class TellMeMoreBindingsTests
{
    private const int F3 = 0x72;
    private const int R3 = 0x0004;

    // Every mod binding with R3 in it, by setting path, place and pad mask. Alone, R3 is "tell me more" in dialogue and
    // menus (the F2 settings menu too) and the command wheel's hold in a battle, where a tap stays the game's Auto Battle
    // (#1094). In the field it is only ever chorded (RB for the scan, LB with the map cursor out for a bookmark), since
    // alone it is the game's Reset Camera there (#828, by ear 2026-11-23).
    private static readonly string[] R3Bindings =
    [
        "battle.commandWheelHoldButton Battle 0004",
        "dialogue.detailsButtons Dialogue 0004",
        "field.bookmarkButton Field 0404",
        "field.scanButtons Field 0804",
        "menus.detailsButtons Menu 0004",
        "menus.detailsButtons SettingsMenu 0004",
    ];

    // Every mod binding on F3: one "tell me more" key per place (#1037).
    private static readonly string[] F3Bindings =
    [
        "battle.detailsKey Battle",
        "dialogue.detailsKey Dialogue",
        "field.overviewDetailsKey Field",
        "menus.detailsKey Menu",
        "menus.detailsKey SettingsMenu",
    ];

    [Fact]
    public void EveryR3BindingIsOneTheAuditChecked()
    {
        var r3 = Active.Where(entry => (PadMask(entry.Key) & R3) != 0)
            .Select(entry => $"{entry.Key.Button!.Group}.{entry.Key.Button.Name} {entry.Places} {PadMask(entry.Key):x4}")
            .Distinct().Order();

        Assert.Equal(R3Bindings, r3);
    }

    [Fact]
    public void F3IsOneTellMeMoreKeyInEachPlace()
    {
        var f3 = Active.Where(entry => entry.Key.Key?.Default == F3).ToList();

        Assert.Equal(
            F3Bindings,
            f3.Select(entry => $"{entry.Key.Key!.Group}.{entry.Key.Key.Name} {entry.Places}").Distinct().Order());
        Assert.All(f3, entry => Assert.Single(
            f3.Where(other => KeyClashes.Overlap(other.Places, entry.Places))
                .Select(other => $"{other.Key.Key!.Group}.{other.Key.Key.Name}").Distinct()));
    }

    [Fact]
    public void R3AloneIsAtMostOneModActionInEachPlaceAndNeverTheFields()
    {
        var alone = Active.Where(entry => PadMask(entry.Key) == R3).ToList();

        Assert.All(alone, entry => Assert.Single(
            alone.Where(other => KeyClashes.Overlap(other.Places, entry.Places))
                .Select(other => $"{other.Key.Button!.Group}.{other.Key.Button.Name}").Distinct()));
        Assert.DoesNotContain(alone, entry => entry.Places.HasFlag(KeyPlaces.Field));
    }

    // Where the game's pad defaults put R3 on a prompt bar: a battle's Auto Battle only, which the command wheel shares by
    // hold or tap (KeyClashAuditTests.AllowedPadOverlaps). The field's Reset Camera is on no prompt bar; the test above
    // keeps R3 alone out of the field instead.
    [Fact]
    public void TheGamesR3IsOnABattlesBarOnly()
    {
        var places = new[] { KeyPlaces.Dialogue, KeyPlaces.Menu, KeyPlaces.Field, KeyPlaces.Battle }
            .Where(place => GameKeyUses.ClashingPad(R3, place, BoundKeys.Defaults).Count > 0);

        Assert.Equal([KeyPlaces.Battle], places);
    }

    private static IEnumerable<KeyEntry> Active =>
        new KeyEntry[][] { [.. MenuKeys.All], [.. DialogueKeys.All], [.. FieldKeys.All], [.. BattleKeys.All] }
            .SelectMany(list => list).Where(entry => !entry.Key.Hidden && entry.Key.Fixed is null);

    private static int PadMask(ModKey key) =>
        key.Button is null || key.Button.Default == 0 ? 0 : (key.Hold?.Default ?? 0) | key.Button.Default;
}
