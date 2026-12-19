using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The Followers list (#199): a row is named by the n-th follower name its view fetched (flags 8) and the
/// archetype fetched right after it (flags 6) (docs/findings/follower-and-archetype-tree-screen-classes-static.md).
/// Hook events in, announcements out; made-up file text and serials only.</summary>
[Trait("Category", "Unit")]
public sealed class FollowerFocusTests
{
    private const string ListClass = "CooperationMenuChoice@ope@ui@app";
    private const string DetailClass = "CooperationDetailChoice@ope@ui@app";
    private const int Settle = 0x1;
    private const int ArchetypeFirst = 40;

    private static readonly string[] Names =
        ["Ann", "Bo", "Cy", "Di", "Ed", "Fay", "Gus", "Hal", "Ivy", "Jo", "Kit", "Lu", "Max", "Ned"];

    // The game's name labels, which give each follower's ID (1, 2 and 7), then made-up ones that give none; the text
    // beside them is made up.
    private static readonly string[] Labels =
    [
        "CharaName_PC11_Gallica", "CharaName_PC02_Stroll", "CharaName_PC06_Eupha",
        .. Enumerable.Range(3, 11).Select(at => $"Test_Name_{at:00}"),
    ];
    private static readonly string[] Archetypes = ["Seeker", "Mage", "Knight"];

    private readonly RecordingAnnouncer announcer = new();
    private readonly MessageEvents messages = new();
    private readonly CursorEvents cursors;
    private readonly Dictionary<int, int> ranks = [];
    private bool on = true;
    private bool whereOn = true;
    private long now = 50_000;
    private readonly KnownWhere where = new();
    private readonly FollowerFocus details;

    public FollowerFocusTests()
    {
        cursors = new CursorEvents(() => now);
        var serials = new MessageSerials([
            new SerialRange(MessageSerials.CharacterNames, 0, Names.Length),
            new SerialRange(MessageSerials.ArchetypeNames, ArchetypeFirst, Archetypes.Length),
        ]);
        var screens = new MenuScreens(KnownScreens.All);
        screens.MenusRead(open: true);
        var focus = new FollowerFocus(serials, announcer, new TextCleaner(TextCleanerRules.None), () => on)
        {
            Ranks = new KnownRanks(ranks),
            WhereNow = () => where,
            WhereNowOn = () => whereOn,
        };
        details = focus;
        // The focus hears each cursor input before the screens turn it into a screen event, as MenusModule wires it.
        cursors.Observe(focus);
        cursors.Observe(screens);
        screens.Observe(focus);
        screens.Observe(new FollowerDetailFocus(focus.Focused, announcer));
        screens.Observe(new UnknownScreenFocus(announcer));
        messages.ObserveFiles(serials);
        messages.ObserveSerials(focus);
        messages.Compiled(new MessageFileCompiled("EN/message/CharaName.msg", 1,
            string.Join("\n\n", Names.Select((text, at) => Entry(Labels[at], text)))));
        messages.Compiled(new MessageFileCompiled("EN/message/ATCategoryName.msg", 30,
            string.Join("\n\n", Archetypes.Select((text, at) => Entry($"ATCategoryName_{at:00}", text)))));
    }

    private static string Entry(string label, string text) => $"//--------\n@{label}\n{{\n{text}\n<WAIT>\n}}";

    // The list's view as the 2026-11-21 log fetched it: each follower's name, then its archetype.
    private void ListView()
    {
        foreach (var (name, archetype) in new[] { (2, ArchetypeFirst + 1), (0, ArchetypeFirst + 2), (1, ArchetypeFirst) })
        {
            messages.Resolved(new SerialResolved(name, FollowerFocus.NameFlags));
            messages.Resolved(new SerialResolved(archetype, FollowerFocus.ArchetypeFlags));
        }
    }

    private void Cursor(int index, int command = Settle)
    {
        cursors.Handled(new CursorInput(0xa0, ClassRva: 0x100, command, Result: 1, Top: index, Row: 0, Flags: 0x66,
            ListClass, Count: 3));
        now += 10;
    }

    private IEnumerable<string> Said() => announcer.Said.Select(said => said.Text);

    [Fact]
    public void ARowSaysItsFollowerAndArchetype()
    {
        ListView();
        Cursor(0);
        Cursor(1, command: 0x14);
        Cursor(1);

        Assert.Equal(["Cy, Mage, 1 of 3", "Ann, Knight, 2 of 3"], Said());
    }

    // #199, 2026-12-04: the view fetched every row at the opening, then scrolled with no refetch; the focus sat on the view's
    // last line (Top 1) while the view's first row (Row) grew, and every row said the last row of the first page.
    [Fact]
    public void AScrolledListNamesEachRowByItsOwnPlace()
    {
        ListView();
        Cursor(0);
        Cursor(1);
        ScrolledCursor(top: 1, row: 1, command: 0x14);
        ScrolledCursor(top: 1, row: 1);

        Assert.Equal(["Cy, Mage, 1 of 3", "Ann, Knight, 2 of 3", "Bo, Seeker, 3 of 3"], Said());
    }

    [Fact]
    public void ARowPastTheFetchedNamesSaysItsPositionOnly()
    {
        ListView();
        Cursor(0);
        ScrolledCursor(top: 1, row: 2);

        Assert.Equal(["Cy, Mage, 1 of 3", "4"], Said());
    }

    // #199, by ear 2026-12-04: on the move to row 7, which scrolled the view (Top 5, Row 1), the list fetched every name
    // from row 0, and that was taken as starting at row 1, so row 7 said row 6's follower. Rows 4 to 6 fetched nothing in
    // that log, which leaves out a repeat within 2 seconds: here they stand for a move with no draw.
    [Fact]
    public void AWholeListFetchAfterAScrollStartsAtTheFirstRow()
    {
        WholeList();
        LongCursor(top: 0, row: 0);
        foreach (var (top, row, fetches) in new[] { (1, 0, true), (2, 0, true), (3, 0, false), (4, 0, false),
            (5, 0, false), (5, 1, true) })
        {
            LongCursor(top, row, command: 0x14);
            if (fetches)
            {
                WholeList();
            }
            LongCursor(top, row);
        }

        Assert.Equal(Enumerable.Range(0, 7).Select(at => $"{Names[at]}, {Archetypes[at % 3]}, {at + 1} of 14"), Said());
    }

    // #1972, 2026-12-15 by ear in chapter 1: 14 rows, followers met on rows 1, 2 and 14 only; each of the others fetched
    // serial 9276 as its name and as its archetype, so row 14's name was said on row 3.
    [Fact]
    public void FollowersNotMetKeepEachNameOnItsOwnRow()
    {
        Draw(MetOnRows1And2And14);
        LongCursor(top: 0, row: 0);
        foreach (var (top, row) in new[] { (1, 0), (2, 0), (5, 8) })
        {
            LongCursor(top, row, command: 0x14);
            Draw(MetOnRows1And2And14);
            LongCursor(top, row);
        }

        Assert.Equal(["Ann, Seeker, 1 of 14", "Bo, Mage, 2 of 14", "Not met yet, 3 of 14", "Cy, Knight, 14 of 14"],
            Said());
    }

    // #1972: the list came back with the cursor on row 11 (Top 2, Row 8).
    [Fact]
    public void AListReopenedOnAnotherRowNamesItsRows()
    {
        Draw(MetOnRows1And2And14);
        LongCursor(top: 2, row: 8);
        LongCursor(top: 5, row: 8, command: 0x14);
        LongCursor(top: 5, row: 8);

        Assert.Equal(["Not met yet, 11 of 14", "Cy, Knight, 14 of 14"], Said());
    }

    [Fact]
    public void FollowersMetBetweenOnesNotMetAreOnTheirOwnRows()
    {
        int?[] drawn = [null, 0, null, null, 1, .. new int?[8], 2];
        Draw(drawn);
        for (var at = 0; at < 6; at++)
        {
            LongCursor(top: at, row: 0);
        }

        Assert.Equal(["Not met yet, 1 of 14", "Ann, Seeker, 2 of 14", "Not met yet, 3 of 14", "Not met yet, 4 of 14",
            "Bo, Mage, 5 of 14", "Not met yet, 6 of 14"], Said());
    }

    // The list can be drawn twice before its cursor settles, and a follower's detail fetches that follower's name with no
    // cursor input after it (docs/findings/followers-list-draws-every-row-and-unmet-rows-static.md).
    [Fact]
    public void OnlyTheLastDrawBeforeTheCursorCounts()
    {
        Draw([1]);
        Draw(MetOnRows1And2And14);
        Draw(MetOnRows1And2And14);
        LongCursor(top: 0, row: 0);
        LongCursor(top: 2, row: 0);
        LongCursor(top: 5, row: 8);

        Assert.Equal(["Ann, Seeker, 1 of 14", "Not met yet, 3 of 14", "Cy, Knight, 14 of 14"], Said());
    }

    [Fact]
    public void FetchesShortOfAWholeDrawLeaveTheRowsAsTheyWere()
    {
        Draw(MetOnRows1And2And14);
        LongCursor(top: 0, row: 0);
        Draw([2]);
        LongCursor(top: 1, row: 0);

        Assert.Equal(["Ann, Seeker, 1 of 14", "Bo, Mage, 2 of 14"], Said());
    }

    [Fact]
    public void ANewListWithNoWholeDrawKeepsNoNamesOfTheLast()
    {
        Draw(MetOnRows1And2And14);
        LongCursor(top: 0, row: 0);
        LongCursor(top: 1, row: 0, manager: 0xb1);

        Assert.Equal(["Ann, Seeker, 1 of 14", "2 of 14"], Said());
    }

    [Fact]
    public void TheDetailScreenFollowsTheRowPastFollowersNotMet()
    {
        Draw(MetOnRows1And2And14);
        LongCursor(top: 5, row: 8);
        Detail();
        Draw(MetOnRows1And2And14);
        LongCursor(top: 2, row: 0);
        Detail(manager: 0xc1);

        Assert.Equal(["Cy, Knight, 14 of 14", "Follower details, Cy, Knight", "Not met yet, 3 of 14",
            "Follower details, Not met yet"], Said());
    }

    [Fact]
    public void OffARowNotMetSaysItsPositionOnly()
    {
        on = false;
        Draw(MetOnRows1And2And14);
        LongCursor(top: 2, row: 0);

        Assert.Equal(["3 of 14"], Said());
    }

    private static readonly int?[] MetOnRows1And2And14 = [0, 1, .. new int?[11], 2];

    // One draw of the list: each row's name (null for a follower not met) and its archetype.
    private void Draw(int?[] followers)
    {
        foreach (var at in followers)
        {
            messages.Resolved(new SerialResolved(at ?? FollowerFocus.NotMetSerial, FollowerFocus.NameFlags));
            messages.Resolved(new SerialResolved(at is { } met ? ArchetypeFirst + met : FollowerFocus.NotMetSerial,
                FollowerFocus.ArchetypeFlags));
        }
    }

    private void WholeList()
    {
        for (var at = 0; at < Names.Length; at++)
        {
            messages.Resolved(new SerialResolved(at, FollowerFocus.NameFlags));
            messages.Resolved(new SerialResolved(ArchetypeFirst + (at % 3), FollowerFocus.ArchetypeFlags));
        }
    }

    private void LongCursor(int top, int row, int command = Settle, long manager = 0xb0)
    {
        cursors.Handled(new CursorInput(manager, ClassRva: 0x100, command, Result: 1, Top: top, Row: row, Flags: 0x66,
            ListClass, Count: Names.Length));
        now += 10;
    }

    private void ScrolledCursor(int top, int row, int command = Settle)
    {
        cursors.Handled(new CursorInput(0xa0, ClassRva: 0x100, command, Result: 1, Top: top, Row: row, Flags: 0x66,
            ListClass, Count: 3));
        now += 10;
    }

    [Fact]
    public void OffTheListSaysPositionsOnly()
    {
        on = false;
        ListView();
        Cursor(0);

        Assert.Equal(["1 of 3"], Said());
    }

    // The 2026-12-03 evening session: Gallica (follower 1) at rank 8, Eupha (follower 7) at rank 6.
    [Fact]
    public void ARowSaysItsFollowersRankAfterTheName()
    {
        ranks[1] = 8;
        ranks[7] = 6;
        ListView();
        Cursor(0);
        Cursor(1, command: 0x14);
        Cursor(1);

        Assert.Equal(["Cy, Mage, rank 6, 1 of 3", "Ann, Knight, rank 8, 2 of 3"], Said());
    }

    [Fact]
    public void ARankOfZeroOrUnreadIsLeftOut()
    {
        ranks[7] = 0;
        ListView();
        Cursor(0);
        Cursor(1, command: 0x14);
        Cursor(1);

        Assert.Equal(["Cy, Mage, 1 of 3", "Ann, Knight, 2 of 3"], Said());
    }

    [Fact]
    public void OffTheListSaysNoRank()
    {
        on = false;
        ranks[7] = 6;
        ListView();
        Cursor(0);

        Assert.Equal(["1 of 3"], Said());
    }

    // #1917: CooperationDetailChoice gives its cursor no rows; opened from the list, it says the focused follower.
    [Fact]
    public void TheDetailScreenSaysTheListsFocusedFollower()
    {
        ranks[1] = 8;
        ListView();
        Cursor(0);
        Cursor(1, command: 0x14);
        Cursor(1);
        Detail();

        Assert.Equal("Follower details, Ann, Knight, rank 8", Said().Last());
    }

    [Fact]
    public void TheDetailScreenNamesTheFollowerWithTheListsNamesOff()
    {
        on = false;
        ListView();
        Cursor(0);
        Detail();

        Assert.Equal(["1 of 3", "Follower details, Cy, Mage"], Said());
    }

    [Fact]
    public void TheDetailScreenWithNoKnownFollowerSaysItsNameAlone()
    {
        Detail();

        Assert.Equal(["Follower details"], Said());
    }

    private void Detail(long manager = 0xc0)
    {
        cursors.Handled(new CursorInput(manager, ClassRva: 0x100, Settle, Result: 1, Top: 0, Row: 0, Flags: 0x66,
            DetailClass, Count: 0));
        now += 10;
    }

    private static ScreenEvent Focus(int index) =>
        new(ScreenChange.FocusMoved, FollowerFocus.List, FollowerFocus.List.ScreenClass, index, 3);

    // #2246: the details key says where the focused row's follower is, by the ID its name label gives.
    [Fact]
    public void TheDetailsKeySaysWhereTheFocusedFollowerIsNow()
    {
        where.Lines[7] = "In Town now, unconfirmed.";
        ListView();
        Cursor(0);

        Assert.Equal("In Town now, unconfirmed.", details.Details(Focus(0)));
        Assert.Null(details.Details(Focus(1)));
        Assert.Equal(1, where.Warmed);
    }

    [Fact]
    public void TheDetailsKeySaysNothingOfWhereWithItOffOrForAFollowerWithNoId()
    {
        where.Lines[7] = "In Town now, unconfirmed.";
        ListView();
        Cursor(0);
        whereOn = false;

        Assert.Null(details.Details(Focus(0)));

        whereOn = true;
        on = false;

        Assert.Null(details.Details(Focus(0)));
    }

    private sealed class KnownWhere : IPeopleWhereNow
    {
        public Dictionary<int, string> Lines { get; } = [];

        public int Warmed { get; private set; }

        public string? Follower(int follower) => Lines.TryGetValue(follower, out var line) ? line : null;

        public string? QuestGiver(int quest) => null;

        public void Warm() => Warmed++;
    }

    private sealed class KnownRanks(Dictionary<int, int> ranks) : IFollowerRanks
    {
        public int? RankOf(int follower) => ranks.TryGetValue(follower, out var rank) ? rank : null;
    }
}
