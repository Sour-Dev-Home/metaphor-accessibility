using Metaphor.Core.Settings;

namespace Metaphor.Core.Tests.Settings;

/// <summary>The settings file's choices (#664): a word from a list in its group's object, case ignored, the default
/// when it is missing or is not one, and the old true or false for the key that was once on or off. The positions
/// choice decides every "of total" through <see cref="PositionSpeech"/>.</summary>
[Trait("Category", "Unit")]
public sealed class ChoiceSettingsTests
{
    private static readonly SettingCatalogue Catalogue = SettingCatalogue.From([], [SpokenChoices.Positions]);

    private static ModSettings Read(string? json, List<string>? log = null) =>
        ModSettings.Parse(json, Catalogue, line => log?.Add(line));

    private static PositionSpeech Speech(string? json) => new(() => Read(json));

    [Fact]
    public void WithoutAFilePositionsAreSaidOnEveryFocus()
    {
        var speech = Speech(null);

        Assert.Equal(PositionLevel.Always, speech.Level);
        Assert.True(speech.Say(firstFocus: true));
        Assert.True(speech.Say(firstFocus: false));
    }

    [Fact]
    public void FirstFocusSaysThePositionOnlyOnTheFirstItem()
    {
        var speech = Speech("""{ "speech": { "positions": "firstFocus" } }""");

        Assert.True(speech.Say(firstFocus: true));
        Assert.False(speech.Say(firstFocus: false));
    }

    [Fact]
    public void NeverSaysNoPosition()
    {
        var speech = Speech("""{ "speech": { "positions": "Never" } }""");

        Assert.False(speech.Say(firstFocus: true));
        Assert.False(speech.Say(firstFocus: false));
    }

    [Theory]
    [InlineData("true", PositionLevel.Always)]
    [InlineData("false", PositionLevel.Never)]
    public void AnOlderFilesTrueAndFalseStillMean(string value, PositionLevel level) =>
        Assert.Equal(level, Speech($$"""{ "speech": { "positions": {{value}} } }""").Level);

    [Theory]
    [InlineData("\"sometimes\"")]
    [InlineData("3")]
    public void AWordThatIsNotALevelKeepsTheDefaultAndIsLogged(string value)
    {
        List<string> log = [];

        var settings = Read($$"""{ "speech": { "positions": {{value}} } }""", log);

        Assert.Equal((int)PositionLevel.Always, SpokenChoices.Positions.From(settings));
        Assert.Contains(log, line => line.Contains("speech.positions", StringComparison.Ordinal));
    }

    [Fact]
    public void ACatalogueRefusesAChoiceThatSharesAKey() =>
        Assert.Throws<ArgumentException>(() => SettingCatalogue.From([], [SpokenChoices.Positions, SpokenChoices.Positions]));

    [Fact]
    public void TheSettingsMenuRowStepsThroughTheLevelsAndWritesTheWord()
    {
        var row = PlayerSettings.Rows(Catalogue, [], null).OfType<ChoiceSetting>().Single(row => row.Spoken == "Positions");
        var settings = Read("""{ "speech": { "positions": "always" } }""");

        Assert.Equal("always", row.Value(settings));
        Assert.Equal("\"firstFocus\"", row.Change(settings, 1)?.Json);
        Assert.Equal(["speech", "positions"], row.Change(settings, 1)?.Path);
    }
}
