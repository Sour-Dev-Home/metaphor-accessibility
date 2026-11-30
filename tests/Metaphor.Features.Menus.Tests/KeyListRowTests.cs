using Metaphor.Core.Announcements;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The "Hear the key list" row (#1174): the key rows are hidden from F2, so this row says them as one list.</summary>
[Trait("Category", "Unit")]
public sealed class KeyListRowTests
{
    private static readonly ModSettings Now = ModSettings.Parse("{}", SettingCatalogue.Empty, _ => { });

    private static PlayerSetting[] Keys() =>
    [
        new KeySetting(PlayerSettings.Keys, "Repeat the last line", _ => "R"),
        new KeySetting(PlayerSettings.Keys, "Mark", _ => "none"),
    ];

    [Fact]
    public void ItSaysEveryKeyRowAsTheRowWouldSayItInTheSameOrderAsOneListQueuedAfterTheClose()
    {
        var announcer = new RecordingAnnouncer();
        var row = new KeyListRow(Keys(), () => Now, announcer);

        row.Run();

        var said = Assert.Single(announcer.Said);
        Assert.Equal("Repeat the last line, R. Mark, none.", said.Text);
        Assert.False(said.Interrupt);
    }

    [Fact]
    public void ItIsInControlsAndKeysBeforeTheKeyRows()
    {
        var placed = SettingsLayout.Arrange([.. Keys(), new KeyListRow(Keys(), () => Now, new RecordingAnnouncer())], advanced: false);

        Assert.Equal("Hear the key list", placed[0].Spoken);
        Assert.All(placed, row => Assert.Equal(SettingsLayout.Controls, row.Section));
    }

    [Fact]
    public void ItsKeyIsPlacedByTheTree()
    {
        Assert.Equal(SettingsLayout.Controls, SettingsLayout.PlaceOf(SettingsLayout.KeyListKey)?.Section);
    }
}
