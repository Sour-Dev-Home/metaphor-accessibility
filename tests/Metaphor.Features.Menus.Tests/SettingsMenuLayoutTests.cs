using Metaphor.Core.Announcements;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The settings menu over <see cref="SettingsLayout"/> (#1174): "Show advanced settings" lists the advanced
/// rows at once and keeps the focus on itself, a testing row says its value first, and a row whose parent is off says
/// what it needs.</summary>
[Trait("Category", "Unit")]
public sealed class SettingsMenuLayoutTests
{
    private const int F2 = 0x71;
    private const int F = 0x46;
    private const int Down = 0x28;
    private const int Right = 0x27;
    private const int Left = 0x25;
    private const int Shift = 0xA0;
    private const int PageDown = 0x22;

    private readonly RecordingAnnouncer said = new();
    private readonly SettingsReloader settings = new(
        new SilentAnnouncer(),
        SettingCatalogue.From(
            Enum.GetValues<MenusFeature>().Select(feature => (Enum)feature)
                .Concat(Enum.GetValues<SettingsMenuFeature>().Select(feature => (Enum)feature)),
            [SettingsMenuLevel.Advanced]),
        _ => { });
    private readonly TextStore store = new();
    private SettingsMenu? built;

    private SettingsMenu Menu => built ??= new SettingsMenu(
        // With Replay tips and Update notice (the updates project's), Help and tips has 16 rows with the advanced ones,
        // so it splits into sub-groups only then, as in the mod.
        () => [
            .. PlayerSettings.Rows(settings.Catalogue, [], feature => feature is MenusFeature.SettingsMenu),
            new ReplayTipsRow(new TipStore(() => settings.Current, (_, _) => true), new RecordingAnnouncer()),
            new ToggleSetting("Speech", "Update notice", "", ["speech", "updateNotice"], _ => true)],
        () => settings.Current, new SettingsEditor(store, settings).Set, said,
        () => SettingsMenuBindings.Default, () => MenuBindings.Default, () => true, _ => false)
    {
        Layout = rows => SettingsLayout.Arrange(rows, SettingsMenuLevel.Shown(settings.Current)),
    };

    private string Last => said.Said[^1].Text;

    private void Press(params int[] keys)
    {
        Menu.Keys(keys);
        Menu.Keys([]);
    }

    // Down from the opening row until a line starts with spoken; false when it never does.
    private bool FocusOn(string spoken)
    {
        for (var i = 0; i < 200; i++)
        {
            if (said.Said[^1].Text.Split(". ")[^1].StartsWith(spoken + ",", StringComparison.Ordinal))
            {
                return true;
            }
            Press(Down);
        }
        return false;
    }

    [Fact]
    public void TheMenuOpensOnStartAndStepsThroughTheSectionsInOrder()
    {
        Press(F2);
        List<string> heard = [Last.Split(". ")[1]];
        for (var i = 1; i < SettingsLayout.Sections.Count; i++)
        {
            Press(Shift, PageDown);
            heard.Add(Last.Split(". ")[0].Split(", ")[0]);
        }

        // The menus project's one Exploring row is the field pause's (#955).
        Assert.Equal(
            [SettingsLayout.Start, SettingsLayout.Dialogue, SettingsLayout.Menus, SettingsLayout.Battle,
                SettingsLayout.Exploring, SettingsLayout.Sounds, SettingsLayout.Controls, SettingsLayout.Help],
            heard);
    }

    [Fact]
    public void ShowAdvancedSettingsListsTheAdvancedRowsAndKeepsTheFocus()
    {
        Press(F2);
        Assert.False(FocusOn("Tutorial list"));
        // Its second row, in Help and tips, after every section whose advanced rows it shows.
        Assert.True(FocusOn("Show advanced settings"));
        Press(Down);
        Assert.True(FocusOn("Show advanced settings"));

        Press(Right);
        Assert.Equal("on, saved.", Last);
        Press(F);

        Assert.StartsWith("Whether the settings menu lists its advanced rows", Last, StringComparison.Ordinal);
        Assert.True(FocusOn("Tutorial list"));
    }

    // Last in Controls, after the passed rows, and "testing" after its value (#1174).
    [Fact]
    public void ATestingRowIsLastInItsGroupAndSaysItsValueFirst()
    {
        Press(F2);

        Assert.True(FocusOn("Name entry A as Enter"));
        Assert.EndsWith("Name entry A as Enter, off, testing", Last, StringComparison.Ordinal);
        // The on-screen keyboard's (#870), the Keys sub-group's own setting (#1166) next, then Help.
        Press(Down);
        Assert.EndsWith("Name entry on-screen keyboard, off, testing", Last, StringComparison.Ordinal);
        Press(Down);
        Assert.Contains("Change keys in F2, off, testing", Last, StringComparison.Ordinal);
        Press(Down);
        Assert.StartsWith(SettingsLayout.Help, Last, StringComparison.Ordinal);
    }

    [Fact]
    public void ADependentOfAnOffParentSaysWhatItNeeds()
    {
        settings.Load("""{ "speech": { "menus": false } }""");
        Press(F2);

        Assert.True(FocusOn("Quest list"));
        Assert.EndsWith("Quest list, on, needs Menus", Last, StringComparison.Ordinal);
    }

    private sealed class TextStore : ISettingsStore
    {
        private string? text;

        public string? Read() => text;

        public void Write(string text) => this.text = text;
    }
}
