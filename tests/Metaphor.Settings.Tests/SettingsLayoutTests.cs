using Metaphor.Core.Settings;
using Metaphor.Features.Battle;
using Metaphor.Features.Dialogue;
using Metaphor.Features.Field;
using Metaphor.Features.Menus;

namespace Metaphor.Settings.Tests;

/// <summary>F2's sections by task over every module's settings (#1174, the review's proposed tree): every row has a
/// home, the sections and sub-groups come in the tree's order, Start repeats its rows, advanced rows wait for "Show
/// advanced settings", and testing rows end their group.</summary>
[Trait("Category", "Unit")]
public sealed class SettingsLayoutTests
{
    private static readonly IReadOnlyList<PlayerSetting> Rows =
    [
        .. PlayerSettings.Rows(
            SettingCatalogue.From(SettingsReference.AllFeatures.Modules()),
            [new KeySetting(PlayerSettings.Keys, "Repeat the last line", _ => "R")],
            feature => feature is MenusFeature.SettingsMenu),
        new Fake(SettingsLayout.PresetKey, "Preset"),
        new Fake(SettingsLayout.ReplayTipsKey, "Replay tips"),
        new Fake(SettingsLayout.SetupKey, "Run the first-launch setup again"),
        new Fake(SettingsLayout.KeyListKey, "Hear the key list"),
        new Fake(SettingsLayout.HearTheSoundsKey, "Enemy hit"),
        .. new KeyRebinding(
            [.. MenuKeys.All, .. DialogueKeys.All, .. FieldKeys.All, .. BattleKeys.All], [MenuKeys.SettingsKey],
            _ => null).Rows,
    ];

    // #1166, decision 2: the key rows in Controls and keys, in sub-groups by where they work, after the key list.
    [Fact]
    public void TheKeyRowsSitInSubGroupsAfterTheKeyList()
    {
        var controls = Arranged(advanced: false).Where(row => row.Section == SettingsLayout.Controls).ToList();

        Assert.Equal(
            ["Controls", "Keys", "Menu keys", "Dialogue keys", "Exploring keys", "Battle keys"],
            controls.Select(row => row.SubGroup).Distinct());
        Assert.Equal("Hear the key list", controls.First(row => row.SubGroup == "Keys").Spoken);
    }

    private static IReadOnlyList<PlayerSetting> Arranged(bool advanced) => SettingsLayout.Arrange(Rows, advanced);

    private static IEnumerable<string?> SubGroups(IReadOnlyList<PlayerSetting> rows, string section) =>
        rows.Where(row => row.Section == section).Select(row => row.SubGroup).Distinct();

    [Fact]
    public void EveryRowHasAHomeAndEveryPlaceARow()
    {
        Assert.Empty(Rows.Where(row => SettingsLayout.PlaceOf(row.Key) is null).Select(row => row.Key));
        Assert.Empty(SettingsLayout.Places.Select(place => place.Key).Except(Rows.Select(row => row.Key)));
        Assert.Equal(SettingsLayout.Places.Count, SettingsLayout.Places.Select(place => place.Key).Distinct().Count());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheSectionsComeInTheTasksOrder(bool advanced) =>
        Assert.Equal(SettingsLayout.Sections, Arranged(advanced).Select(row => row.Section).Distinct());

    // #1201: Wall sound = noise is ignored while Distance tiers is on, so the row says so and the two sit together.
    [Fact]
    public void WallSoundSaysItNeedsDistanceTiersOffAndSitsBesideThatRow()
    {
        var rows = Arranged(advanced: false);
        var wall = rows.First(row => row.Spoken == "Wall sound");
        var tiers = rows.First(row => row.Spoken == "Distance tiers");
        var catalogue = SettingCatalogue.From(SettingsReference.AllFeatures.Modules());

        Assert.Equal("Walls and sonar", tiers.SubGroup);
        Assert.Equal(wall.SubGroup, tiers.SubGroup);
        Assert.Equal("needs Distance tiers off",
            SettingNeed.Unmet(wall, ModSettings.Parse("""{ "field": { "distanceTiers": true } }""", catalogue, _ => { })
                .WithTesting(true)));
        Assert.Null(SettingNeed.Unmet(
            wall, ModSettings.Parse("""{ "field": { "distanceTiers": false } }""", catalogue, _ => { }).WithTesting(true)));
        Assert.Contains(Arranged(advanced: true), row => row.Spoken == "Sound set");
        Assert.DoesNotContain(Arranged(advanced: true), row => row.Spoken == "Navigation sound set");
    }

    [Fact]
    public void TheLongSectionsSplitIntoTheTreesSubGroupsInOrder()
    {
        var rows = Arranged(advanced: false);
        var all = Arranged(advanced: true);

        Assert.Equal(["Hits and enemies", "Lists and orders", "Turns and results"], SubGroups(rows, SettingsLayout.Battle));
        Assert.Equal(["Finding things", "Guidance", "Walls and sonar", "Enemies", "Map cursor"],
            SubGroups(rows, SettingsLayout.Exploring));
        Assert.Equal(["Finding things", "Guidance", "Walls and sonar", "Enemies", "Map cursor", "Camera"],
            SubGroups(all, SettingsLayout.Exploring));
        Assert.Equal(["Screens", "Screen details"], SubGroups(all, SettingsLayout.Menus));
        Assert.Equal(["Help", "Reporting"], SubGroups(all, SettingsLayout.Help));
        Assert.Equal(["Lines and choices", "Names and places"], SubGroups(all, SettingsLayout.Dialogue));
        Assert.Equal([null], SubGroups(rows, SettingsLayout.Start));
        Assert.Equal([null], SubGroups(rows, SettingsLayout.Dialogue));
        Assert.DoesNotContain(all, row => row.SubGroup == PlayerSettings.OtherSubGroup);
    }

    [Fact]
    public void StartListsTheNewPlayersRowsAndEachIsAlsoInItsHomeSection()
    {
        var rows = Arranged(advanced: false);
        var start = rows.Where(row => row.Section == SettingsLayout.Start).ToList();

        Assert.Equal(
            ["Preset", "Voiced lines", "Speaker names", "Positions", "Sound cue volume", "Battle hit detail", "Replay tips",
                "Run the first-launch setup again", "Show advanced settings"],
            start.Select(row => row.Spoken));
        Assert.All(start, row => Assert.Single(
            rows, home => home.Key == row.Key && home.Section == SettingsLayout.PlaceOf(row.Key)!.Section));
    }

    [Fact]
    public void AdvancedRowsAreHiddenUntilShown()
    {
        var rows = Arranged(advanced: false);
        var all = Arranged(advanced: true);
        var advanced = SettingsLayout.Places.Where(place => place.Advanced).Select(place => place.Key).ToHashSet();

        Assert.DoesNotContain(rows, row => advanced.Contains(row.Key));
        Assert.Contains(all, row => row.Spoken == "Camera tilt");
        Assert.Equal(Rows.Count(row => advanced.Contains(row.Key)), all.Count - rows.Count);
        Assert.Contains(rows, row => row.Spoken == "Show advanced settings" && row.Section == SettingsLayout.Help);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TestingRowsEndTheirGroup(bool advanced)
    {
        var rows = Arranged(advanced);

        foreach (var group in rows.GroupBy(row => (row.Section, row.SubGroup)))
        {
            Assert.Equal(group.OrderBy(row => row.Testing).Select(row => row.Key), group.Select(row => row.Key));
        }
        Assert.Contains(rows, row => row.Testing);
    }

    [Fact]
    public void ADependentNamesItsParent() =>
        Assert.Equal("Hits", Assert.Single(Rows.Single(row => row.Spoken == "Outcomes").Needs).Spoken);

    private sealed record Fake(string Name, string Said) : PlayerSetting("Elsewhere", Said, "")
    {
        public override string Key => Name;

        public override string Value(ModSettings settings) => "press Enter or A";

        public override SettingChange? Change(ModSettings settings, int steps) => null;
    }
}
