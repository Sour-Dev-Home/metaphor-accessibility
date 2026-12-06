using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The System &gt; Story list (#1454): each row is said by the title at its position in the story titles'
/// file, then its position; the screen is known, so the unknown-screen fallback stays quiet. Hook events in,
/// announcements out; made-up labels and text only.</summary>
[Trait("Category", "Unit")]
public sealed class StoryListFocusTests
{
    private const int Settle = 0x1;
    private const string ScreenClass = "SystemStoryChoice@ope@ui@app";

    private readonly RecordingAnnouncer announcer = new();
    private readonly CursorEvents cursors = new();
    private readonly MessageFilePositions files = new([StoryListFocus.Steam18330018]);
    private bool on = true;

    public StoryListFocusTests()
    {
        var screens = new MenuScreens(KnownScreens.All);
        screens.MenusRead(open: true);
        cursors.Observe(screens);
        screens.Observe(new StoryListFocus(files, announcer, new TextCleaner(TextCleanerRules.None), () => on));
        screens.Observe(new UnknownScreenFocus(announcer));
    }

    // The titles' file as the game compiles it: one message per entry, in the story table's order.
    private static string Titles(int count) => string.Join("\n\n",
        Enumerable.Range(0, count).Select(i => $"@Made_Title_{i:00}\n{{\nMade title {i}\n<WAIT>\n}}"));

    private void Compile(int count = 46) =>
        files.Observe(new MessageFileCompiled("EN/message/system/System_Story_1.msg", 111, Titles(count)));

    private void Cursor(int top, int row, int count = 42, string screenClass = ScreenClass) =>
        cursors.Handled(new CursorInput(0xa0, ClassRva: 0x100, Settle, Result: 1, Top: top, Row: row, Flags: 0x46,
            screenClass, Count: count));

    private IEnumerable<string> Said() => announcer.Said.Select(said => said.Text);

    // The quick menu's list (#1702), as on 2026-12-05 run 3: two rows, opening on the second.
    [Fact]
    public void TheQuickMenusListSaysEachRowsTitleAndKeepsThePositions()
    {
        Compile();

        Cursor(top: 1, row: 0, count: 2, screenClass: "InstantStoryChoice@ope@ui@app");
        Cursor(top: 0, row: 0, count: 2, screenClass: "InstantStoryChoice@ope@ui@app");

        Assert.Equal(["Story, Made title 1, 2 of 2", "Made title 0, 1 of 2"], Said());
    }

    // The list opens on its last row, as the 2026-12-03 run's did (top 7, row 34 of 42).
    [Fact]
    public void EachRowIsSaidByTheTitleAtItsPosition()
    {
        Compile();

        Cursor(top: 7, row: 34);
        Cursor(top: 7, row: 33);
        Cursor(top: 0, row: 0);

        Assert.Equal(["Story, Made title 41, 42 of 42", "Made title 40, 41 of 42", "Made title 0, 1 of 42"], Said());
    }

    [Fact]
    public void ATitlesFileOfAnotherShapeLeavesThePositions()
    {
        Compile(count: 45);

        Cursor(top: 0, row: 0);

        Assert.Equal(["Story, 1 of 42"], Said());
    }

    [Fact]
    public void BeforeTheTitlesCompileTheRowsAreSaidByPosition()
    {
        Cursor(top: 0, row: 0);
        Cursor(top: 0, row: 1);

        Assert.Equal(["Story, 1 of 42", "2 of 42"], Said());
    }

    [Fact]
    public void OffTheListSaysPositionsOnly()
    {
        Compile();
        on = false;

        Cursor(top: 0, row: 0);
        Cursor(top: 0, row: 1);

        Assert.Equal(["Story, 1 of 42", "2 of 42"], Said());
    }
}
