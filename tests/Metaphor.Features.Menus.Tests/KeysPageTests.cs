using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The keys page (docs/players/reference/keys-and-speech.md, #2064) names the keyboard key and pad chord each
/// of these actions has in the code, and marks it "(testing)" only when its setting is a testing feature. The page's
/// wording is hand-written, so the test compares the names, not the sentence.</summary>
[Trait("Category", "Unit")]
public sealed class KeysPageTests
{
    private static readonly string[] Page = File.ReadAllLines(Path.Combine(
        RepositoryRoot(), "docs", "players", "reference", "keys-and-speech.md"));

    [Fact]
    public void TheMarkKeyRowNamesTheKeyAndChord() =>
        AssertRow("Note a moment for your report", MenusFeature.MarkKey, MenuKeys.MarkKey.Default,
            MenuKeys.MarkButtons.Default);

    [Fact]
    public void TheSettingsRowNamesTheKeyAndChord() =>
        AssertRow("Open or close the mod's settings", MenusFeature.SettingsMenu, MenuKeys.SettingsKey.Default,
            MenuKeys.ChordButtons.Default | MenuKeys.SettingsButton.Default);

    [Fact]
    public void TheKeyHelpRowNamesTheKeyAndChord() =>
        AssertRow("Say the mod's keys that work here", MenusFeature.KeyHelp, MenuKeys.HelpKey.Default,
            MenuKeys.ChordButtons.Default | MenuKeys.HelpButton.Default);

    [Fact]
    public void TheScreenKeysRowNamesTheKeyAndChord() =>
        AssertRow("Say the game's keys for this screen", MenusFeature.ScreenKeys, MenuKeys.ScreenKeysKey.Default,
            MenuKeys.ChordButtons.Default | MenuKeys.ScreenKeysButton.Default);

    private static void AssertRow(string start, Enum feature, int key, int buttons)
    {
        var row = Page.Single(line => line.StartsWith("| " + start, StringComparison.Ordinal));
        var cells = row.Split(" | ");
        Assert.Contains($"`{BindingNames.KeyName(key)}`", cells[1]);
        foreach (var button in BindingNames.SpokenButtons(buttons)!.Split(" and "))
        {
            Assert.Contains($"`{button}`", cells[2]);
        }
        Assert.Equal(SettingKey.Of(feature).Testing, cells[0].Contains("(testing", StringComparison.Ordinal));
    }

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
}
