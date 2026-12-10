using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The shop's Appraise list (#1917): each row by the name its view fetched, as the Buy list's, and its fee from
/// the row's record (read as the row's number). Hook events in, announcements out; made-up file text and serials only.
/// </summary>
[Trait("Category", "Unit")]
public sealed class ShopAppraisalFocusTests
{
    private const string AppraisalClass = "ItemShopAppraisalChoice@ope@ui@app";
    private const int Settle = 0x1;
    private const int ItemFirst = 300;
    private const int SystemSerial = 1382;

    private static readonly string[] ItemTexts = ["Dull Blade", "Odd Stone", "Cracked Orb"];

    private readonly RecordingAnnouncer announcer = new();
    private readonly MessageEvents messages = new();
    private readonly CursorEvents cursors;
    private long now = 50_000;

    public ShopAppraisalFocusTests()
    {
        cursors = new CursorEvents(() => now);
        var serials = new MessageSerials([
            new SerialRange("message/system/System_Message.msg", 1300, 300),
            new SerialRange(MessageSerials.ItemNames, ItemFirst, ItemTexts.Length),
        ]);
        var screens = new MenuScreens(KnownScreens.All, _ => true);
        screens.MenusRead(open: true);
        var focus = new ShopAppraisalFocus(serials, announcer, new TextCleaner(TextCleanerRules.None));
        // The focus hears each cursor input before the screens turn it into a screen event, as the wiring has it.
        cursors.Observe(focus);
        cursors.Observe(screens);
        screens.Observe(focus);
        screens.Observe(new UnknownScreenFocus(announcer));
        messages.ObserveFiles(serials);
        messages.ObserveSerials(focus);
        messages.Compiled(new MessageFileCompiled("EN/message/system/System_Message.msg", 20,
            string.Join("\n\n", Enumerable.Range(0, 300).Select(at => Entry($"System_Filler_{at:000}", $"Text {1300 + at}")))));
        messages.Compiled(new MessageFileCompiled("EN/message/system/Item_Message_1.msg", 21,
            string.Join("\n\n", ItemTexts.Select((text, at) => Entry($"ItemName_Consumable_{at:000}", text)))));
    }

    private static string Entry(string label, string text) => $"//--------\n@{label}\n{{\n{text}\n<WAIT>\n}}";

    private void Fetched(params int[] fetched)
    {
        foreach (var serial in fetched)
        {
            messages.Resolved(new SerialResolved(serial, ShopFocus.NameFlags));
        }
    }

    private void Cursor(int index, int? count, int? fee) =>
        cursors.Handled(new CursorInput(0xa0, ClassRva: 0x100, Settle, Result: 1, Top: index, Row: 0, Flags: 0x46,
            AppraisalClass, count, RowId: fee));

    private IEnumerable<string> Said() => announcer.Said.Select(said => said.Text);

    [Fact]
    public void EnteringSaysTheListThenTheRowsNameFeeAndPosition()
    {
        Fetched(SystemSerial, ItemFirst, ItemFirst + 2);
        Cursor(0, count: 2, fee: 300);
        now += 10;
        Cursor(1, count: 2, fee: 1200);

        Assert.Equal(["Appraisal, Dull Blade, 300 money, 1 of 2", "Cracked Orb, 1200 money, 2 of 2"], Said());
    }

    [Fact]
    public void AnEmptyListSaysThereIsNothingToAppraise()
    {
        Fetched(SystemSerial);
        Cursor(0, count: 0, fee: null);

        Assert.Equal(["Appraisal, nothing to appraise"], Said());
    }

    [Fact]
    public void ARowWithNoFetchedNameOrFeeIsSaidByPosition()
    {
        Cursor(0, count: 3, fee: null);

        Assert.Equal(["Appraisal, 1 of 3"], Said());
    }
}
