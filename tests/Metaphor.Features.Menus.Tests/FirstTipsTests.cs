using Metaphor.Core.Announcements;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The world map's and the settings menu's first-time tips (#1099): each said once, queued, and only on its
/// trigger: the first destination the travel map reads, the first opening of the settings menu.</summary>
[Trait("Category", "Unit")]
public sealed class FirstTipsTests
{
    private const int F2 = 0x71;

    private readonly RecordingAnnouncer said = new();
    private readonly FakeSettingsFile file = new();
    private long now;

    [Fact]
    public void TheWorldMapTipNamesTheRecentreButtonAndIsSaidOnceAfterTheFirstDestination()
    {
        var tips = file.Tips();
        var files = new MessageFilesById();
        files.Observe(new MessageFileCompiled("EN/message/Test_Places.msg", 4, "@Test_Place_000\n{\nHarbour\n}"));
        var destination = new TravelMapDestination(files, said, new TextCleaner(TextCleanerRules.None), () => now)
        {
            FirstRead = () => tips.Say(WorldMapTip.Id, WorldMapTip.Text, said),
        };
        Assert.Empty(said.Said);

        destination.Shown(new(4, 0), null);
        now += TravelMapDestination.RepeatMilliseconds + 1;
        destination.Shown(new(4, 0), null);

        Assert.Equal(3, said.Said.Count);
        Assert.Equal("Harbour", said.Said[0].Text);
        Assert.Equal(
            "World map: move the cursor to hear each destination, and press L3 to re-centre it.", said.Said[1].Text);
        Assert.False(said.Said[1].Interrupt);
        Assert.Equal("Harbour", said.Said[2].Text);
    }

    [Fact]
    public void TheSettingsTipIsSaidAfterTheFirstOpeningOnly()
    {
        var tips = file.Tips();
        var settings = new SettingsReloader(new SilentAnnouncer(), SettingCatalogue.Of<MenusFeature>(), _ => { });
        var menu = new SettingsMenu(
            () => [.. PlayerSettings.GeneralSettings],
            () => settings.Current, (_, _) => true, said,
            () => SettingsMenuBindings.Default, () => MenuBindings.Default, () => true, _ => true)
        {
            MillisecondsNow = () => Environment.TickCount64,
            Opened = () => tips.Say(SettingsMenu.TipId, SettingsMenu.TipText, said),
        };

        menu.Keys([F2]);
        menu.Keys([]);
        menu.Keys([F2]);
        menu.Keys([]);
        menu.Keys([F2]);
        menu.Keys([]);

        var tip = Assert.Single(said.Said, line => line.Text.StartsWith("In settings,", StringComparison.Ordinal));
        Assert.False(tip.Interrupt);
        Assert.Equal(
            "In settings, Page Down and Page Up, or RT and LT, move between groups, and Shift with them, or RB and LB, " +
            "move between sections.", tip.Text);
        Assert.StartsWith("Mod settings.", said.Said[0].Text, StringComparison.Ordinal);
    }
}
