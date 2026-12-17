using Metaphor.Composition;
using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Features.Menus;

namespace Metaphor.Settings.Tests;

/// <summary>The repeat binding on the screens that speak through their own output (#1761), composed as the mod composes
/// them: the focused row said again, nothing once the screen closes, and nothing on a screen where X is the game's own
/// button (docs/findings/guide-set-by-screen-class-static.md). The game gets the press either way.</summary>
[Trait("Category", "Unit")]
public sealed class RepeatMoreScreensWiringTests
{
    private const int X = 0x8000;
    private const string AllOn =
        "\"repeatRow\": true, \"repeatMoreScreens\": true, \"itemMenu\": true, \"equipmentMenu\": true, " +
        "\"partyMenu\": true, \"statusPage\": true, \"calendar\": true, \"saveSlots\": true, \"shopMenu\": true, " +
        "\"shopValues\": true, \"shopAppraisal\": true, \"shopEquipPick\": true, \"travelMap\": true, " +
        "\"travelMapList\": true";

    private readonly RecordingAnnouncer announcer = new();

    // The tips are heard already: saying one writes the settings file, which these tests have none of.
    private (ComposedMod Composed, InputFrame Frame) Compose(string speech)
    {
        var tips = string.Join(", ", new[] { "menu-keys", TravelMapList.TipId, WorldMapTip.Id }.Select(id => $"\"{id}\""));
        var composed = ModCompositionTests.Compose(
            announcer, settingsFile: "{ \"tipsHeard\": [" + tips + "], \"speech\": { " + speech + " } }");
        composed.Screens.MenusRead(open: true);
        return (composed, new InputFrame(new Game(), composed.Screens, [.. composed.Context.Controls], null, null, null));
    }

    private static void Row(ComposedMod composed, string screenClass, int index, int count = 4, long manager = 0xa0) =>
        composed.Cursors.Handled(new CursorInput(manager, ClassRva: 0x100, 0x1, Result: 1, Top: index, Row: 0, Flags: 0x46,
            screenClass, Count: count));

    // Presses X, which the game must get, and returns what was said for it.
    private string[] SaidForX(InputFrame frame)
    {
        var before = announcer.Said.Count;
        Assert.Equal(X, frame.Pad(0, X, made: true).Buttons);
        frame.Pad(0, 0, made: true);
        return [.. announcer.Said.Skip(before).Select(line => line.Text)];
    }

    [Theory]
    [InlineData("ItemMenuChoice@ope@ui@app")]
    [InlineData("ItemCharaSelChoice@ope@ui@app")]
    [InlineData("EquipMenuItemList@ope@ui@app")]
    [InlineData("EquipSwapCharaSelChoice@ope@ui@app")]
    [InlineData("TacticalChangeChoice@ope@ui@app")]
    [InlineData("CalendarChoice@ope@ui@app")]
    [InlineData("ItemShopMenuChoice@ope@ui@app")]
    [InlineData("ItemShopChoice@ope@ui@app")]
    [InlineData("ItemShopConfirmChoice@ope@ui@app")]
    [InlineData("ItemShopAppraisalChoice@ope@ui@app")]
    [InlineData("ShopCharaSelChoice@ope@ui@app")]
    public void XSaysTheRowAgainAndNothingOnceTheMenuCloses(string screenClass)
    {
        var (composed, frame) = Compose(AllOn);
        Row(composed, screenClass, 1);
        var row = announcer.Said[^1].Text;

        Assert.Equal([row], SaidForX(frame));

        composed.Screens.MenusRead(open: false);
        Assert.Empty(SaidForX(frame));
    }

    [Theory]
    [InlineData(1634, 17)]
    [InlineData(1299, 16)]
    public void XSaysTheSaveAndLoadSlotAgainAndNothingOnceTheListCloses(int prompt, int count)
    {
        var (composed, frame) = Compose(AllOn);
        composed.Events.Resolved(new SerialResolved(prompt, 7));
        composed.Cursors.Handled(new CursorInput(0xa0, ClassRva: 0x22045e8, 0x1, Result: 1, Top: 2, Row: 0, Flags: 0x46,
            ScreenClass: null, Count: count));
        var row = announcer.Said[^1].Text;
        Assert.StartsWith("Slot", row, StringComparison.Ordinal);

        Assert.Equal([row], SaidForX(frame));

        composed.Screens.MenusRead(open: false);
        Assert.Empty(SaidForX(frame));
    }

    [Fact]
    public void XSaysTheShopsQuantityAgainAndTheListsRowOnceTheBoxCloses()
    {
        var (composed, frame) = Compose(AllOn);
        Row(composed, ShopRows.ScreenClass, 2);
        composed.Cursors.Handled(new CursorInput(0xb0, ClassRva: 0x100, 0x1, Result: 1, Top: 0, Row: 0, Flags: 0x46,
            ShopRows.QuantityClass, Count: 0, Quantity: new ShopQuantity(1, 120)));
        var opened = announcer.Said[^1].Text;

        Assert.Equal([opened], SaidForX(frame));

        composed.Context.Find<IShopQuantityObserver>()!.Stepped(2, 120);
        var stepped = announcer.Said[^1].Text;
        Assert.NotEqual(opened, stepped);
        Assert.Equal([stepped], SaidForX(frame));

        Row(composed, ShopRows.ScreenClass, 3);
        Assert.Equal([announcer.Said[^1].Text], SaidForX(frame));
        Assert.NotEqual(stepped, announcer.Said[^1].Text);
    }

    [Theory]
    [InlineData("StatusCharaSelChoice@ope@ui@app")]
    [InlineData("StatusMenuChoice@ope@ui@app")]
    [InlineData("EquipCharaSelChoice@ope@ui@app")]
    [InlineData("EquipPartsChoice@ope@ui@app")]
    public void WhereXIsTheGamesItGetsThePressAndNothingIsSaid(string screenClass)
    {
        var (composed, frame) = Compose(AllOn);
        Row(composed, "TacticalChangeChoice@ope@ui@app", 1);
        Row(composed, screenClass, 1, manager: 0xb0);

        Assert.Empty(SaidForX(frame));

        Row(composed, "TacticalChangeChoice@ope@ui@app", 2);
        Assert.Equal([announcer.Said[^1].Text], SaidForX(frame));
    }

    [Fact]
    public void OnASellListXIsTheGamesSelectAndOnABuyListTheRepeats()
    {
        var (composed, frame) = Compose(AllOn);
        Row(composed, CursorScreens.ShopMenuClass, 1);
        Row(composed, ShopRows.ScreenClass, 0, manager: 0xb0);
        Assert.Empty(SaidForX(frame));

        Row(composed, CursorScreens.ShopMenuClass, 0);
        Row(composed, ShopRows.ScreenClass, 0, manager: 0xc0);
        Assert.Equal([announcer.Said[^1].Text], SaidForX(frame));
    }

    [Fact]
    public void OverTheTravelMapXSaysItsDestinationNotTheMenuBehindItAndNothingOnceItCloses()
    {
        var (composed, frame) = Compose(AllOn);
        composed.Events.Compiled(new MessageFileCompiled("EN/message/Made_Places.msg", 4,
            "@Made_Place_000\n{\nHarbour\n}\n\n@Made_Place_001\n{\nA quiet port\n}"));
        Row(composed, "RootMenuChoice@ope@ui@app", 1);
        Thread.Sleep((int)CursorEvents.QuietMilliseconds + 100);
        var map = new MapView { Pin = (0, 0) };
        var list = composed.Context.Find<TravelMapList>()!;
        var destination = composed.Context.Find<TravelMapDestination>()!;
        list.Frame(map);
        var said = destination.Shown(new MessageReference(4, 0), new MessageReference(4, 1));
        Assert.Equal("Harbour. A quiet port", said);

        list.Frame(map);
        Assert.Equal(["Harbour. A quiet port"], SaidForX(frame));

        map.Pin = null;
        list.Frame(map);
        Assert.Empty(SaidForX(frame));

        map.Pin = (0, 0);
        list.Frame(map);
        composed.Screens.MenusRead(open: false);
        Thread.Sleep((int)CursorEvents.QuietMilliseconds + 100);
        Assert.Empty(SaidForX(frame));
    }

    [Theory]
    [InlineData("ItemMenuChoice@ope@ui@app")]
    [InlineData("CalendarChoice@ope@ui@app")]
    public void WithItsSettingOffTheseScreensAreNotRepeated(string screenClass)
    {
        var (composed, frame) = Compose(AllOn.Replace(
            "\"repeatMoreScreens\": true", "\"repeatMoreScreens\": false", StringComparison.Ordinal));
        Row(composed, screenClass, 1);

        Assert.Empty(SaidForX(frame));
    }

    [Fact]
    public void WithItsSettingOffPartysPositionIsStillRepeatedAsBefore()
    {
        var (composed, frame) = Compose("\"repeatRow\": true, \"partyMenu\": false");
        Row(composed, "StatusCharaSelChoice@ope@ui@app", 1);

        Assert.Equal(["2 of 4"], SaidForX(frame));
    }

    [Fact]
    public void AScreenWhoseOwnSettingIsOffIsNotRepeated()
    {
        var (composed, frame) = Compose(AllOn.Replace("\"calendar\": true", "\"calendar\": false", StringComparison.Ordinal));
        Row(composed, "CalendarChoice@ope@ui@app", 1);

        Assert.Empty(SaidForX(frame));
    }

    // The Status page opened with no Party list before it: no cursor tells it, and X there opens Royal Virtues.
    [Fact]
    public void OnAStatusPageOpenedDirectlyTheRowBehindItIsNotRepeated()
    {
        const int FirstStat = 1484; // System_General_05, System_Message.msg's message 342.
        var (composed, frame) = Compose(AllOn + ", \"statusPageDirect\": true");
        composed.Events.Compiled(new MessageFileCompiled("EN/message/system/System_Message.msg", 1, Made(790, i =>
            i is >= 342 and <= 346 ? $"System_General_{i - 337:00}" : $"Made_System_{i}")));
        composed.Events.Compiled(new MessageFileCompiled("EN/message/CharaName.msg", 2, Made(122, i => $"Made_Name_{i}")));
        Row(composed, "RootMenuChoice@ope@ui@app", 1);
        for (var serial = FirstStat; serial < FirstStat + 5; serial++)
        {
            composed.Events.Resolved(new SerialResolved(serial, StatusPage.StatNameFlags));
        }
        composed.Events.Resolved(new SerialResolved(1, 9));
        Assert.StartsWith("Status, ", announcer.Said[^1].Text, StringComparison.Ordinal);

        Assert.Empty(SaidForX(frame));
    }

    private static string Made(int count, Func<int, string> label) =>
        string.Join("\n\n", Enumerable.Range(0, count).Select(i => $"//--------\n@{label(i)}\n{{\nMade {i}\n}}"));

    private sealed class MapView : ITravelMapView
    {
        public (int Kind, int Id)? Pin { get; set; }

        public bool TakesInput => true;

        public string InputNote => "";

        public IReadOnlyList<TravelMapPlace> Places(int kind) => [];

        public void Jump(TravelMapPlace place)
        {
        }
    }

    private sealed class Game : IGameInputState
    {
        public long? DialogueWindow() => null;

        public bool MenusOpen() => true;
    }
}
