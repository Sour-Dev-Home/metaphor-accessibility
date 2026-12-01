using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus.Tests;

/// <summary>Battle's item list says how many of each row's item the party holds after its name (#937): the low byte of
/// the focused row's second value, which the hook passes as <see cref="CursorInput.RowId"/>
/// (<see cref="BattleItemRows"/>). Made-up file text and serials; the values are the 2026-11-30 capture's.</summary>
[Trait("Category", "Unit")]
public sealed class BattleItemQuantityTests
{
    private const string ItemClass = "BTL_ItemSelect@ope@ui@app";
    private const int ItemFirst = 300;

    private readonly RecordingAnnouncer announcer = new();
    private readonly MessageEvents messages = new();
    private readonly CursorEvents cursors;
    private readonly MenuScreens screens = new(KnownScreens.All);
    private readonly long now = 50_000;
    private bool countsOn = true;

    public BattleItemQuantityTests()
    {
        cursors = new CursorEvents(() => now);
        var serials = new MessageSerials([new SerialRange(MessageSerials.ItemNames, ItemFirst, 3)]);
        messages.ObserveFiles(serials);
        screens.MenusRead(open: false);
        cursors.Observe(screens);
        var items = BattleListFocus.Items(serials, announcer, new TextCleaner(TextCleanerRules.None), () => now,
            viewsOn: null, tabsOn: null, countsOn: () => countsOn);
        screens.Observe(items);
        messages.ObserveSerials(items);
        messages.Compiled(new MessageFileCompiled("EN/message/system/Item_Message_1.msg", 15,
            "//--------\n@Item_000\n{\nTonic\n<WAIT>\n}\n\n//--------\n@Item_001\n{\nSalve\n<WAIT>\n}\n\n" +
            "//--------\n@Item_002\n{\nEther\n<WAIT>\n}"));
    }

    private void Open(int? second)
    {
        foreach (var serial in new[] { ItemFirst, ItemFirst + 1, ItemFirst + 2 })
        {
            messages.Resolved(new SerialResolved(serial, BattleListFocus.NameFlags));
        }
        Settle(0, second);
    }

    // The focused row's second int is the input's RowId, as the hook reads it from the choice.
    private void Settle(int index, int? second) =>
        cursors.Handled(new CursorInput(0xa0, ClassRva: 0x100, Command: 0x1, Result: 1, Top: index, Row: 0,
            Flags: 0x46, ItemClass, Count: 3, RowId: second));

    private IEnumerable<string> Said() => announcer.Said.Select(said => said.Text);

    [Fact]
    public void EachRowSaysTheLowByteOfItsSecondValueAfterItsName()
    {
        Open(0x0b);
        Settle(1, 0x00720006);
        Settle(2, 0x006D0006);

        Assert.Equal(["Items, Tonic, 11, 1 of 3", "Salve, 6, 2 of 3", "Ether, 6, 3 of 3"], Said());
    }

    [Fact]
    public void ARowWhoseSecondValueCannotBeReadSaysNoCount()
    {
        Open(0x0b);
        Settle(1, null);

        Assert.Equal(["Items, Tonic, 11, 1 of 3", "Salve, 2 of 3"], Said());
    }

    [Fact]
    public void WithTheSettingOffTheRowsSayNoCount()
    {
        countsOn = false;

        Open(0x0b);

        Assert.Equal(["Items, Tonic, 1 of 3"], Said());
    }

    [Fact]
    public void TheCountIsTheLowByteAndTheOffsetFollowsTheRows()
    {
        Assert.Equal(4, BattleItemRows.CountOf(0x00720004));
        Assert.Equal(0x23fc, BattleItemRows.SecondOffset(0, 11));
        Assert.Equal(0x23fc + 80, BattleItemRows.SecondOffset(10, 11));
        Assert.Null(BattleItemRows.SecondOffset(11, 11));
        Assert.Null(BattleItemRows.SecondOffset(0, 512));
        Assert.Null(BattleItemRows.SecondOffset(0, null));
        Assert.Equal(0x23f8, BattleItemRows.IdOffset(0, 11));
        Assert.Equal(0x23f8 + 80, BattleItemRows.IdOffset(10, 11));
        Assert.Null(BattleItemRows.IdOffset(11, 11));
    }
}
