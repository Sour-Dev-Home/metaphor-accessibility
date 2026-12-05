using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The Equipment item list's row names (#923): the equipment names the game fetches (flags 8) as rows come into
/// a view of <see cref="EquipmentFocus.ViewRows"/> lines name them in order, leaving out the worn row the list opens on,
/// which is named by the item worn in the slot. The 18-row sequence is the 2026-11-24 session's (#923). A batch that
/// doesn't fit the view says positions only. Hook events in, announcements out; made-up file text only.</summary>
[Trait("Category", "Unit")]
public sealed class EquipmentItemNamesTests
{
    private const string SlotsClass = "EquipPartsChoice@ope@ui@app";
    private const string ItemsClass = "EquipMenuItemList@ope@ui@app";
    private const int Settle = 0x1;
    private const int MoveDown = 0x15;
    private const string SwapClass = "EquipSwapCharaSelChoice@ope@ui@app";
    private const int Step = 0x14;
    private const int First = 1458;
    private const int Count = 62;

    // The armour and gear lists' header, MainMenu_Equip_06 ("DEF", serial 1463, flags 8), fetched before their rows
    // (2026-11-29 session, docs/findings/equipment-item-list-refetches-its-view.md).
    private const int ListHeader = 1463;
    private const int Member = 7;
    private const int Seeker = 9441;
    private const int ArmourSlotLabel = 1512;
    private const int FirstArmour = 2600;
    private const int Armours = 12;
    private const int Worn = FirstArmour;

    private readonly RecordingAnnouncer announcer = new();
    private readonly CursorEvents cursors = new();
    private readonly MessageEvents messages = new();

    public EquipmentItemNamesTests()
    {
        var serials = new MessageSerials([
            new SerialRange("message/system/System_Message.msg", First, Count),
            new SerialRange(MessageSerials.EquipmentNames, FirstArmour, Armours),
            new SerialRange(MessageSerials.ArchetypeNames, Seeker, 1),
            new SerialRange(MessageSerials.CharacterNames, Member, 1),
        ]);
        messages.ObserveFiles(serials);
        var source = string.Join("\n\n", Enumerable.Range(0, Count).Select(at => Entry(
            at + First == ListHeader ? "MainMenu_Equip_06" : $"System_General_{at:00}", $"Text {at + First}")));
        messages.Compiled(new MessageFileCompiled("EN/message/CharaName.msg", 1, Entry("CharaName_PC04_Haizame", "Heismay")));
        messages.Compiled(new MessageFileCompiled("EN/message/system/System_Message.msg", 21, source));
        messages.Compiled(new MessageFileCompiled("EN/message/system/Equip_Message_1.msg", 12, string.Join("\n\n",
            Enumerable.Range(0, Armours).Select(at => Entry($"ArmorName_{at:00}", at == 0 ? "Worn mail" : $"Armour {at}")))));
        messages.Compiled(new MessageFileCompiled("EN/message/ATCategoryName.msg", 30, Entry("ATCategoryName_01", "Seeker")));
        var screens = new MenuScreens(KnownScreens.All);
        screens.MenusRead(open: true);
        var focus = new EquipmentFocus(serials, announcer, new TextCleaner(TextCleanerRules.None));
        // As MenusModule wires it: the focus hears each cursor record before the menu screens do.
        cursors.Observe(focus);
        cursors.Observe(screens);
        screens.Observe(focus);
        messages.ObserveSerials(focus);
        screens.Observe(new UnknownScreenFocus(announcer));
    }

    private static string Entry(string label, string text) => $"//--------\n@{label}\n{{\n{text}\n<WAIT>\n}}";

    private void Cursor(string screenClass, int top, int row, int? count, int command = Settle, int? sort = null) =>
        cursors.Handled(new CursorInput(
            0xa0, ClassRva: 0x100, command, Result: 1, top, row, Flags: 0x66, screenClass, count, Mode: sort));

    // The armour slot's list opened from the slot list: the character's block with the worn armour, the slot row, then
    // the names fetched for the view before the list's first cursor record.
    private void OpenArmourList(int? worn, int top, int count, params int[] fetched)
    {
        messages.Resolved(new SerialResolved(Seeker, 8));
        if (worn is { } item)
        {
            messages.Resolved(new SerialResolved(ArmourSlotLabel, 21));
            messages.Resolved(new SerialResolved(item, 8));
        }
        Cursor(SlotsClass, 2, 0, count: 5);
        Fetch(fetched);
        Cursor(ItemsClass, top, 0, count);
    }

    private void Fetch(params int[] names)
    {
        foreach (var name in names)
        {
            messages.Resolved(new SerialResolved(name, 8));
            messages.Resolved(new SerialResolved(name + 1206, 7));
        }
    }

    // The member's block the game fetches again on the item list (2026-11-29 session): the member, the archetype and the
    // worn armour after its slot label.
    private void Block()
    {
        messages.Resolved(new SerialResolved(Member, 9));
        messages.Resolved(new SerialResolved(Seeker, 8));
        messages.Resolved(new SerialResolved(ArmourSlotLabel, 21));
        messages.Resolved(new SerialResolved(Worn, 8));
    }

    // The list's header and its rows' names, after the block.
    private void Header(params int[] names)
    {
        messages.Resolved(new SerialResolved(ListHeader, 8));
        Fetch(names);
    }

    private IEnumerable<string> Said() => announcer.Said.Select(said => said.Text);

    // 2026-11-29, 6244322 ms: Heismay's armour list fetched the block again, then the header and the five names.
    [Fact]
    public void NamesFetchedAfterTheBlockTheListFetchesAgainNameTheRows()
    {
        Block();
        Cursor(SlotsClass, 2, 0, count: 5);
        Block();
        Header(2601, 2602, 2603, 2604, 2605);
        Cursor(ItemsClass, 5, 0, count: 18);
        Cursor(ItemsClass, 4, 0, count: 18);

        Assert.Equal(["Worn mail, equipped, 6 of 18", "Armour 5, 5 of 18"], Said().TakeLast(2));
    }

    // 6250301 ms: scrolling one row fetched the block and every row on view again, not only the new one.
    [Fact]
    public void AScrollThatFetchesTheWholeViewAgainNamesItsRows()
    {
        OpenArmourList(Worn, top: 5, count: 18, 2601, 2602, 2603, 2604, 2605);
        Cursor(ItemsClass, 5, 1, count: 18, command: Step);
        Block();
        Header(2602, 2603, 2604, 2605, 2606);
        Cursor(ItemsClass, 5, 1, count: 18);
        Cursor(ItemsClass, 0, 1, count: 18, command: MoveDown);
        Cursor(ItemsClass, 0, 1, count: 18);

        Assert.Equal(["Armour 6, 7 of 18", "Armour 2, 2 of 18"], Said().TakeLast(2));
    }

    // 6238717 ms: back from the swap at index 1, the list fetched its view again; the worn row stays where it opened.
    [Fact]
    public void BackFromTheSwapTheWornRowStaysWhereTheListOpened()
    {
        OpenArmourList(Worn, top: 2, count: 39, 2601, 2602, 2603, 2604, 2605);
        Cursor(ItemsClass, 1, 0, count: 39, command: MoveDown);
        Cursor(ItemsClass, 1, 0, count: 39);
        Cursor(SwapClass, 0, 0, count: 1);
        Block();
        Header(2601, 2602, 2603, 2604, 2605);
        Cursor(ItemsClass, 1, 0, count: 39);
        Cursor(ItemsClass, 2, 0, count: 39, command: Step);
        Cursor(ItemsClass, 2, 0, count: 39);

        Assert.Equal(["Armour 2, 2 of 39", "Worn mail, equipped, 3 of 39"], Said().TakeLast(2));
    }

    // 6200850-6201700 ms: the gear list's opening, where the log's 2-second repeat gate would hide a block fetched again
    // before the header, then a move off the worn row that fetched the block from its archetype and no names.
    [Fact]
    public void AMoveThatFetchesOnlyTheBlockKeepsTheNames()
    {
        Block();
        Cursor(SlotsClass, 2, 0, count: 5);
        Block();
        Header(2601, 2602, 2603, 2604, 2605);
        Cursor(ItemsClass, 2, 0, count: 39);
        Cursor(ItemsClass, 3, 0, count: 39, command: Step);
        messages.Resolved(new SerialResolved(Seeker, 8));
        messages.Resolved(new SerialResolved(ArmourSlotLabel, 21));
        messages.Resolved(new SerialResolved(Worn, 8));
        Cursor(ItemsClass, 3, 0, count: 39);

        Assert.Equal("Armour 3, 4 of 39", Said().Last());
    }

    // #923: "6 of 18", "5 of 18" and "1 of 18", positions only.
    [Fact]
    public void TheEighteenRowListNamesTheWornRowItOpensOnAndTheFiveFetchedAroundIt()
    {
        OpenArmourList(Worn, top: 5, count: 18, 2601, 2602, 2603, 2604, 2605);
        Cursor(ItemsClass, 4, 0, count: 18);
        Cursor(ItemsClass, 0, 0, count: 18);

        Assert.Equal(["Worn mail, equipped, 6 of 18", "Armour 5, 5 of 18", "Armour 1, 1 of 18"], Said().Skip(1));
    }

    [Fact]
    public void AStepThatScrollsTheViewNamesTheRowItFetched()
    {
        OpenArmourList(Worn, top: 5, count: 18, 2601, 2602, 2603, 2604, 2605);
        Cursor(ItemsClass, 5, 0, count: 18, command: MoveDown);
        Fetch(2606);
        Cursor(ItemsClass, 5, 1, count: 18);

        Assert.Equal("Armour 6, 7 of 18", Said().Last());
    }

    [Fact]
    public void AnEmptySlotsListNamesEveryRowOnView()
    {
        OpenArmourList(worn: null, top: 0, count: 7, 2601, 2602, 2603, 2604, 2605, 2606);
        Cursor(ItemsClass, 5, 0, count: 7);

        Assert.Equal(["Armour 1, 1 of 7", "Armour 6, 6 of 7"], Said().Skip(1));
    }

    // #217: the screen marks the worn item "E"; speech says "equipped" on that row only, also when moving back to it.
    [Fact]
    public void OnlyTheWornRowSaysEquipped()
    {
        OpenArmourList(Worn, top: 5, count: 18, 2601, 2602, 2603, 2604, 2605);
        Cursor(ItemsClass, 4, 0, count: 18);
        Cursor(ItemsClass, 5, 0, count: 18);

        Assert.Equal(
            ["Worn mail, equipped, 6 of 18", "Armour 5, 5 of 18", "Worn mail, equipped, 6 of 18"], Said().Skip(1));
    }

    [Fact]
    public void ABatchThatDoesNotFitTheViewSaysPositionsOnly()
    {
        OpenArmourList(Worn, top: 5, count: 18, 2601, 2602, 2603, 2604);
        Cursor(ItemsClass, 4, 0, count: 18);

        Assert.Equal(["equipped, 6 of 18", "5 of 18"], Said().Skip(1));
    }

    // #1368: LB/RB steps the list's sort position (ScreenModes.EquipItemSortOffset) and reorders the rows, so the row the
    // list opened on no longer holds the worn item, and the names fetched by row no longer fit. Without the item IDs'
    // tables the rows say positions only for the rest of the visit.
    [Fact]
    public void AfterASortTheOpeningRowNoLongerSaysEquippedAndTheRowsSayPositions()
    {
        messages.Resolved(new SerialResolved(Seeker, 8));
        messages.Resolved(new SerialResolved(ArmourSlotLabel, 21));
        messages.Resolved(new SerialResolved(Worn, 8));
        Cursor(SlotsClass, 2, 0, count: 5);
        Fetch(2601, 2602, 2603, 2604, 2605);
        Cursor(ItemsClass, 5, 0, count: 18, sort: 0);
        Cursor(ItemsClass, 5, 0, count: 18, sort: 1);
        Cursor(ItemsClass, 4, 0, count: 18, sort: 1);

        Assert.Equal(["Worn mail, equipped, 6 of 18", "Sorted by EVA, 6 of 18", "5 of 18"], Said().Skip(1));
    }

    // #1368, by ear 2026-12-04 on build 548ddc95: the armour list's positions 0 to 3 are Def, EVA, Newest, Rarity.
    [Fact]
    public void ASortSaysItsLabelOnceForTheArmourList()
    {
        OpenArmourList(Worn, top: 5, count: 18, 2601, 2602, 2603, 2604, 2605);
        Cursor(ItemsClass, 5, 0, count: 18, sort: 0);
        Cursor(ItemsClass, 5, 0, count: 18, sort: 2);
        Cursor(ItemsClass, 4, 0, count: 18, sort: 2);
        Cursor(ItemsClass, 5, 0, count: 18, sort: 3);

        Assert.Equal(
            ["Sorted by Newest, Worn mail, equipped, 6 of 18", "Armour 5, 5 of 18", "Sorted by Rarity, Worn mail, equipped, 6 of 18"],
            Said().TakeLast(3));
    }

    [Fact]
    public void AMoveAfterASortDoesNotSayItAgain()
    {
        OpenArmourList(Worn, top: 5, count: 18, 2601, 2602, 2603, 2604, 2605);
        Cursor(ItemsClass, 5, 0, count: 18, sort: 0);
        Cursor(ItemsClass, 5, 0, count: 18, sort: 1);
        Cursor(ItemsClass, 4, 0, count: 18, sort: 1);

        Assert.DoesNotContain("Sorted", Said().Last());
    }

    [Fact]
    public void AnUnverifiedListSaysNothingNewForASort()
    {
        Assert.Null(EquipmentSortLabels.Say(4, 1));
        Assert.Null(EquipmentSortLabels.Say(1, 4));
        Assert.Equal("Sorted by Hit", EquipmentSortLabels.Say(1, 1));
    }

    // A sort position the hook can't read leaves the list as it opened.
    [Fact]
    public void AnUnreadSortPositionKeepsTheWornRowWhereTheListOpened()
    {
        OpenArmourList(Worn, top: 5, count: 18, 2601, 2602, 2603, 2604, 2605);
        Cursor(ItemsClass, 4, 0, count: 18, sort: 1);
        Cursor(ItemsClass, 5, 0, count: 18, sort: 1);

        Assert.Equal(["Armour 5, 5 of 18", "Worn mail, equipped, 6 of 18"], Said().TakeLast(2));
    }
}
