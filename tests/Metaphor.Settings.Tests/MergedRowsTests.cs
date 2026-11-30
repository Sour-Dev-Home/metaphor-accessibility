using Metaphor.Core.Settings;
using Metaphor.Features.Menus;

namespace Metaphor.Settings.Tests;

/// <summary>The merged and renamed F2 rows of #1174 (decisions 9 and 10): one Sonar row for its toggle and mode, the
/// master volume standing for "Sound cues" too, and Battle rows without the leading "Battle". Older settings files
/// keep working: the keys they use are still read.</summary>
[Trait("Category", "Unit")]
public sealed class MergedRowsTests
{
    private static readonly SettingCatalogue Catalogue = SettingCatalogue.From(SettingsReference.AllFeatures.Modules());

    private static readonly IReadOnlyList<PlayerSetting> Rows = PlayerSettings.Rows(
        Catalogue, [], feature => feature is MenusFeature.SettingsMenu);

    private static PlayerSetting Row(string key) => Rows.Single(row => row.Key == key);

    private static ModSettings Parse(string json) => ModSettings.Parse(json, Catalogue, _ => { });

    [Theory]
    [InlineData("{}", "always")]
    [InlineData("""{ "field": { "sonar": false } }""", "off")]
    [InlineData("""{ "field": { "sonar": true } }""", "always")]
    [InlineData("""{ "field": { "sonar": true }, "limits": { "field": { "sonarMode": 1 } } }""", "always")]
    [InlineData("""{ "field": { "sonar": true }, "limits": { "field": { "sonarMode": 2 } } }""", "while held")]
    [InlineData("""{ "field": { "sonar": true }, "limits": { "field": { "sonarMode": 0 } } }""", "off")]
    [InlineData("""{ "field": { "sonar": false }, "limits": { "field": { "sonarMode": 2 } } }""", "off")]
    public void AnOldFilesSonarToggleAndModeLoadAsOneWord(string file, string said) =>
        Assert.Equal(said, Row("field.sonar").Value(Parse(file)));

    [Fact]
    public void ThereIsNoSeparateSonarModeRow() =>
        Assert.DoesNotContain(Rows, row => row.Spoken == "Sonar mode" || row.Key == "limits.field.sonarMode");

    [Fact]
    public void TheSonarRowMovesBetweenItsThreeWordsWithoutWrappingOnAMove()
    {
        var row = Row("field.sonar");
        var off = Parse("""{ "field": { "sonar": false } }""");
        var held = Parse("""{ "field": { "sonar": true }, "limits": { "field": { "sonarMode": 2 } } }""");

        Assert.Null(row.Change(off, -1));
        var always = row.Change(off, 1)!;
        Assert.Equal(["limits", "field", "sonarMode"], always.Path);
        Assert.Equal("1", always.Json);
        Assert.Equal("true", always.Also.Single().Json);
        Assert.Equal(["field", "sonar"], always.Also.Single().Path);
        Assert.Equal("2", row.Change(Parse("""{ "field": { "sonar": true } }"""), 1)!.Json);
        Assert.Null(row.Change(held, 1));
        var toOff = row.Change(Parse("""{ "field": { "sonar": true } }"""), -1)!;
        Assert.Equal(["field", "sonar"], toOff.Path);
        Assert.Equal("false", toOff.Json);
        Assert.Equal("false", row.Activate(held)!.Json);
    }

    [Fact]
    public void TheMasterVolumeStandsForSoundCuesOffToo()
    {
        Assert.DoesNotContain(Rows, row => row.Spoken == "Sound cues");
        var volume = Row("soundCueVolume");
        var old = Parse("""{ "soundCues": false, "soundCueVolume": 40 }""");

        Assert.Equal("0", volume.Value(old));
        Assert.Equal("60", volume.Value(Parse("{}")));
        var raised = volume.Change(old, 1)!;
        Assert.Equal("5", raised.Json);
        Assert.Equal("true", raised.Also.Single().Json);
        Assert.Equal(["soundCues"], raised.Also.Single().Path);
        Assert.Empty(volume.Change(Parse("{}"), 1)!.Also);
    }

    [Fact]
    public void BattleRowsDropTheLeadingBattleInTheBattleSection()
    {
        var battle = SettingsLayout.Arrange(Rows, advanced: true).Where(row => row.Section == SettingsLayout.Battle)
            .Where(row => row.Key != "speech.battleHitSpeech").ToList();

        Assert.NotEmpty(battle);
        Assert.DoesNotContain(battle, row => row.Spoken.StartsWith("Battle ", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(battle, row => row.Spoken == "Hits");
    }
}
