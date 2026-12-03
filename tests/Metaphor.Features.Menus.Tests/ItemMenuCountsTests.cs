using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The camp Item list's counts (#158): while its setting is on, a named row says the low byte of the focused
/// row's second value, which the hook passes as <see cref="CursorInput.RowId"/> from the choice's
/// <c>datItemContents_tag</c> array (docs/findings/camp-item-list-rows-hold-item-contents-static.md). Hook events in,
/// announcements out; made-up file text and serials only.</summary>
[Trait("Category", "Unit")]
public sealed class ItemMenuCountsTests
{
    private const string ListClass = "ItemMenuChoice@ope@ui@app";
    private const int ItemFirst = 300;

    private static readonly string[] ItemTexts = ["Tonic", "Salve", "Elixir", "Ether"];

    private readonly RecordingAnnouncer announcer = new();
    private readonly MessageEvents messages = new();
    private readonly CursorEvents cursors;
    private long now = 50_000;
    private bool countsOn = true;

    public ItemMenuCountsTests()
    {
        cursors = new CursorEvents(() => now);
        var serials = new MessageSerials([new SerialRange(MessageSerials.ItemNames, ItemFirst, 4)]);
        var screens = new MenuScreens(KnownScreens.All);
        screens.MenusRead(open: true);
        var focus = new ItemFocus(serials, announcer, new TextCleaner(TextCleanerRules.None))
        {
            CountsOn = () => countsOn,
        };
        cursors.Observe(focus);
        cursors.Observe(screens);
        screens.Observe(focus);
        screens.Observe(new UnknownScreenFocus(announcer));
        messages.ObserveFiles(serials);
        messages.ObserveSerials(focus);
        var source = string.Join("\n\n", ItemTexts.Select((text, at) =>
            $"//--------\n@ItemName_{at:000}\n{{\n{text}\n<WAIT>\n}}"));
        messages.Compiled(new MessageFileCompiled("EN/message/system/Item_Message_1.msg", 21, source));
    }

    private void Fetched(params int[] serials)
    {
        foreach (var serial in serials)
        {
            messages.Resolved(new SerialResolved(serial, 9));
        }
    }

    // The focused row's second int is the input's RowId, as the hook reads it from the choice.
    private void Cursor(int index, int? second)
    {
        now += 10;
        cursors.Handled(new CursorInput(0xa0, ClassRva: 0x100, Command: 0x1, Result: 1, Top: index, Row: 0,
            Flags: 0x66, ListClass, Count: 4, RowId: second));
    }

    private IEnumerable<string> Said() => announcer.Said.Select(said => said.Text);

    [Fact]
    public void EachNamedRowSaysTheLowByteOfItsSecondValueAfterItsName()
    {
        Fetched(300, 301);
        Cursor(0, 11);
        Cursor(1, 0x00720006);

        Assert.Equal(["Item, Tonic, 11, 1 of 4", "Salve, 6, 2 of 4"], Said());
    }

    [Fact]
    public void ARowWhoseSecondValueCannotBeReadSaysNoCount()
    {
        Fetched(300);
        Cursor(0, null);

        Assert.Equal(["Item, Tonic, 1 of 4"], Said());
    }

    [Fact]
    public void ARowWithNoKnownNameSaysNoCount()
    {
        Cursor(0, 5);

        Assert.Equal(["Item, 1 of 4"], Said());
    }

    [Fact]
    public void WithTheSettingOffTheRowsSayNoCount()
    {
        countsOn = false;
        Fetched(300);
        Cursor(0, 11);

        Assert.Equal(["Item, Tonic, 1 of 4"], Said());
    }

    // The hook passes the second value whatever the setting, and the menu screens tell its change as a move.
    [Fact]
    public void WithTheSettingOffACountChangeOnTheSameRowSaysNothing()
    {
        countsOn = false;
        Fetched(300);
        Cursor(0, 11);
        Cursor(0, 10);

        Assert.Equal(["Item, Tonic, 1 of 4"], Said());
    }

    [Fact]
    public void WithTheSettingOnACountChangeOnTheSameRowSaysTheNewCount()
    {
        Fetched(300);
        Cursor(0, 11);
        Cursor(0, 10);

        Assert.Equal(["Item, Tonic, 11, 1 of 4", "Tonic, 10, 1 of 4"], Said());
    }

    [Fact]
    public void TheOffsetFollowsTheChoicesArrayAndItsCount()
    {
        Assert.Equal(0x47b4, CampItemRows.SecondOffset(0, 3));
        Assert.Equal(0x47b4 + 16, CampItemRows.SecondOffset(2, 3));
        Assert.Null(CampItemRows.SecondOffset(3, 3));
        Assert.Null(CampItemRows.SecondOffset(0, 1537));
        Assert.Null(CampItemRows.SecondOffset(0, 0));
        Assert.Null(CampItemRows.SecondOffset(0, null));
        Assert.Null(CampItemRows.SecondOffset(-1, 3));
    }
}
