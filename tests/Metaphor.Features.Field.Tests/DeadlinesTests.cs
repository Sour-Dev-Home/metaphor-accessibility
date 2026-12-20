using Metaphor.Core;

namespace Metaphor.Features.Field.Tests;

/// <summary>The story deadline's countdown (#192): the calendar's <c>set_day_limit</c> slots
/// (<c>data/calendar/schedule.json</c>), counted from the live date while flag <c>0x1163</c> is off.</summary>
[Trait("Category", "Unit")]
public sealed class DeadlinesTests
{
    // Time-of-day indexes, in the engine's slot order (yoake, asa, gozen, hiru, ...).
    private const int Yoake = 0;
    private const int Asa = 1;
    private const int Hiru = 3;

    private static readonly Deadlines Shipped = Deadlines.Shipped(problem => Assert.Fail(problem));

    // Day 0 is month 6, day 1; every month before the last has 30 days.
    private static GameDate On(int month, int day, int time)
    {
        var count = (month - 6) * 30 + day - 1;
        return GameDate.From(count, count % 5, time)!;
    }

    private static Func<int, bool?> NoDeadlineFlag(bool? on) =>
        flag => flag == Deadlines.NoDeadlineFlag ? on : false;

    [Fact]
    public void TheShippedCalendarHoldsTheSevenDeadlines()
    {
        Assert.Equal(
            [
                new DeadlineStart(11, Yoake, 10), // 06-12, chapter 2's dungeon
                new DeadlineStart(28, Hiru, 3), // 06-29
                new DeadlineStart(34, Yoake, 12), // 07-05
                new DeadlineStart(52, Yoake, 20), // 07-23
                new DeadlineStart(78, Yoake, 17), // 08-19
                new DeadlineStart(102, Yoake, 10), // 09-13
                new DeadlineStart(115, Yoake, 30), // 09-26
            ],
            Shipped.Starts);
    }

    [Fact]
    public void TheDaysLeftCountFromTheDayTheDeadlineWasSet()
    {
        var off = NoDeadlineFlag(false);

        Assert.Equal(10, Shipped.DaysLeft(On(6, 12, Asa), off));
        Assert.Equal(7, Shipped.DaysLeft(On(6, 15, Hiru), off));
        Assert.Equal(1, Shipped.DaysLeft(On(6, 21, Asa), off));
        Assert.Equal(30, Shipped.DaysLeft(On(9, 26, Asa), off));
        // 09-26 plus 30 is 10-26 (docs/findings/chapter10-story-steps-static.md).
        Assert.Equal(1, Shipped.DaysLeft(On(10, 25, Asa), off));
    }

    [Fact]
    public void ADeadlineSetLaterInTheDayCountsOnlyFromItsSlot()
    {
        var off = NoDeadlineFlag(false);

        // 06-29 asa: the 06-12 deadline ended on 06-22, and 06-29's is set at hiru.
        Assert.Null(Shipped.DaysLeft(On(6, 29, Asa), off));
        Assert.Equal(3, Shipped.DaysLeft(On(6, 29, Hiru), off));
    }

    [Fact]
    public void NothingIsCountedBeforeTheFirstDeadline()
    {
        Assert.Null(Shipped.DaysLeft(On(6, 11, Hiru), NoDeadlineFlag(false)));
    }

    [Fact]
    public void NothingIsCountedWhileTheNoDeadlineFlagIsOnOrUnreadable()
    {
        Assert.Null(Shipped.DaysLeft(On(6, 15, Asa), NoDeadlineFlag(true)));
        Assert.Null(Shipped.DaysLeft(On(6, 15, Asa), NoDeadlineFlag(null)));
        Assert.Null(Shipped.DaysLeft(On(6, 15, Asa), _ => throw new InvalidOperationException("unreadable")));
    }

    [Theory]
    [InlineData(8, "8 days left")]
    [InlineData(1, "1 day left")]
    [InlineData(0, "Deadline today")]
    public void TheCountdownIsSaidInWords(int days, string said)
    {
        Assert.Equal(said, Deadlines.Spoken(days));
    }

    [Fact]
    public void TheCountdownIsSaidOnlyWhileItsSettingIsOn()
    {
        var on = false;
        var countdown = Deadlines.Countdown(() => on, () => Shipped, NoDeadlineFlag(false));

        Assert.Null(countdown(On(6, 14, Asa)));
        on = true;
        Assert.Equal("8 days left", countdown(On(6, 14, Asa)));
    }

    // The game's own counter 3, when read, gives the number; the flag still says whether a deadline runs.
    [Fact]
    public void TheGamesCounterIsUsedWhenItIsRead()
    {
        var off = NoDeadlineFlag(false);

        Assert.Equal(new DaysLeftCount(7, DaysLeftSource.Counter), Shipped.Count(On(6, 14, Asa), off, counter: 7));
        Assert.Null(Shipped.Count(On(7, 1, 6), NoDeadlineFlag(true), counter: 1));
    }

    // 0 is init_everyday's "NO limit!": a new game reads flag 0x1163 off before 06-11, and says no countdown.
    [Fact]
    public void ACounterOfZeroIsNoDeadline()
    {
        var off = NoDeadlineFlag(false);

        Assert.Null(Shipped.Count(On(6, 5, Hiru), off, counter: 0));
        Assert.Null(Shipped.Count(On(7, 17, Asa), off, counter: 0));
        Assert.Null(Deadlines.Countdown(() => true, () => Shipped, off, () => 0)(On(6, 5, Hiru)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(-1)]
    [InlineData(366)]
    public void AnUnreadOrUnlikelyCounterFallsBackToTheCalendar(int? counter)
    {
        Assert.Equal(
            new DaysLeftCount(8, DaysLeftSource.Derived), Shipped.Count(On(6, 14, Asa), NoDeadlineFlag(false), counter));
    }

    [Fact]
    public void TheCountdownSaysTheCounterAndLogsWhichOneItUsed()
    {
        int? counter = 7;
        var log = new List<string>();
        var countdown = Deadlines.Countdown(() => true, () => Shipped, NoDeadlineFlag(false), () => counter, log.Add);

        Assert.Equal("7 days left", countdown(On(6, 14, Asa)));
        counter = null;
        Assert.Equal("8 days left", countdown(On(6, 14, Asa)));
        Assert.Equal(
            [
                "deadline counter=7 derived=8 used=counter (#192)",
                "deadline counter=none derived=8 used=derived (#192)",
            ],
            log);
    }

    [Fact]
    public void ACounterReadThatThrowsFallsBackToTheCalendar()
    {
        var countdown = Deadlines.Countdown(
            () => true, () => Shipped, NoDeadlineFlag(false), () => throw new InvalidOperationException("unreadable"));

        Assert.Equal("8 days left", countdown(On(6, 14, Asa)));
    }

    [Fact]
    public void NoCountdownSaysNothing()
    {
        Assert.Null(Deadlines.Spoken(null));
    }

    [Fact]
    public void OnlyTheCalendarsDayLimitsAreRead()
    {
        var deadlines = Deadlines.Parse("""
            { "format": 2, "slots": [
              { "script": "schedule_01_06", "day": 2, "slot": "asa", "dayLimit": null },
              { "script": "schedule_01_07", "day": 1, "slot": "yugata", "dayLimit": 4 }
            ] }
            """);

        Assert.Equal([new DeadlineStart(30, 4, 4)], deadlines.Starts);
    }

    [Theory]
    [InlineData("""{ "format": 1, "slots": [] }""")]
    [InlineData("""{ "format": 2 }""")]
    [InlineData("""{ "format": 2, "slots": [ { "script": "schedule_01_06", "day": 2, "slot": "noon", "dayLimit": 3 } ] }""")]
    [InlineData("""{ "format": 2, "slots": [ { "script": "sched", "day": 2, "slot": "asa", "dayLimit": 3 } ] }""")]
    [InlineData("""{ "format": 2, "slots": [ { "script": "schedule_01_05", "day": 2, "slot": "asa", "dayLimit": 3 } ] }""")]
    [InlineData("not json")]
    public void AFileThatBreaksTheSchemaIsRefused(string json)
    {
        Assert.Throws<FormatException>(() => Deadlines.Parse(json));
    }
}
