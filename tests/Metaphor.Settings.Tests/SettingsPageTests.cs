using Metaphor.Core.Settings;
using Metaphor.SettingsReference;

namespace Metaphor.Settings.Tests;

/// <summary>The players' settings reference is generated from the settings in code (#784): the committed page must
/// be exactly what the generator writes, so a hand edit or a new setting without its page fails the checks.</summary>
[Trait("Category", "Unit")]
public sealed class SettingsPageTests
{
    [Fact]
    public void TheCommittedPageIsWhatTheGeneratorWrites()
    {
        var path = Path.Combine(RepositoryRoot(), SettingsPage.RelativePath);

        var committed = File.ReadAllText(path).ReplaceLineEndings("\n");

        Assert.True(
            committed == SettingsPage.Render(AllFeatures.Catalogue()),
            $"{SettingsPage.RelativePath} is stale: {SettingsPage.Regenerate}");
    }

    // ADR 0034: dev mode is a tool for us, hidden from players, and there is one build. So neither the generated page
    // nor any other players' doc names the flag or a build configuration; the dev keys say they do nothing for players.
    [Fact]
    public void ThePlayersDocsNeverNameDevModeOrABuildConfiguration()
    {
        string[] hidden = ["dev mode", "dev-mode", "debug build", "debug-only", "debug only", "release build"];
        var players = Path.Combine(RepositoryRoot(), "docs", "players");
        var pages = Directory.EnumerateFiles(players, "*.md", SearchOption.AllDirectories)
            .Select(file => (Name: Path.GetRelativePath(players, file), Text: File.ReadAllText(file)))
            .Append((Name: "the generated settings page", Text: SettingsPage.Render(AllFeatures.Catalogue())));

        var named = pages.SelectMany(page => hidden
                .Where(term => page.Text.Contains(term, StringComparison.OrdinalIgnoreCase))
                .Select(term => $"{page.Name}: {term}"))
            .ToList();

        Assert.Empty(named);
    }

    [Fact]
    public void ATestingFeatureSaysSoAndIsOffByDefault()
    {
        var key = new SettingKey("speech", "bells", "Bells", Testing: true) { Description = "Rings the bells." };

        Assert.Equal("| `bells` | Rings the bells. Still being tested. | testing, off |", SettingsPage.Row(key));
        Assert.Equal("| `bells` | Rings the bells. | `true` |", SettingsPage.Row(key with { Testing = false }));
    }

    // #835: a slider limit's row gives its range, step and default from the limit itself.
    [Fact]
    public void ASliderLimitsRowGivesItsRangeStepAndDefault()
    {
        var limit = new SliderLimit("pad", "wait", 30, 10, 90, 5) { Description = "Waits." };

        Assert.Equal("| `pad.wait` | Waits. 10 to 90, in steps of 5. | `30` |", SettingsPage.Row(limit));
    }

    // #754: the modules' sliders are the page's limits, in their order, so the settings menu and the page share them.
    [Fact]
    public void TheLimitsAreTheModulesSlidersInTheirOrder()
    {
        var page = SettingsPage.Render(AllFeatures.Catalogue());

        var down = page.IndexOf("| `field.cameraDownDegrees` |", StringComparison.Ordinal);
        var tap = page.IndexOf("| `shoulders.tapLength` |", StringComparison.Ordinal);
        var other = page.IndexOf("| `cues.otherVolume` |", StringComparison.Ordinal);
        Assert.True(down > 0 && down < tap && tap < other, page);
    }

    [Fact]
    public void FeaturesAreListedInTheirOrderUnderTheirGroup()
    {
        var page = SettingsPage.Render(SettingCatalogue.Of<Sample>());

        var speech = page.IndexOf("## Speech", StringComparison.Ordinal);
        var field = page.IndexOf("## Field", StringComparison.Ordinal);
        var first = page.IndexOf("| `first` |", StringComparison.Ordinal);
        var second = page.IndexOf("| `second` |", StringComparison.Ordinal);
        var walk = page.IndexOf("| `walk` |", StringComparison.Ordinal);
        Assert.True(speech < first && first < second && second < field && field < walk, page);
        Assert.EndsWith("where you'll press it.\n", page, StringComparison.Ordinal);
        Assert.DoesNotContain("\r", page, StringComparison.Ordinal);
    }

    [Fact]
    public void ASectionIsListedByOrderNotByKey()
    {
        var page = SettingsPage.Render(SettingCatalogue.Of<Backwards>());

        var main = page.IndexOf("| `zulu` |", StringComparison.Ordinal);
        var dependent = page.IndexOf("| `alpha` |", StringComparison.Ordinal);
        Assert.True(main > 0 && main < dependent, page);
    }

    [Fact]
    public void AFeatureInAGroupWithNoSectionIsAMistake() =>
        Assert.Throws<ArgumentException>(() => SettingsPage.Render(SettingCatalogue.Of<Lost>()));

    private static string RepositoryRoot()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "Metaphor.slnx")))
            {
                return folder.FullName;
            }
        }
        throw new DirectoryNotFoundException("no Metaphor.slnx above the test folder");
    }

    private enum Sample
    {
        [SettingKey("field", "walk", "Walk", Order = 1, Description = "Walks.")]
        Walk,

        [SettingKey("speech", "second", "Second", Order = 3, Description = "Second.")]
        Second,

        [SettingKey("speech", "first", "First", Order = 2, Description = "First.")]
        First,
    }

    private enum Backwards
    {
        [SettingKey("speech", "alpha", "Alpha", Order = 2, Description = "Depends on zulu.")]
        Alpha,

        [SettingKey("speech", "zulu", "Zulu", Order = 1, Description = "The main switch.")]
        Zulu,
    }

    private enum Lost
    {
        [SettingKey("elsewhere", "stray", "Stray", Description = "Nowhere.")]
        Stray,
    }
}
