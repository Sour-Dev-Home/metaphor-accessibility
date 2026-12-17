using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The shop's screens (#736, #197): the top menu's four rows are named from the labels the game fetches for them
/// (System_General_12 to _14 and Shop_Menu_03), and a Buy or Sell row from the n-th name its view fetched by serial
/// (docs/raw-sources/shop-buy-sell-resolves-session-c-2026-11-22.md). Hook events in, announcements out; made-up file
/// text and serials only.</summary>
[Trait("Category", "Unit")]
public sealed class ShopFocusTests
{
    private const string TopClass = "ItemShopMenuChoice@ope@ui@app";
    private const string ListClass = "ItemShopChoice@ope@ui@app";
    private const int Settle = 0x1;
    private const int Flags = ShopFocus.NameFlags;
    private const int ItemFirst = 300;
    private const int EquipmentSerial = 2453;
    private const int EquipmentFirst = 2500;
    private const int ItemDescriptionFirst = 700;
    private const long Later = CursorEvents.QuietMilliseconds + 1;

    private const string ConfirmClass = "ItemShopConfirmChoice@ope@ui@app";
    private const int Nugget = ItemFirst + 4;
    private const int CancelSerial = 1430;
    private const int ConfirmBuySerial = 1431;
    private const int ConfirmSellSerial = 1432;
    private const int SwordId = 0x0005;

    private static readonly string[] ItemTexts = ["Tonic", "Salve", "Elixir", "Ether"];
    private static readonly string[] ItemDescriptions =
        ["Heals a little", "Cures poison", "Restores MP", "Clears the mind", "Shiny"];

    private static readonly int[] TabSerials = [1371, 1369, 1374, 1375, 1376, 1377];

    private readonly RecordingAnnouncer announcer = new();
    private readonly MessageEvents messages = new();
    private readonly CursorEvents cursors;
    private readonly ShopFocus focus;
    private bool descriptionsOn = true;
    private bool valuesOn = true;
    private long now = 50_000;
    // Whether a focus says "of total", by whether it is a first focus (#664); always, unless a test says otherwise.
    private Func<bool, bool> positions = _ => true;

    public ShopFocusTests()
    {
        cursors = new CursorEvents(() => now);
        var serials = new MessageSerials([
            new SerialRange("message/system/System_Message.msg", 1300, 300),
            new SerialRange(MessageSerials.ItemNames, ItemFirst, 5),
            new SerialRange(MessageSerials.EquipmentNames, EquipmentFirst, 4),
            new SerialRange(MessageSerials.ItemDescriptions, ItemDescriptionFirst, 5),
        ]);
        var screens = new MenuScreens(KnownScreens.All, first => positions(first));
        screens.MenusRead(open: true);
        focus = new ShopFocus(serials, announcer, new TextCleaner(TextCleanerRules.None))
        {
            SayPositions = first => positions(first),
            DescriptionsOn = () => descriptionsOn,
            ValuesOn = () => valuesOn,
            Equipment = new OneItem(new EquipmentItem(SwordId, "00",
                [new EquipmentStat(EquipmentStat.Attack, 299), new EquipmentStat(EquipmentStat.Hit, 99)])),
        };
        // The focus hears each cursor input before the screens turn it into a screen event, as MenusModule wires it.
        cursors.Observe(focus);
        cursors.Observe(screens);
        screens.Observe(focus);
        screens.Observe(new UnknownScreenFocus(announcer));
        messages.ObserveFiles(serials);
        messages.ObserveSerials(focus);
        messages.Compiled(new MessageFileCompiled("EN/message/system/System_Message.msg", 20,
            string.Join("\n\n", Enumerable.Range(0, 300).Select(at => (1300 + at) switch
            {
                CancelSerial => Entry("System_Window_01", "Cancel"),
                ConfirmBuySerial => Entry("System_Window_02", "Buy"),
                ConfirmSellSerial => Entry("System_Window_03", "Sell"),
                var serial => Entry($"System_Filler_{at:000}", $"Text {serial}"),
            }))));
        messages.Compiled(new MessageFileCompiled("EN/message/system/Item_Message_1.msg", 21,
            string.Join("\n\n", ItemTexts.Select((text, at) => Entry($"ItemName_Consumable_{at:000}", text))
                .Append(Entry("ItemName_CASH_001", "Nugget")))));
        messages.Compiled(new MessageFileCompiled("EN/message/system/Item_Message_2.msg", 22, string.Join("\n\n",
            ItemDescriptions.Select((text, at) => Entry($"ItemText_Consumable_{at:000}", text)))));
        messages.Compiled(new MessageFileCompiled("EN/message/system/Equip_Message_1.msg", 12, string.Join("\n\n",
            Entry("WeaponName_SSWORD_01", "Sword"), Entry("ArmorName_Heavy_01", "Mail"),
            Entry("SubarmorName_GLOVE_01", "Gloves"), Entry("AccessoryName_Ring_01", "Ring"))));
    }

    private static string Entry(string label, string text) => $"//--------\n@{label}\n{{\n{text}\n<WAIT>\n}}";

    // A Sell tab's batch: its rows, then the tab names (flags 2).
    private void SellBatch(params int[] fetched)
    {
        Fetched(fetched);
        foreach (var serial in TabSerials)
        {
            messages.Resolved(new SerialResolved(serial, 2));
        }
    }

    private void Fetched(params int[] fetched)
    {
        foreach (var serial in fetched)
        {
            messages.Resolved(new SerialResolved(serial, Flags));
        }
    }

    private void Cursor(string screenClass, int index, int? count) =>
        cursors.Handled(new CursorInput(0xa0, ClassRva: 0x100, Settle, Result: 1, Top: index, Row: 0, Flags: 0x46,
            screenClass, count));

    private IEnumerable<string> Said() => announcer.Said.Select(said => said.Text);

    [Fact]
    public void TheTopMenuRowsAreNamedFromTheirFetchedLabels()
    {
        Cursor(TopClass, 0, count: 4);
        Cursor(TopClass, 1, count: 4);
        Cursor(TopClass, 3, count: 4);

        Assert.Equal(["Shop, Text 1491, 1 of 4", "Text 1492, 2 of 4", "Text 1362, 4 of 4"], Said());
    }

    [Fact]
    public void AListRowIsTheNthItemNameTheViewFetched()
    {
        Fetched(301, 300, 303);
        Cursor(ListClass, 0, count: 37);
        now += 10;
        Cursor(ListClass, 2, count: 37);

        Assert.Equal(["Salve, 1 of 37", "Ether, 3 of 37"], Said());
    }

    [Fact]
    public void PromptsAndColumnLabelsFetchedBesideTheRowsAreNotRows()
    {
        Fetched(1383, 1384);
        Fetched(300, 301);
        Cursor(ListClass, 1, count: 37);

        Assert.Equal(["Salve, 2 of 37"], Said());
    }

    [Fact]
    public void ARowWhoseNameHasNoKnownTextIsSaidByPosition()
    {
        Fetched(EquipmentSerial, 301);
        Cursor(ListClass, 0, count: 37);
        now += 10;
        Cursor(ListClass, 1, count: 37);

        Assert.Equal(["1 of 37", "Salve, 2 of 37"], Said());
    }

    // #736: Buy opened on weapons said positions only, as their names' file wasn't known.
    [Fact]
    public void ABuyListWeaponOrArmourRowIsNamedFromTheEquipmentNames()
    {
        Fetched(EquipmentFirst, EquipmentFirst + 1);
        Cursor(ListClass, 0, count: 37);
        now += 10;
        Cursor(ListClass, 1, count: 37);

        Assert.Equal(["Sword, 1 of 37", "Mail, 2 of 37"], Said());
    }

    // The equipment tabs are told by their rows' label groups, not only by their place next to the last tab.
    [Fact]
    public void ASellEquipmentTabIsNamedByItsRowsLabelGroup()
    {
        Cursor(TopClass, 1, count: 4);
        SellBatch(1412, Nugget);
        Cursor(ListClass, 0, count: 2);
        now += 10;
        SellBatch(EquipmentFirst + 2);
        Cursor(ListClass, 0, count: 3);

        Assert.Equal("Text 1376, Gloves, 1 of 3", Said().Last());
    }

    [Fact]
    public void ANewViewsFetchesStartTheRowsAfresh()
    {
        Fetched(300, 301);
        Cursor(ListClass, 1, count: 37);
        now += Later;
        Fetched(302);
        Cursor(ListClass, 0, count: 37);

        Assert.Equal(["Salve, 2 of 37", "Elixir, 1 of 37"], Said());
    }

    [Fact]
    public void SellAllIsTheFirstRowOfTheSellList()
    {
        Fetched(1412, 300);
        Cursor(ListClass, 0, count: 2);
        now += 10;
        Cursor(ListClass, 1, count: 2);

        Assert.Equal(["Text 1412, 1 of 2", "Tonic, 2 of 2"], Said());
    }

    [Fact]
    public void BuyOpensOnItsOwnFirstRowNotTheSellRowsFetchedBehindTheMenu()
    {
        Cursor(TopClass, 1, count: 4);
        Fetched(1412, Nugget);
        Cursor(TopClass, 0, count: 4);
        Fetched(301, 302);
        Cursor(ListClass, 0, count: 37);

        Assert.Equal("Salve, 1 of 37", Said().Last());
    }

    [Fact]
    public void EachSellTabIsNamedOnOpeningAndOnEachSwitch()
    {
        Cursor(TopClass, 1, count: 4);
        SellBatch(1412, Nugget);
        Cursor(ListClass, 0, count: 2);
        now += 10;
        SellBatch(ItemFirst, ItemFirst + 1);
        Cursor(ListClass, 0, count: 5);
        now += 10;
        SellBatch(EquipmentSerial);
        Cursor(ListClass, 0, count: 3);

        Assert.Equal(
            ["Shop, Text 1492, 2 of 4", "Text 1371, Text 1412, 1 of 2", "Text 1369, Tonic, 1 of 5", "Text 1374, 1 of 3"],
            Said());
    }

    // #1082: under speech.positions = firstFocus, opening the list and each Sell tab switch say the position, on the
    // same row or another; a move after one doesn't.
    [Fact]
    public void WithFirstFocusOpeningTheListAndEachTabSwitchSayThePosition()
    {
        positions = first => first;
        Cursor(TopClass, 1, count: 4);
        SellBatch(1412, Nugget);
        Cursor(ListClass, 0, count: 2);
        now += 10;
        SellBatch(ItemFirst, ItemFirst + 1);
        Cursor(ListClass, 0, count: 5);
        now += 10;
        Cursor(ListClass, 1, count: 5);
        now += 10;
        SellBatch(1412, Nugget);
        Cursor(ListClass, 0, count: 2);

        Assert.Equal(
            ["Shop, Text 1492, 2 of 4", "Text 1371, Text 1412, 1 of 2", "Text 1369, Tonic, 1 of 5", "Salve",
                "Text 1371, Text 1412, 1 of 2"],
            Said());
    }

    [Fact]
    public void TheBuyListSaysNoTab()
    {
        Cursor(TopClass, 0, count: 4);
        SellBatch(ItemFirst);
        Cursor(ListClass, 0, count: 5);

        Assert.Equal("Tonic, 1 of 5", Said().Last());
    }

    [Fact]
    public void TheConfirmRowsAreNamedFromTheWindowLabelsFetchedAsItOpens()
    {
        Fetched(ConfirmBuySerial, CancelSerial);
        Cursor(ConfirmClass, 0, count: 2);
        Fetched(ItemFirst);
        Cursor(ConfirmClass, 1, count: 2);

        Assert.Equal(["Buy, 1 of 2", "Cancel, 2 of 2"], Said());
    }

    private void Row(int name, int? description)
    {
        messages.Resolved(new SerialResolved(name, Flags));
        if (description is { } text)
        {
            messages.Resolved(new SerialResolved(text, ShopFocus.DescriptionFlags));
        }
    }

    private string? Details(int index, bool onList = true) =>
        focus.Details(new ScreenEvent(ScreenChange.FocusMoved, onList ? ShopFocus.List : ShopFocus.Top,
            onList ? ListClass : TopClass, index, 3));

    [Fact]
    public void ARowsDetailsAreTheDescriptionFetchedAfterItsName()
    {
        Row(ItemFirst + 1, ItemDescriptionFirst + 1);
        Row(ItemFirst, ItemDescriptionFirst);
        Row(ItemFirst + 2, ItemDescriptionFirst + 2);
        Cursor(ListClass, 0, count: 3);

        Assert.Equal("Cures poison", Details(0));
        Assert.Equal("Heals a little", Details(1));
        Assert.Equal("Restores MP", Details(2));
    }

    [Fact]
    public void ARowWithNoDescriptionFetchedSaysNone()
    {
        Row(ItemFirst, null);
        Row(ItemFirst + 1, ItemDescriptionFirst + 1);
        Cursor(ListClass, 0, count: 2);

        Assert.Null(Details(0));
        Assert.Equal("Cures poison", Details(1));
    }

    [Fact]
    public void ADroppedDescriptionSilencesOnlyItsOwnRow()
    {
        Row(ItemFirst, ItemDescriptionFirst);
        Row(ItemFirst + 1, null);
        Row(ItemFirst + 2, ItemDescriptionFirst + 2);
        Cursor(ListClass, 0, count: 3);

        Assert.Equal("Heals a little", Details(0));
        Assert.Null(Details(1));
        Assert.Equal("Restores MP", Details(2));
    }

    [Fact]
    public void ADescriptionFetchedOutOfOrderStaysWithItsOwnRow()
    {
        Row(ItemFirst, null);
        Row(ItemFirst + 1, ItemDescriptionFirst + 1);
        messages.Resolved(new SerialResolved(ItemDescriptionFirst, ShopFocus.DescriptionFlags));
        Cursor(ListClass, 0, count: 2);

        Assert.Equal("Heals a little", Details(0));
        Assert.Equal("Cures poison", Details(1));
    }

    [Fact]
    public void SellAllsDetailsAreItsTotalWhileValuesAreOn()
    {
        var sellAll = new ScreenEvent(ScreenChange.FocusMoved, ShopFocus.List, ListClass, 0, 5)
        {
            ShopRow = new ShopRow(ShopRows.NoItem, 0, 535),
        };

        Assert.Equal("Total 535 money", focus.Details(sellAll));
        descriptionsOn = false;
        Assert.Equal("Total 535 money", focus.Details(sellAll));
        valuesOn = false;
        Assert.Null(focus.Details(sellAll));
    }

    [Fact]
    public void DetailsAreNullOffTheListAndWhenTheSettingIsOff()
    {
        Row(ItemFirst, ItemDescriptionFirst);
        Cursor(ListClass, 0, count: 1);
        Assert.Null(Details(0, onList: false));

        descriptionsOn = false;

        Assert.Null(Details(0));
    }

    [Fact]
    public void AListRowSaysItsPriceAndOwnedCountBeforeItsPosition()
    {
        Fetched(301, 300);
        ShopCursor(1, new ShopRow(0x1001, 3, 120));

        Assert.Equal(["Tonic, 120 money, owned 3, 2 of 14"], Said());
    }

    [Fact]
    public void ARowSaysNoPriceWhenTheSettingIsOffOrItsRecordIsUnread()
    {
        Fetched(301, 300);
        valuesOn = false;
        ShopCursor(1, new ShopRow(0x1001, 3, 120));
        valuesOn = true;
        now += 10;
        ShopCursor(0, null);

        Assert.Equal(["Tonic, 2 of 14", "Salve, 1 of 14"], Said());
    }

    [Fact]
    public void ASellTabSwitchOnTheSameRowSaysTheNewTabsRowValuesAndSellAllItsTotal()
    {
        Cursor(TopClass, 1, count: 4);
        SellBatch(1412, Nugget);
        ShopCursor(0, new ShopRow(ShopRows.NoItem, 0, 900), count: 2);
        now += 10;
        SellBatch(ItemFirst, ItemFirst + 1);
        ShopCursor(0, new ShopRow(0x1000, 2, 60), count: 5);

        Assert.Equal(
            ["Shop, Text 1492, 2 of 4", "Text 1371, Text 1412, total 900 money, 1 of 2", "Text 1369, Tonic, 60 money, owned 2, 1 of 5"],
            Said());
    }

    private sealed class OneItem(EquipmentItem item) : IEquipmentItems
    {
        public EquipmentItem? ById(int id) => id == item.Id ? item : null;

        public EquipmentItem? ByName(string labelHash) => null;
    }

    private string? DetailsFor(int itemId) =>
        focus.Details(new ScreenEvent(ScreenChange.FocusMoved, ShopFocus.List, ListClass, 0, 1)
        {
            ShopRow = new ShopRow(itemId, 1, 55200),
        });

    [Fact]
    public void ARowsDetailsSayItsStatsByItemIdBeforeItsDescription()
    {
        Row(ItemFirst, ItemDescriptionFirst);
        Cursor(ListClass, 0, count: 1);

        Assert.Equal("Attack 299, Hit 99. Heals a little", DetailsFor(SwordId));
    }

    [Fact]
    public void ARowOfAnItemWithNoStatsOrWithEquipmentOffSaysOnlyItsDescription()
    {
        Row(ItemFirst, ItemDescriptionFirst);
        Cursor(ListClass, 0, count: 1);

        Assert.Equal("Heals a little", DetailsFor(0x2001));
        valuesOn = false;
        Assert.Equal("Heals a little", DetailsFor(SwordId));
    }

    [Fact]
    public void AnItemWithStatsAndNoDescriptionSaysTheStatsAlone()
    {
        Row(ItemFirst, null);
        Cursor(ListClass, 0, count: 1);

        Assert.Equal("Attack 299, Hit 99.", DetailsFor(SwordId));
    }

    [Fact]
    public void TheConfirmRowsKeepTheirNamesWhenTheBoxOpensAgainWithNoFetch()
    {
        Fetched(ConfirmBuySerial, CancelSerial);
        ConfirmCursor(0xa0, 0);
        ConfirmCursor(0xa0, 1);
        ConfirmCursor(0xb0, 0);
        ConfirmCursor(0xb0, 1);

        Assert.Equal(["Buy, 1 of 2", "Cancel, 2 of 2", "Buy, 1 of 2", "Cancel, 2 of 2"], Said());
    }

    [Fact]
    public void ASellConfirmKeepsItsOwnNamesNotTheBuyOnes()
    {
        Fetched(ConfirmBuySerial, CancelSerial);
        ConfirmCursor(0xa0, 0);
        Cursor(TopClass, 1, count: 4);
        ShopCursor(0, new ShopRow(0x1000, 1, 60));
        Fetched(ConfirmSellSerial, CancelSerial);
        ConfirmCursor(0xc0, 0);
        ConfirmCursor(0xd0, 0);
        ConfirmCursor(0xd0, 1);

        Assert.Equal("Sell, 1 of 2", Said().ElementAt(^2));
        Assert.Equal("Cancel, 2 of 2", Said().Last());
    }

    private void ConfirmCursor(long manager, int index)
    {
        now += 10;
        cursors.Handled(new CursorInput(manager, ClassRva: 0x100, Settle, Result: 1, Top: index, Row: 0, Flags: 0x46,
            ConfirmClass, Count: 2));
    }

    private void ShopCursor(int index, ShopRow? row, int count = 14) =>
        cursors.Handled(new CursorInput(0xa0, ClassRva: 0x100, Settle, Result: 1, Top: index, Row: 0, Flags: 0x46,
            ListClass, Count: count, ShopRow: row));
}
