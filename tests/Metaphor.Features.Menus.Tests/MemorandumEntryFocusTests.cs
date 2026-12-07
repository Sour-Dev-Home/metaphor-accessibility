using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus.Tests;

/// <summary>An opened Memorandum entry (#1087): the entry screen (count 0, as on 2026-12-05 run 3) says the title of the
/// entry the list's cursor was on, then each of its pages, labelled with the title's number in the texts' file; the
/// list keeps its titles and positions. Hook events in, announcements out; made-up text only.</summary>
[Trait("Category", "Unit")]
public sealed class MemorandumEntryFocusTests
{
    private const int Settle = 0x1;

    // Entry n names title label n + 1 (Memorandum_Message_Title_01 for entry 0), as the game's table hashes them.
    private readonly MessageFilePositions files =
        new([MemorandumListFocus.Steam18330018, MemorandumEntryFocus.Steam18330018]);
    private readonly RecordingAnnouncer announcer = new();
    private readonly CursorEvents cursors = new();
    private readonly MemorandumBookIds? table = MemorandumBookIds.Parse(Table());
    private bool on = true;

    public MemorandumEntryFocusTests()
    {
        var screens = new MenuScreens(KnownScreens.All);
        screens.MenusRead(open: true);
        cursors.Observe(screens);
        var cleaner = new TextCleaner(TextCleanerRules.None);
        screens.Observe(new MemorandumListFocus(files, () => table, announcer, cleaner, () => true));
        screens.Observe(new MemorandumEntryFocus(files, () => table, announcer, cleaner, () => on));
        screens.Observe(new UnknownScreenFocus(announcer));
        files.Observe(new MessageFileCompiled("EN/message/system/Memorandum_Title.msg", 40, Messages(
            Enumerable.Range(1, 273).Select(k => ($"Memorandum_Message_Title_{k:00}", $"Made title {k}")))));
        // Entry 0 (title 01) has two pages, entry 1 (title 02) one, entry 9 (title 10) none; the rest filler.
        (string, string)[] pages =
        [
            ("Memorandum_Message_Page_01_01", "Page one."), ("Memorandum_Message_Page_02_01", "Only page."),
            ("Memorandum_Message_Page_01_02", "Page two."), ("Memorandum_Message_Page_100_01", "Another entry."),
        ];
        files.Observe(new MessageFileCompiled("EN/message/system/Memorandum_Text.msg", 70, Messages(
            pages.Concat(Enumerable.Range(0, 381 - pages.Length).Select(i => ($"Memorandum_Message_Page_9{i:000}_01",
                "Filler."))))));
    }

    private static string Messages(IEnumerable<(string Label, string Text)> messages) => string.Join("\n\n",
        messages.Select(message => $"@{message.Label}\n{{\n{message.Text}\n<WAIT>\n}}"));

    // The game's layout: magic, row count at +0x10, rows from +0x18 of an entry number and its label's MD5.
    private static byte[] Table(int count = 269)
    {
        var bytes = new byte[0x18 + (18 * count)];
        Encoding.ASCII.GetBytes("BOOKIDTABLEC").CopyTo(bytes, 0);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(0x10), (uint)count);
        for (var entry = 0; entry < count; entry++)
        {
            var row = bytes.AsSpan(0x18 + (18 * entry));
            BinaryPrimitives.WriteUInt16LittleEndian(row, (ushort)entry);
#pragma warning disable CA5351 // The game's own label hash, not a security use.
            MD5.HashData(Encoding.UTF8.GetBytes($"Memorandum_Message_Title_{entry + 1:00}")).CopyTo(row[2..]);
#pragma warning restore CA5351
        }
        return bytes;
    }

    private void Row(int index, int? entry, int count = 2) =>
        cursors.Handled(new CursorInput(0xa0, ClassRva: 0x100, Settle, Result: 1, Top: index, Row: 0, Flags: 0x66,
            MemorandumList.ScreenClass, Count: count, RowId: entry));

    // The entry screen at the page its choice shows (+0x3f8, 1 the first), null when unread.
    private void Open(int? page = 1) =>
        cursors.Handled(new CursorInput(0xb0, ClassRva: 0x100, Settle, Result: 1, Top: 0, Row: 0, Flags: 0x47,
            "GlossaryChoice@ope@ui@app", Count: 0, Shown: page));

    private IEnumerable<string> Said() => announcer.Said.Select(said => said.Text);

    // #1087 by-ear 2026-12-07 run 6: the whole entry as one line was cut by the next press; one page at a time.
    [Fact]
    public void OpeningATwoPageEntrySaysItsTitleThePageCountAndTheFirstPageOnly()
    {
        Row(index: 1, entry: 1);
        Row(index: 0, entry: 0);
        Open();

        Assert.Equal(
            ["Memorandum, Made title 2, 2 of 2", "Made title 1, 1 of 2", "Made title 1, page 1 of 2. Page one."],
            Said());
    }

    [Fact]
    public void TurningThePageSaysItsNumberAndTextAndTurningBackSaysTheFirstAgain()
    {
        Row(index: 0, entry: 0);
        Open();
        Open(page: 2);
        Open(page: 1);

        Assert.Equal(
            ["Made title 1, page 1 of 2. Page one.", "Page 2 of 2. Page two.", "Page 1 of 2. Page one."],
            Said().Skip(1));
        Assert.All(announcer.Said, said => Assert.True(said.Interrupt));
    }

    // An unread page is the first, as every entry opens there (GlossaryChoice's vf14 sets it to 1).
    [Fact]
    public void AnEntryWhosePageIsUnreadOpensAtItsFirstPage()
    {
        Row(index: 0, entry: 0);
        Open(page: null);

        Assert.Equal("Made title 1, page 1 of 2. Page one.", Said().Last());
    }

    // A page number past the entry's pages names no page and says nothing.
    [Fact]
    public void APageBeyondTheEntrysPagesSaysNothing()
    {
        Row(index: 0, entry: 0);
        Open();
        Open(page: 3);

        Assert.Equal("Made title 1, page 1 of 2. Page one.", Said().Last());
    }

    [Fact]
    public void AOnePageEntrySaysItsTitleAndThatPageWithNoPageCount()
    {
        Row(index: 0, entry: 1);
        Open();

        Assert.Equal("Made title 2. Only page.", Said().Last());
    }

    // An entry opened from a row with no number has no pages to turn.
    [Fact]
    public void APageTurnOnAnUnknownEntrySaysNothing()
    {
        Row(index: 1, entry: 0);
        Row(index: 0, entry: null);
        Open();
        Open(page: 2);

        Assert.Equal(["Memorandum, Made title 1, 2 of 2", "1 of 2"], Said());
    }

    [Fact]
    public void AnEntryWithNoPagesSaysItsTitle()
    {
        Row(index: 0, entry: 9);
        Open();

        Assert.Equal("Made title 10", Said().Last());
    }

    [Fact]
    public void AnEntryWhoseRowHadNoNumberSaysNothing()
    {
        Row(index: 1, entry: 0);
        Row(index: 0, entry: null);
        Open();

        Assert.Equal(["Memorandum, Made title 1, 2 of 2", "1 of 2"], Said());
    }

    // Each opening spends the list's entry: opening the entry screen again without a list move says nothing.
    [Fact]
    public void ASecondOpeningWithoutAListMoveSaysNothing()
    {
        Row(index: 0, entry: 1);
        Open();
        Open();

        Assert.Equal(["Memorandum, Made title 2, 1 of 2", "Made title 2. Only page."], Said());
    }

    [Fact]
    public void OffAnOpenedEntrySaysNothing()
    {
        on = false;
        Row(index: 0, entry: 0);
        Open();

        Assert.Equal(["Memorandum, Made title 1, 1 of 2"], Said());
    }

    [Fact]
    public void TheTextsFileIsTheBuildsMemorandumTexts() =>
        Assert.Equal(new MessageFileShape("message/system/Memorandum_Text.msg", 381), MemorandumEntryFocus.Steam18330018);
}
