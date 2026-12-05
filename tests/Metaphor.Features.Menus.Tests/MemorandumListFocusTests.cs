using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The Memorandum list (#1087): each row is said by the title at its entry number's position in the titles'
/// file, then its position; the screen is known, so the unknown-screen fallback stays quiet. The cursor records follow
/// the 2026-12-05 session's (count 2, opening on row 2). Hook events in, announcements out; made-up text only.</summary>
[Trait("Category", "Unit")]
public sealed class MemorandumListFocusTests
{
    private const int Settle = 0x1;

    private readonly RecordingAnnouncer announcer = new();
    private readonly CursorEvents cursors = new();
    private readonly MessageFilePositions files = new([MemorandumListFocus.Steam18330018]);
    private bool on = true;

    public MemorandumListFocusTests()
    {
        var screens = new MenuScreens(KnownScreens.All);
        screens.MenusRead(open: true);
        cursors.Observe(screens);
        screens.Observe(new MemorandumListFocus(files, announcer, new TextCleaner(TextCleanerRules.None), () => on));
        screens.Observe(new UnknownScreenFocus(announcer));
    }

    private static string Titles(int count) => string.Join("\n\n",
        Enumerable.Range(0, count).Select(i => $"@Made_Title_{i:000}\n{{\nMade title {i}\n<WAIT>\n}}"));

    private void Compile(int count = 273) =>
        files.Observe(new MessageFileCompiled("EN/message/system/Memorandum_Title.msg", 40, Titles(count)));

    private void Cursor(int index, int? entry, int count = 2) =>
        cursors.Handled(new CursorInput(0xa0, ClassRva: 0x100, Settle, Result: 1, Top: index, Row: 0, Flags: 0x66,
            MemorandumList.ScreenClass, Count: count, RowId: entry));

    private IEnumerable<string> Said() => announcer.Said.Select(said => said.Text);

    [Fact]
    public void EachRowIsSaidByItsEntrysTitle()
    {
        Compile();

        Cursor(index: 1, entry: 7);
        Cursor(index: 0, entry: 2);

        Assert.Equal(["Memorandum, Made title 7, 2 of 2", "Made title 2, 1 of 2"], Said());
    }

    [Fact]
    public void ARowWithNoEntryNumberOrOnePastTheFileIsSaidByPosition()
    {
        Compile();

        Cursor(index: 0, entry: null);
        Cursor(index: 1, entry: 273);

        Assert.Equal(["Memorandum, 1 of 2", "2 of 2"], Said());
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

        Assert.Equal(["Memorandum, Made title 2, 1 of 2", "Made title 40, 1 of 1"], Said());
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
