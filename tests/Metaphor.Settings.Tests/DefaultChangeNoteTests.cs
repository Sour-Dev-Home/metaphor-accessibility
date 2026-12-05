using Metaphor.Core.Settings;

namespace Metaphor.Settings.Tests;

/// <summary>A saved choice that differs from a recommended new default is told once and never changed (#1662).</summary>
[Trait("Category", "Unit")]
public sealed class DefaultChangeNoteTests
{
    private static readonly SettingChoice Choice = new("field", "tone", ["a", "b", "c"], ["a", "b", "c"], 1)
    {
        DefaultChangedNote = "The recommended tone is now {default}. Yours stays {saved}.",
    };

    private static readonly SettingCatalogue Catalogue = SettingCatalogue.From([], [Choice]);

    private static ModSettings Parse(string json) => ModSettings.Parse(json, Catalogue, _ => { });

    [Fact]
    public void ASavedLevelOtherThanTheDefaultGetsTheNoteNamingIt()
    {
        var settings = Parse("""{ "field": { "tone": "c" } }""");

        Assert.Equal(("default-changed-field.tone", "The recommended tone is now b. Yours stays c."),
            settings.DefaultChange(Choice));
        Assert.Equal(2, settings.Choice(Choice));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{ "field": { "tone": "b" } }""")]
    public void NoSavedLevelOrTheDefaultGetsNone(string file) => Assert.Null(Parse(file).DefaultChange(Choice));

    [Fact]
    public void ANoteHeardOnceIsNotSaidAgain() =>
        Assert.Null(Parse("""{ "field": { "tone": "c" }, "tipsHeard": ["default-changed-field.tone"] }""")
            .DefaultChange(Choice));

    [Fact]
    public void AChoiceWithoutANoteGetsNone()
    {
        var plain = Choice with { DefaultChangedNote = null };

        Assert.Null(Parse("""{ "field": { "tone": "c" } }""").DefaultChange(plain));
    }
}
