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
    private const int RowFlags = AreaMapScreen.RowFlags;

    private readonly RecordingAnnouncer announcer = new();
    private readonly FakeMap map = new();
    private readonly LastInputDevice device = new();
    private readonly AreaMapScreen screen;
    private IReadOnlyDictionary<int, ActionBinding>? bindings =
        new Dictionary<int, ActionBinding> { [5] = new(0x2000, 0, 0x43) };
    private long now = 1000;
    private bool on = true;
    private Func<bool, bool> positions = _ => true;

    public AreaMapScreenTests()
    {
        var keys = new BoundKeys(() => bindings, _ => null);
        screen = new AreaMapScreen(
            map, announcer, new TextCleaner(TextCleanerRules.None),
            () => keys.LiveName(GameActions.Cancel, device.Known), () => now, () => on)
        {
            SayPositions = opening => positions(opening),
        };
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

    // As on 2026-12-30: six rows, five on view, opened on the second.
    [Fact]
    public void EachRowIsSaidWithItsPlaceAsTheCursorMoves()
    {
        Open();
        Fetch(546, 547, 1058, 1079);
        Settle(top: 1, row: 0);
        Settle(top: 1, row: 0);
        Settle(top: 4, row: 0);
        Fetch(1043);
        Settle(top: 4, row: 1);
        Settle(top: 0, row: 0);

        Assert.Equal(["Map. Place 2. Press B to close.", "Place 3, 2 of 6", "Place 536, 5 of 6", "Place 500, 6 of 6",
            "Place 2, 1 of 6"], Said());
        Assert.Equal([true, false, true, true, true], announcer.Said.Select(line => line.Interrupt));
    }

    // As on 2026-12-06: opened at the end of a longer list, with one more name fetched than is on view, then up: some
    // moves fetch names already held besides the new row's.
    [Fact]
    public void ALongListOpenedAtItsEndNamesTheRowsAboveAsTheyCome()
    {
        map.IsOpen = true;
        Fetch(1057, 1058, 1079, 1043, 1078, 547);
        Settle(top: 3, row: 10, count: 15);
        Settle(top: 0, row: 10, count: 15);
        Fetch(1054, 1057, 1058);
        Settle(top: 0, row: 9, count: 15);
        Fetch(547);
        Settle(top: 0, row: 8, count: 15);

        Assert.Equal(["Map. Press B to close.", "Place 500, 14 of 15", "Place 514, 11 of 15", "Place 511, 10 of 15",
            "Place 4, 9 of 15"], Said());
    }

    [Fact]
    public void ThePlaceFollowsThePositionsSetting()
    {
        positions = opening => opening;
        Open();
        Fetch(546, 547, 1058, 1079);
        Settle(top: 1, row: 0);
        Settle(top: 2, row: 0);

        Assert.Equal(["Place 3, 2 of 6", "Place 4"], Said().Skip(1));
    }

    // Another screen's names, fetched before the map is up, are no rows.
    [Fact]
    public void NamesFetchedBeforeTheMapIsUpAreNotItsRows()
    {
        Fetch(1057, 1058);
        Open();
        Fetch(546, 547, 1058, 1079);
        Settle(top: 1, row: 0);

        Assert.Equal("Place 3, 2 of 6", announcer.Said[^1].Text);
    }

    [Fact]
    public void AnotherCursorOverTheMapIsNotItsRows()
    {
        Open();
        Fetch(546, 547, 1058, 1079);
        Settle(top: 1, row: 0);
        screen.Observe(Cursor(0, 0, 2) with { Manager = 0x2000 });
        Settle(top: 1, row: 0);

        Assert.Equal(["Place 3, 2 of 6"], Said().Skip(1));
    }

    [Fact]
    public void ARowWithNoKnownNameSaysItsPlaceAlone()
    {
        Open();
        Fetch(546);
        Settle(top: 1, row: 0);

        Assert.Equal("2 of 6", announcer.Said[^1].Text);
    }

    [Fact]
    public void ClosingForgetsTheRowsAndAnotherScreensCursorSaysNothing()
    {
        Open();
        Fetch(546, 547, 1058, 1079);
        Settle(top: 1, row: 0);
        Close();
        var before = announcer.Said.Count;
        Settle(top: 2, row: 0);
        map.IsOpen = true;
        screen.Observe(Cursor(2, 0, 6) with { ScreenClass = "Other@ui@app" });
        screen.Observe(Cursor(2, 0, 6) with { ClassRva = 1 });
        screen.Observe(Cursor(2, 0, 6) with { Command = 0x14 });
        on = false;
        Settle(top: 2, row: 0);
        Assert.Equal(before, announcer.Said.Count);
        on = true;
        Settle(top: 2, row: 0);

        Assert.Equal(["Map. Press B to close.", "3 of 6"], Said().Skip(before));
    }

    private void Fetch(params int[] serials)
    {
        foreach (var serial in serials)
        {
            screen.Observe(new SerialResolved(serial, RowFlags));
        }
    }

    private void Settle(int top, int row, int count = 6) => screen.Observe(Cursor(top, row, count));

    private static CursorInput Cursor(int top, int row, int count) =>
        new(0x1000, SkillGetScreens.SharedCursorClass, 1, 1, top, row, 0x46, Count: count, Mode: 0);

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
