using Metaphor.Core.Settings;
using Metaphor.Features.Menus;

namespace Metaphor.Settings.Tests;

/// <summary>No row F2 can show says a file name or developer wording in its details key (#2068): the rows are the
/// menu's own, as the hook layer wires them with the testing features on, so a new row is covered with no edit here.
/// </summary>
[Trait("Category", "Unit")]
public sealed class EveryRowSpokenDescriptionTests
{
    private static readonly IReadOnlyList<PlayerSetting> Rows = Menu().AllRows();

    private static SettingsMenu Menu() =>
        FeatureModulesTests.Registered(withReport: false, testingOn: true).Context.Find<SettingsMenu>()!;

    [Fact]
    public void TheListHoldsTheExtraRowsToo()
    {
        Assert.Contains(Rows, row => row is ReplayTipsRow);
        Assert.Contains(Rows, row => row is WhatsNewRow);
        Assert.Contains(Rows, row => row is KeyListRow);
        Assert.Contains(Rows, row => row is PresetRow);
        Assert.Contains(Rows, row => row is KeyBindingRow);
        Assert.Contains(Rows, row => row.GetType().Name.Contains("RunAgain", StringComparison.Ordinal));
    }

    [Fact]
    public void NoRowSaysAFileNameOrDeveloperWording()
    {
        var offending = Rows.Select(row => (row.Key, Text: SpokenDescription.Of(row, Rows)))
            .Where(pair => pair.Text.Contains('`', StringComparison.Ordinal)
                || pair.Text.Contains(".json", StringComparison.OrdinalIgnoreCase)
                || pair.Text.Contains(".txt", StringComparison.OrdinalIgnoreCase)
                || pair.Text.Contains("settings file", StringComparison.OrdinalIgnoreCase)
                || pair.Text.Contains("dev-mode", StringComparison.OrdinalIgnoreCase)
                || pair.Text.Split(' ', ',', '.', ';', '(', ')', '"').Any(SpokenDescription.IsFileName))
            .Select(pair => $"{pair.Key}: {pair.Text}").ToList();

        Assert.True(offending.Count == 0, string.Join(" || ", offending));
    }
}
