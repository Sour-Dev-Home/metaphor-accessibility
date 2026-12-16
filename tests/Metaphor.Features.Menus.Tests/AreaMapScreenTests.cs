using System.Text;
using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The area map opened from the field (#2025): "Map", its area and the bound button that closes it, once per
/// opening, and nothing for any other screen. Made-up place names; the serials are the game's.</summary>
[Trait("Category", "Unit")]
public sealed class AreaMapScreenTests
{
    private const int Street = 545;
    private const int RowFlags = 14;

    private readonly RecordingAnnouncer announcer = new();
    private readonly FakeMap map = new();
    private readonly LastInputDevice device = new();
    private readonly AreaMapScreen screen;
    private IReadOnlyDictionary<int, ActionBinding>? bindings =
        new Dictionary<int, ActionBinding> { [5] = new(0x2000, 0, 0x43) };
    private long now = 1000;
    private bool on = true;

    public AreaMapScreenTests()
    {
        var keys = new BoundKeys(() => bindings, _ => null);
        screen = new AreaMapScreen(
            map, announcer, new TextCleaner(TextCleanerRules.None),
            () => keys.LiveName(GameActions.Cancel, device.Known), () => now, () => on);
        screen.Observe(PlaceNames(AreaMapScreen.MapNames.Count));
        device.Pad(0x0800);
    }

    private IEnumerable<string> Said() => announcer.Said.Select(line => line.Text);

    [Fact]
    public void OpeningTheMapSaysItsAreaAndTheButtonThatClosesIt()
    {
        Open();

        var line = Assert.Single(announcer.Said);
        Assert.Equal("Map. Place 2. Press B to close.", line.Text);
        Assert.True(line.Interrupt);
    }

    [Fact]
    public void SwappedPadButtonsSayTheButtonCancelIsOnNow()
    {
        bindings = new Dictionary<int, ActionBinding> { [4] = new(0x2000, 0, 0x20), [5] = new(0x1000, 0, 0x43) };
        Open();

        Assert.Equal(["Map. Place 2. Press Y to close."], Said());
    }

    [Fact]
    public void OnTheKeyboardTheKeyCancelIsOnNowIsSaid()
    {
        bindings = new Dictionary<int, ActionBinding> { [5] = new(0x2000, 0, 0x51) };
        device.Keys([0x4D]);
        Open();

        Assert.Equal(["Map. Place 2. Press Q to close."], Said());
    }

    [Fact]
    public void AnUnreadOrClearedBindingLeavesTheButtonOut()
    {
        bindings = null;
        Open();
        Close();
        bindings = new Dictionary<int, ActionBinding> { [4] = new(0x1000, 0, 0x20) };
        Open();
        Close();
        bindings = new Dictionary<int, ActionBinding> { [5] = new(0, 0, ActionBindings.Unbound) };
        Open();

        Assert.Equal(Enumerable.Repeat("Map. Place 2.", 3), Said());
    }

    // The evidence of its own: without the map's scene, neither the same fetch nor the wait says anything, so another
    // unnamed screen with one row isn't taken for it.
    [Fact]
    public void AnotherScreenFetchingAPlaceNameIsNotTheMap()
    {
        screen.Observe(new SerialResolved(Street, AreaMapScreen.HeadingFlags));
        screen.Pad(0, 0, made: true);
        now += 10 * AreaMapScreen.NameWaitMilliseconds;
        screen.Keys([]);

        Assert.Empty(announcer.Said);
    }

    [Fact]
    public void ARowsFetchAndAnotherFilesAreNotTheHeading()
    {
        map.IsOpen = true;
        screen.Pad(0, 0, made: true);
        screen.Observe(new SerialResolved(Street + 1, RowFlags));
        screen.Observe(new SerialResolved(1154, AreaMapScreen.HeadingFlags));
        Assert.Empty(announcer.Said);
        screen.Observe(new SerialResolved(Street, AreaMapScreen.HeadingFlags));

        Assert.Equal(["Map. Place 2. Press B to close."], Said());
    }

    [Fact]
    public void ItIsSaidOncePerOpeningAndClosingSaysNothing()
    {
        Open();
        screen.Observe(new SerialResolved(Street + 1, AreaMapScreen.HeadingFlags));
        now += 10 * AreaMapScreen.NameWaitMilliseconds;
        screen.Pad(0, 0, made: true);
        Close();
        Assert.Single(announcer.Said);
        Open();

        Assert.Equal(2, announcer.Said.Count);
    }

    [Fact]
    public void WithNoHeadingFetchedTheMapIsSaidWithoutAName()
    {
        map.IsOpen = true;
        screen.Pad(0, 0, made: true);
        now += AreaMapScreen.NameWaitMilliseconds - 1;
        screen.Pad(0, 0, made: true);
        Assert.Empty(announcer.Said);
        now++;
        screen.Pad(0, 0, made: true);

        Assert.Equal(["Map. Press B to close."], Said());
    }

    // Another count of names is another build's file: its positions can't be trusted.
    [Fact]
    public void ANameFileOfAnotherSizeGivesNoName()
    {
        screen.Observe(PlaceNames(AreaMapScreen.MapNames.Count - 1));
        Open();

        Assert.Equal(["Map. Press B to close."], Said());
    }

    [Fact]
    public void OffItSaysNothingAndWantsNoFetches()
    {
        on = false;
        map.IsOpen = true;
        screen.Observe(new SerialResolved(Street, AreaMapScreen.HeadingFlags));

        Assert.False(screen.Listening);
        Assert.Empty(announcer.Said);
    }

    private void Open()
    {
        map.IsOpen = true;
        screen.Pad(0, 0, made: true);
        now += 60;
        screen.Observe(new SerialResolved(Street, RowFlags));
        screen.Observe(new SerialResolved(Street, AreaMapScreen.HeadingFlags));
    }

    private void Close()
    {
        map.IsOpen = false;
        screen.Pad(0, 0, made: true);
    }

    private static MessageFileCompiled PlaceNames(int count)
    {
        var source = new StringBuilder();
        for (var n = 0; n < count; n++)
        {
            source.Append("//--------\n@MapName_").Append(n).Append("\n{\nPlace ").Append(n).Append("\n<WAIT>\n}\n\n");
        }
        return new MessageFileCompiled("EN/message/MapName.msg", 4, source.ToString());
    }

    private sealed class FakeMap : IAreaMap
    {
        public bool IsOpen { get; set; }

        public bool Open() => IsOpen;
    }
}
