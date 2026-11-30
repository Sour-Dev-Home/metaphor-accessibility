using Metaphor.Core.Announcements;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The "Replay tips" row sits in Speech's "Mod settings and keys" sub-group, not in Setup (#1109, #1123).
/// </summary>
[Trait("Category", "Unit")]
public sealed class ReplayTipsRowTests
{
    private static ReplayTipsRow Row() =>
        new(new TipStore(() => ModSettings.Parse("{}", SettingCatalogue.Empty, _ => { }), (_, _) => true), new RecordingAnnouncer())
        {
            SubGroup = ReplayTipsRow.Group,
        };

    private static ToggleSetting Speech(string spoken, string group) =>
        new("Speech", spoken, "", ["speech", spoken], _ => true) { SubGroup = group };

    [Fact]
    public void ItsConfirmationIsQueuedAfterTheMenusCloseLineNotInterruptingIt()
    {
        var announcer = new RecordingAnnouncer();
        var row = new ReplayTipsRow(
            new TipStore(() => ModSettings.Parse("{}", SettingCatalogue.Empty, _ => { }), (_, _) => true), announcer);

        row.Run();

        var said = Assert.Single(announcer.Said);
        Assert.Equal("Tips will be said again.", said.Text);
        Assert.False(said.Interrupt);
    }

    [Fact]
    public void ItIsInTheSpeechSectionAndTheModSettingsAndKeysSubGroup()
    {
        var row = Row();

        Assert.Equal("Speech", row.Section);
        Assert.Equal("Mod settings and keys", row.SubGroup);
    }

    [Fact]
    public void ItGoesAfterTheLastRowOfItsSubGroup()
    {
        PlayerSetting[] rows =
        [
            Speech("Battle hits", "Battle"), Speech("Settings menu", ReplayTipsRow.Group),
            Speech("Sound library", ReplayTipsRow.Group), Speech("Menus", "Menus"),
        ];
        var row = Row();

        var placed = ReplayTipsRow.Into(rows, row);

        Assert.Equal(["Battle hits", "Settings menu", "Sound library", "Replay tips", "Menus"],
            placed.Select(each => each.Spoken));
    }
}
