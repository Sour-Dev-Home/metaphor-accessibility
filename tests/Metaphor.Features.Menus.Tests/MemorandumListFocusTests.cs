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
    private bool sayTabs;

    // Every tab shown, as late in the game (bit n for category n).
    private const int AllTabs = 0b11111;

    public MemorandumListFocusTests()
    {
        var screens = new MenuScreens(KnownScreens.All);
        screens.MenusRead(open: true);
        cursors.Observe(screens);
        screens.Observe(new MemorandumListFocus(
            files, () => table, announcer, new TextCleaner(TextCleanerRules.None), () => on)
        {
            TabNames = TabNames(),
            SayTabs = () => sayTabs,
        });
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

    // The tabs' names, as the game's system messages label them; made-up text.
    private static MessageLibrary TabNames()
    {
        var names = new MessageLibrary();
        string[] made = ["Made nature", "Made magic", "Made history", "Made people", "Made culture"];
        names.Compiled(string.Join("\n\n", made.Select((name, i) => $"@{MemorandumTabs.Label(i)}\n{{\n{name}\n}}")));
        return names;
    }

    private void TabCursor(int index, int entry, int count, int? tabs) =>
        cursors.Handled(new CursorInput(0xa0, ClassRva: 0x100, Settle, Result: 1, Top: index, Row: 0, Flags: 0x66,
            MemorandumList.ScreenClass, Count: count, RowId: entry, TabMask: tabs));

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

    // The by-ear run of 2026-12-06 (run 4), late game, five tabs: opened on History row 12, back twice to Nature, then
    // forward through every tab and round to Nature again; each switch put the cursor on row 1 with a new count.
    [Fact]
    public void LateGameTabSwitchesSayEachTabAndItsPlaceOfFiveThenTheRow()
    {
        Compile();
        sayTabs = true;

        TabCursor(index: 11, entry: 92, count: 53, AllTabs);
        TabCursor(index: 0, entry: 0, count: 40, AllTabs);
        TabCursor(index: 0, entry: 46, count: 32, AllTabs);
        TabCursor(index: 0, entry: 0, count: 40, AllTabs);
        TabCursor(index: 0, entry: 81, count: 53, AllTabs);
        TabCursor(index: 0, entry: 136, count: 89, AllTabs);
        TabCursor(index: 0, entry: 241, count: 24, AllTabs);
        TabCursor(index: 0, entry: 46, count: 32, AllTabs);

        Assert.Equal(
            [
                "Memorandum, Made history, 3 of 5, Made title 93, 12 of 53", "Made magic, 2 of 5, Made title 1, 1 of 40",
                "Made nature, 1 of 5, Made title 47, 1 of 32", "Made magic, 2 of 5, Made title 1, 1 of 40",
                "Made history, 3 of 5, Made title 82, 1 of 53", "Made people, 4 of 5, Made title 8, 1 of 89",
                "Made culture, 5 of 5, Made title 242, 1 of 24", "Made nature, 1 of 5, Made title 47, 1 of 32",
            ],
            Said());
    }

    // Early on the list shows fewer tabs: here Nature and History, so History is the second of two, and it wraps.
    [Fact]
    public void EarlyGameTabSwitchesPlaceTheTabAmongTheTabsShown()
    {
        Compile();
        sayTabs = true;
        const int natureAndHistory = 0b00101;

        TabCursor(index: 0, entry: 46, count: 3, natureAndHistory);
        TabCursor(index: 0, entry: 81, count: 2, natureAndHistory);
        TabCursor(index: 0, entry: 47, count: 3, natureAndHistory);

        Assert.Equal(
            [
                "Memorandum, Made nature, 1 of 2, Made title 47, 1 of 3", "Made history, 2 of 2, Made title 82, 1 of 2",
                "Made nature, 1 of 2, Made title 48, 1 of 3",
            ],
            Said());
    }

    // A move along a tab, or a new count on the same tab, is no tab switch.
    [Fact]
    public void ARowOrCountChangeOnTheSameTabSaysNoTab()
    {
        Compile();
        sayTabs = true;

        TabCursor(index: 0, entry: 46, count: 32, AllTabs);
        TabCursor(index: 1, entry: 47, count: 32, AllTabs);
        TabCursor(index: 0, entry: 46, count: 31, AllTabs);

        Assert.Equal(
            ["Memorandum, Made nature, 1 of 5, Made title 47, 1 of 32", "Made title 48, 2 of 32", "Made title 47, 1 of 31"],
            Said());
    }

    // A switch to a tab whose row can't be placed says no tab, and the switch back names the first tab again.
    [Fact]
    public void AfterAnUnplacedRowTheTabIsNamedAgain()
    {
        Compile();
        sayTabs = true;

        TabCursor(index: 0, entry: 46, count: 32, AllTabs);
        TabCursor(index: 0, entry: 300, count: 1, AllTabs);
        TabCursor(index: 0, entry: 46, count: 32, AllTabs);

        Assert.Equal(
            [
                "Memorandum, Made nature, 1 of 5, Made title 47, 1 of 32", "1 of 1",
                "Made nature, 1 of 5, Made title 47, 1 of 32",
            ],
            Said());
    }

    // The tabs unread, the tab is named without a place; tabs off, none.
    [Fact]
    public void UnreadTabsNameTheTabAloneAndTabsOffSayNone()
    {
        Compile();
        sayTabs = true;

        TabCursor(index: 0, entry: 46, count: 32, tabs: null);
        sayTabs = false;
        TabCursor(index: 0, entry: 0, count: 40, AllTabs);

        Assert.Equal(["Memorandum, Made nature, Made title 47, 1 of 32", "Made title 1, 1 of 40"], Said());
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
