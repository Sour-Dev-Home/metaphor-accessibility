using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;

namespace Metaphor.Features.Menus.Tests;

/// <summary>The Calendar's day grid (#193) is recognised by its owner's class and each cell the cursor settles on spoken
/// as its day of the month, the grid index plus 1, with the month's length when the game gives it
/// (docs/findings/calendar-screen-and-quest-list-rows.md). The weekday is the column (five, as heard). The shown month,
/// while tested, on entering and on its change (docs/findings/calendar-shown-month-static.md). The day's events after
/// its date, while tested (docs/findings/calendar-day-events-static.md); discounts are left out. Hook events in,
/// announcements out; made-up cursor data only.</summary>
[Trait("Category", "Unit")]
public sealed class CalendarFocusTests
{
    private const string CalendarClass = "CalendarChoice@ope@ui@app";
    private const long Grid = 0xc0;
    private const int Settle = 0x1;
    private const int Columns = 5;

    private readonly RecordingAnnouncer announcer = new();
    private readonly CursorEvents cursors = new();
    private bool sayMonth;
    private Func<int, int, IReadOnlyList<string>> dayEvents = (_, _) => [];

    public CalendarFocusTests()
    {
        var screens = new MenuScreens(KnownScreens.All);
        screens.MenusRead(open: true);
        cursors.Observe(screens);
        screens.Observe(new CalendarFocus(announcer)
        {
            SayMonth = () => sayMonth,
            DayEvents = (month, day) => dayEvents(month, day),
        });
        screens.Observe(new UnknownScreenFocus(announcer));
    }

    // A settled cursor on the grid at cell `index`, in rows of five, `count` cells in all, showing `month`.
    private void Cell(int index, int count = 30, string? screenClass = CalendarClass, int? month = null) =>
        cursors.Handled(new CursorInput(
            Grid, GridCursor.ClassRva, Settle, Result: 1, Top: index, Row: 0, Flags: 0x46, screenClass, count,
            Grid: GridCursor.Of(Columns, index % Columns, index / Columns, scroll: 0, page: 0, pageStride: 0),
            Month: month));

    private IEnumerable<string> Said() => announcer.Said.Select(said => said.Text);

    [Fact]
    public void EnteringTheCalendarSaysItsNameAndTheFocusedDay()
    {
        Cell(11);

        Assert.Equal(["Calendar, Waters Day, day 12 of 30"], Said());
        Assert.True(announcer.Said[0].Interrupt);
    }

    [Fact]
    public void MovingAcrossAWeekSaysTheNextDay()
    {
        Cell(11);
        Cell(12);
        Cell(13);
        Cell(12);

        Assert.Equal(
            ["Calendar, Waters Day, day 12 of 30", "Arbors Day, day 13 of 30", "Metals Day, day 14 of 30",
             "Arbors Day, day 13 of 30"], Said());
    }

    [Fact]
    public void MovingDownARowSaysTheDayFiveLater()
    {
        Cell(11);
        Cell(16);

        Assert.Equal(["Calendar, Waters Day, day 12 of 30", "Waters Day, day 17 of 30"], Said());
    }

    [Fact]
    public void TheMonthsLengthIsWhateverTheGameCounts()
    {
        Cell(30, count: 35);

        Assert.Equal(["Calendar, Flames Day, day 31 of 35"], Said());
    }

    [Fact]
    public void AnUnreadCountSaysTheDayAlone()
    {
        Cursor(count: null, index: 4);

        Assert.Equal(["Calendar, Idols Day, day 5"], Said());
    }

    [Fact]
    public void AnotherScreenIsLeftToItsOwnSpeech()
    {
        Cell(2, screenClass: "ShopChoice@ope@ui@app");

        Assert.Equal(["3 of 30"], Said());
    }

    [Fact]
    public void WithTheMonthOnEnteringSaysTheShownMonth()
    {
        sayMonth = true;

        Cell(11, month: 6);

        Assert.Equal(["Calendar, month 6, Waters Day, day 12 of 30"], Said());
    }

    [Fact]
    public void WithTheMonthOnAMonthChangeOnTheSameCellSaysTheNewMonth()
    {
        sayMonth = true;

        Cell(11, month: 6);
        Cell(11, month: 7);

        Assert.Equal(["Calendar, month 6, Waters Day, day 12 of 30", "Month 7, Waters Day, day 12 of 30"], Said());
        Assert.True(announcer.Said[1].Interrupt);
    }

    [Fact]
    public void WithTheMonthOnAMoveWithinTheMonthSaysTheDayAlone()
    {
        sayMonth = true;

        Cell(11, month: 6);
        Cell(12, month: 6);

        Assert.Equal(["Calendar, month 6, Waters Day, day 12 of 30", "Arbors Day, day 13 of 30"], Said());
    }

    [Fact]
    public void WithTheMonthOnReenteringSaysTheMonthAgain()
    {
        sayMonth = true;

        Cell(11, month: 6);
        Cell(2, screenClass: "ShopChoice@ope@ui@app");
        Cell(11, month: 6);

        Assert.Equal("Calendar, month 6, Waters Day, day 12 of 30", Said().Last());
    }

    [Fact]
    public void WithTheMonthOffTheMonthIsNotSaid()
    {
        Cell(11, month: 6);
        Cell(11, month: 7);

        Assert.Equal(["Calendar, Waters Day, day 12 of 30"], Said());
    }

    [Fact]
    public void AnUnreadMonthIsLeftOut()
    {
        sayMonth = true;

        Cell(11, month: null);

        Assert.Equal(["Calendar, Waters Day, day 12 of 30"], Said());
    }

    [Fact]
    public void ADaysEventsFollowItsDate()
    {
        dayEvents = (month, day) => (month, day) == (10, 27) ? ["Day of the Hero"] : [];

        Cell(26, month: 10);
        Cell(25, month: 10);
        Cell(26, month: 10);

        Assert.Equal(
            [
                "Calendar, Waters Day, day 27 of 30, Day of the Hero", "Flames Day, day 26 of 30",
                "Waters Day, day 27 of 30, Day of the Hero",
            ],
            Said());
    }

    [Fact]
    public void SeveralEventsAreSaidInOrderAfterTheMonth()
    {
        sayMonth = true;
        dayEvents = (_, _) => ["Hero's Eve", "Deadline to Procure Drakodios"];

        Cell(25, month: 10);

        Assert.Equal(
            ["Calendar, month 10, Flames Day, day 26 of 30, Hero's Eve, Deadline to Procure Drakodios"], Said());
    }

    [Fact]
    public void WithTheMonthUnreadNoEventsAreAsked()
    {
        dayEvents = (_, _) => throw new InvalidOperationException("asked without a month");

        Cell(26, month: null);

        Assert.Equal(["Calendar, Waters Day, day 27 of 30"], Said());
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(12, 12)]
    [InlineData(0, null)]
    [InlineData(13, null)]
    [InlineData(null, null)]
    public void OnlyOneToTwelveReadsAsAMonth(int? raw, int? month) => Assert.Equal(month, CalendarMonth.Of(raw));

    private void Cursor(int? count, int index) =>
        cursors.Handled(new CursorInput(
            Grid, GridCursor.ClassRva, Settle, Result: 1, Top: index, Row: 0, Flags: 0x46, CalendarClass, count,
            Grid: GridCursor.Of(Columns, index % Columns, index / Columns, scroll: 0, page: 0, pageStride: 0)));
}
