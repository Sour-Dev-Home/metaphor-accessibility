using Metaphor.Core.Settings;
using Metaphor.Features.Menus;

namespace Metaphor.Settings.Tests;

/// <summary>The presets over every module's real settings (#1174): the installer's file, which the Preset row reads
/// too, names only rows that exist, turns off only what is on by default and never a testing feature, and choosing a
/// preset in F2 leaves the settings that row reads as that preset.</summary>
[Trait("Category", "Unit")]
public sealed class SettingPresetsTests
{
    private static readonly SettingCatalogue Catalogue = SettingCatalogue.From(SettingsReference.AllFeatures.Modules());

    private static readonly IReadOnlyList<PlayerSetting> Rows = PlayerSettings.Rows(
        Catalogue, [new KeySetting(PlayerSettings.Keys, "Repeat the last line", _ => "R")],
        feature => feature is MenusFeature.SettingsMenu);

    private static ModSettings Parse(string? json) => ModSettings.Parse(json, Catalogue, _ => { });

    private static string Apply(string? json, SettingChange change)
    {
        var text = json;
        foreach (var each in new[] { change }.Concat(change.Also))
        {
            text = SettingsText.Set(text, each.Path, each.Json);
        }
        return text!;
    }

    [Fact]
    public void ThePresetsAreFullSomeSightAndMostSight() =>
        Assert.Equal(["Full", "Some sight", "Most sight"], SettingPresets.All.Select(preset => preset.Spoken));

    [Fact]
    public void EveryKeyAPresetSetsIsADefaultOnRowThatIsNotBeingTested()
    {
        foreach (var key in SettingPresets.Keys)
        {
            if (key == "soundCues")
            {
                Assert.True(ModSettings.Defaults.SoundCues);
                continue;
            }
            var row = Assert.Single(Rows.OfType<ToggleSetting>(), toggle => toggle.Key == key);
            Assert.False(row.Testing, $"{key} is a testing feature");
            Assert.True(row.Read(ModSettings.Defaults), $"{key} is off by default");
        }
    }

    [Fact]
    public void NoPresetSetsPositionsOrTheSpeechChoice()
    {
        Assert.DoesNotContain("speech.positions", SettingPresets.Keys);
        Assert.DoesNotContain("voicedLines", SettingPresets.Keys);
    }

    [Theory]
    [InlineData("""{ "None": {}, "Some": { "field": { "reach": true } } }""")]
    [InlineData("""{ "Few": {} }""")]
    [InlineData("[]")]
    public void AFileThatTurnsSomethingOnOrNamesNoPresetIsRefused(string json) =>
        Assert.Throws<InvalidDataException>(() => SettingPresets.Parse(json));

    [Fact]
    public void ADefaultFileReadsAsFull() => Assert.Equal("Full", new PresetRow(Rows).Value(Parse(null)));

    [Theory]
    [InlineData(0, "Full")]
    [InlineData(1, "Some sight")]
    [InlineData(2, "Most sight")]
    public void ChoosingAPresetLeavesTheRowReadingIt(int steps, string spoken)
    {
        var row = new PresetRow(Rows);
        // One of the player's own changes: Custom, so the first choice asks.
        var json = SettingsText.Set(null, ["speech", "calendar"], "false");
        Assert.Equal("Custom", row.Value(Parse(json)));
        var first = row.Activate(Parse(json))!;
        Assert.NotNull(first.Ask);
        json = Apply(json, first);
        for (var step = 0; step < steps; step++)
        {
            var next = row.Change(Parse(json), 1)!;
            Assert.Null(next.Ask);
            json = Apply(json, next);
        }

        Assert.Equal(spoken, row.Value(Parse(json)));
    }

    [Fact]
    public void ChoosingAPresetNeverTouchesPositionsOrVoicedLines()
    {
        var row = new PresetRow(Rows);
        var json = SettingsText.Set(SettingsText.Set(null, ["speech", "positions"], "\"never\""), ["voicedLines"], "\"nothing\"");
        var most = row.Activate(Parse(json))!;
        json = Apply(json, most);
        json = Apply(json, row.Change(Parse(json), 1)!);

        Assert.Equal("Most sight", row.Value(Parse(json)));
        var settings = Parse(json);
        Assert.Equal(PositionLevel.Never, (PositionLevel)settings.Choice(SpokenChoices.Positions));
        Assert.Equal(VoicedLinesMode.Nothing, settings.VoicedLines);
    }
}
