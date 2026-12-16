using Metaphor.Core.Settings;

namespace Metaphor.Settings.Tests;

/// <summary>The details key says no settings-file name (#2068): each is the spoken label of the row it names.</summary>
[Trait("Category", "Unit")]
public sealed class SpokenDescriptionTests
{
    private static readonly SettingCatalogue Catalogue = SettingCatalogue.From(SettingsReference.AllFeatures.Modules());

    private static readonly IReadOnlyList<PlayerSetting> Rows = PlayerSettings.Rows(Catalogue, []);

    [Fact]
    public void NoDescriptionSaysAFileName()
    {
        var offending = Rows.Select(row => (row.Key, Text: SpokenDescription.Of(row, Rows)))
            .Where(pair => pair.Text.Contains('`', StringComparison.Ordinal)
                || pair.Text.Split(' ', ',', '.', ';', '(', ')').Any(SpokenDescription.IsFileName))
            .Select(pair => $"{pair.Key}: {pair.Text}").ToList();

        Assert.True(offending.Count == 0, string.Join(" || ", offending));
    }

    [Fact]
    public void ANamedSettingIsSaidByItsRowsLabel()
    {
        var row = new ToggleSetting("Menus", "Test", "Needs `settingsMenu`, or `battleHits` first.", ["menus", "test"], _ => true);

        var said = SpokenDescription.Of(row, Rows);

        Assert.DoesNotContain("settingsMenu", said, StringComparison.Ordinal);
        Assert.DoesNotContain("battleHits", said, StringComparison.Ordinal);
        Assert.Contains(Rows.First(each => each.Key.EndsWith(".battleHits", StringComparison.Ordinal)).Spoken, said, StringComparison.Ordinal);
    }

    [Fact]
    public void AKeyNameKeepsOnlyItsBackticks() =>
        Assert.Equal("Press K or R3.", SpokenDescription.Of(
            new ToggleSetting("Menus", "Test", "Press `K` or `R3`.", ["menus", "test"], _ => true), Rows));

    [Fact]
    public void ANameNoRowHasIsReadAsWords() =>
        Assert.Equal("Waits the hold time.", SpokenDescription.Of(
            new ToggleSetting("Menus", "Test", "Waits the `sharedKeys.holdTime`.", ["menus", "test"], _ => true), []));
}
