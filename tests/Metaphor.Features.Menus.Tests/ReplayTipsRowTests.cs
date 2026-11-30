using Metaphor.Core.Announcements;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The "Replay tips" row sits in Start and in Help and tips, not in Setup (#1109, #1174).</summary>
[Trait("Category", "Unit")]
public sealed class ReplayTipsRowTests
{
    private static ReplayTipsRow Row() =>
        new(new TipStore(() => ModSettings.Parse("{}", SettingCatalogue.Empty, _ => { }), (_, _) => true), new RecordingAnnouncer());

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
    public void ItIsInStartAndInHelpAndTips()
    {
        var placed = SettingsLayout.Arrange([Row()], advanced: false);

        Assert.Equal(
            [(SettingsLayout.Start, (string?)null), (SettingsLayout.Help, null)],
            placed.Select(row => (row.Section, row.SubGroup)));
    }
}
