using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The Memorandum list (#1087): each row is said by the title its entry number names through the game's entry
/// table, then its position; the screen is known, so the unknown-screen fallback stays quiet. The three heard rows are
/// the by-ear session of 2026-12-05 (run 2), by entry number and label: History rows 17 (entry 98) and 13 (entry 94),
/// People row 1 (entry 136), whose titles sit at positions 206, 103 and 8 of the titles' file; read by position, each
/// said another entry's title. Hook events in, announcements out; made-up text only.</summary>
[Trait("Category", "Unit")]
public sealed class MemorandumListFocusTests
{
    private const int Settle = 0x1;

    // Where the build's titles' file keeps the three heard titles, by label.
    private static readonly Dictionary<int, string> HeardPositions = new()
    {
        [206] = "Memorandum_Message_Title_269",
        [103] = "Memorandum_Message_Title_120",
        [8] = "Memorandum_Message_Title_09",
    };

    private readonly RecordingAnnouncer announcer = new();
    private readonly CursorEvents cursors = new();
    private readonly MessageFilePositions files = new([MemorandumListFocus.Steam18330018]);
    private MemorandumBookIds? table = MemorandumBookIds.Parse(Table());
    private bool on = true;

    public MemorandumListFocusTests()
    {
        var screens = new MenuScreens(KnownScreens.All);
        screens.MenusRead(open: true);
        cursors.Observe(screens);
        screens.Observe(new MemorandumListFocus(
            files, () => table, announcer, new TextCleaner(TextCleanerRules.None), () => on));
        screens.Observe(new UnknownScreenFocus(announcer));
    }

    private static string Label(int position) =>
        HeardPositions.GetValueOrDefault(position, $"Memorandum_Message_Title_{position + 400}");

    // Entry n names the label at position n + 1, but for the three heard entries; each label is named once, as in the
    // game's table.
    private static string EntryLabel(int entry) => entry switch
    {
        98 => "Memorandum_Message_Title_269",
        94 => "Memorandum_Message_Title_120",
        136 => "Memorandum_Message_Title_09",
        _ when HeardPositions.ContainsKey(entry + 1) => $"Memorandum_Message_Title_Unused_{entry}",
        _ => Label(entry + 1),
    };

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
            MD5.HashData(Encoding.UTF8.GetBytes(EntryLabel(entry))).CopyTo(row[2..]);
#pragma warning restore CA5351
        }
        return bytes;
    }

    private static string Titles(int count) => string.Join("\n\n",
        Enumerable.Range(0, count).Select(i => $"@{Label(i)}\n{{\nMade title {i}\n<WAIT>\n}}"));

    private void Compile(int count = 273) =>
        files.Observe(new MessageFileCompiled("EN/message/system/Memorandum_Title.msg", 40, Titles(count)));

    private void Cursor(int index, int? entry, int count = 2) =>
        cursors.Handled(new CursorInput(0xa0, ClassRva: 0x100, Settle, Result: 1, Top: index, Row: 0, Flags: 0x66,
            MemorandumList.ScreenClass, Count: count, RowId: entry));

    private IEnumerable<string> Said() => announcer.Said.Select(said => said.Text);

    [Fact]
    public void EachHeardRowIsSaidByTheTitleItsEntryNames()
    {
        Compile();

        Cursor(index: 16, entry: 98, count: 53);
        Cursor(index: 12, entry: 94, count: 53);
        Cursor(index: 0, entry: 136, count: 89);

        Assert.Equal(
            ["Memorandum, Made title 206, 17 of 53", "Made title 103, 13 of 53", "Made title 8, 1 of 89"], Said());
    }

    [Fact]
    public void EachRowIsSaidByItsEntrysTitle()
    {
        Compile();

        Cursor(index: 1, entry: 6);
        Cursor(index: 0, entry: 2);

        Assert.Equal(["Memorandum, Made title 7, 2 of 2", "Made title 3, 1 of 2"], Said());
    }

    [Fact]
    public void ARowWithNoEntryNumberOrOnePastTheTableIsSaidByPosition()
    {
        Compile();

        Cursor(index: 0, entry: null);
        Cursor(index: 1, entry: 269);

        Assert.Equal(["Memorandum, 1 of 2", "2 of 2"], Said());
    }

    [Fact]
    public void BeforeTheEntryTableLoadsTheRowsAreSaidByPosition()
    {
        Compile();
        table = null;

        Cursor(index: 0, entry: 98);

        Assert.Equal(["Memorandum, 1 of 2"], Said());
    }

    [Fact]
    public void ATitlesFileOfAnotherShapeLeavesThePositions()
    {
        Compile(count: 272);

        Cursor(index: 0, entry: 2);

        Assert.Equal(["Memorandum, 1 of 2"], Said());
    }

    [Fact]
    public void BeforeTheTitlesCompileTheRowsAreSaidByPosition()
    {
        Cursor(index: 0, entry: 2);

        Assert.Equal(["Memorandum, 1 of 2"], Said());
    }

    // A tab change rewrites the list: the cursor goes to row 1 with a new count and entry number.
    [Fact]
    public void ATabChangeSaysTheNewTabsFirstEntry()
    {
        Compile();

        Cursor(index: 0, entry: 2);
        Cursor(index: 0, entry: 40, count: 1);

        Assert.Equal(["Memorandum, Made title 3, 1 of 2", "Made title 41, 1 of 1"], Said());
    }

    [Fact]
    public void TheTitlesFileIsTheBuildsMemorandumTitles() =>
        Assert.Equal(new MessageFileShape("message/system/Memorandum_Title.msg", 273), MemorandumListFocus.Steam18330018);

    [Fact]
    public void OffTheListSaysPositionsOnly()
    {
        Compile();
        on = false;

        Cursor(index: 1, entry: 7);
        Cursor(index: 0, entry: 2);

        Assert.Equal(["Memorandum, 2 of 2", "1 of 2"], Said());
    }
}
