using Metaphor.Core;
using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Field.Tests;

/// <summary>The HUD's date panel (#192): the weekday, month and day and time of day, said once free roam starts after a
/// load and again whenever the day or the time of day changes. Made-up label text in the shape of the system message
/// file the save slots read.</summary>
[Trait("Category", "Unit")]
public sealed class HudDateTests
{
    private const string System = """
        @System_General_Week_02
        {
        Watersday
        }
        @System_General_Time_04
        {
        Afternoon
        }
        @System_General_Time_05
        {
        Evening
        }
        """;

    private readonly RecordingAnnouncer announcer = new();
    private readonly RoamField field = new();
    private readonly StandInCalendar calendar = new();
    private readonly MessageLibrary library = new();
    private readonly List<string> log = [];
    private readonly HudDate date;
    private long now = 1000;

    public HudDateTests()
    {
        library.Compiled(System);
        date = new HudDate(
            calendar, library, new TextCleaner(TextCleanerRules.None), announcer, new FreeRoamGate(field), () => now,
            log.Add);
    }

    private sealed class RoamField : IFieldReads
    {
        public bool Roaming { get; set; } = true;

        public bool InFreeRoam() => Roaming;

        public FieldView? Read() => null;

        public int? MapId() => null;

        public FieldPose? ReadPose() => null;
    }

    private sealed class StandInCalendar : IGameCalendar
    {
        public GameDate? Date { get; set; } = GameDate.From(1, 1, 3);

        public bool Throws { get; set; }

        public GameDate? Today() => Throws ? throw new InvalidOperationException("unreadable") : Date;

        public int? DaysLeft() => null;

        public int? Weather() => null;
    }

    private string[] Said() => [.. announcer.Said.Select(said => said.Text)];

    // One input read a poll's time after the last.
    private void Read()
    {
        now += HudDate.PollMilliseconds;
        date.Keys([]);
    }

    [Fact]
    public void TheDateIsSaidWhenFreeRoamFirstStartsAfterALoad()
    {
        field.Roaming = false;
        Read();
        Assert.Empty(Said());

        field.Roaming = true;
        Read();

        Assert.Equal(["Watersday, month 6, day 2, Afternoon"], Said());
        Assert.False(announcer.Said[0].Interrupt);
        // #1485: a lasting status line in the date's own set.
        Assert.Equal(SpeechKind.Status, announcer.Said[0].Kind);
        Assert.Equal(StatusLine.Date, announcer.Said[0].Set?.Source);
        Assert.True(announcer.Said[0].Lasting);
        Assert.Contains(log, line => line.Contains("day=1 weekday=1 time=3", StringComparison.Ordinal));
    }

    [Fact]
    public void TheSameDateIsNotSaidAgain()
    {
        Read();
        Read();
        date.Pad(0, 0, made: true);

        Assert.Single(Said());
    }

    [Fact]
    public void TheSameDateIsSaidAgainAfterTheLoadScreen()
    {
        Read();
        date.Observe(new ScreenEvent(ScreenChange.Entered, null, "slots:save", 0));
        Read();
        Assert.Single(Said());

        date.Observe(new ScreenEvent(ScreenChange.Entered, null, SlotScreens.LoadClass, 0));
        Read();

        Assert.Equal(["Watersday, month 6, day 2, Afternoon", "Watersday, month 6, day 2, Afternoon"], Said());
    }

    [Fact]
    public void ANewTimeOfDayIsSaidOnceFreeRoamIsBack()
    {
        Read();
        field.Roaming = false;
        calendar.Date = GameDate.From(1, 1, 4);
        Read();
        Assert.Single(Said());

        field.Roaming = true;
        Read();

        Assert.Equal(["Watersday, month 6, day 2, Afternoon", "Watersday, month 6, day 2, Evening"], Said());
    }

    [Fact]
    public void ANewDayIsSaidEvenAtTheSameTimeOfDay()
    {
        Read();
        calendar.Date = GameDate.From(2, 2, 3);
        Read();

        // No label for the third weekday here: the date is said without it.
        Assert.Equal("month 6, day 3, Afternoon", Said()[^1]);
    }

    [Fact]
    public void TheGameIsReadAtMostOnceAPollTime()
    {
        Read();
        calendar.Date = GameDate.From(1, 1, 4);
        now += HudDate.PollMilliseconds - 1;
        date.Keys([]);

        Assert.Single(Said());
    }

    [Fact]
    public void AnUnreadableDateSaysNothingAndIsSaidOnceReadable()
    {
        calendar.Date = null;
        Read();
        calendar.Throws = true;
        Read();
        Assert.Empty(Said());

        calendar.Throws = false;
        calendar.Date = GameDate.From(1, 1, 3);
        Read();

        Assert.Equal(["Watersday, month 6, day 2, Afternoon"], Said());
    }

    [Fact]
    public void TheCountdownFollowsTheDateAsItsOwnSentence()
    {
        var counted = new HudDate(
            calendar, library, new TextCleaner(TextCleanerRules.None), announcer, new FreeRoamGate(field), () => now,
            countdown: today => today.DayCount == 1 ? "8 days left" : null);

        Assert.Equal("Watersday, month 6, day 2, Afternoon. 8 days left", counted.Line());
        now += HudDate.PollMilliseconds;
        counted.Keys([]);
        Assert.Equal(["Watersday, month 6, day 2, Afternoon. 8 days left"], Said());

        calendar.Date = GameDate.From(2, 2, 3);
        Assert.Equal("month 6, day 3, Afternoon", counted.Line());
    }

    [Fact]
    public void TheWeatherFollowsTheTimeOfDayBeforeTheCountdown()
    {
        var both = new HudDate(
            calendar, library, new TextCleaner(TextCleanerRules.None), announcer, new FreeRoamGate(field), () => now,
            countdown: _ => "8 days left", weather: () => "rain");

        Assert.Equal("Watersday, month 6, day 2, Afternoon, rain. 8 days left", both.Line());
    }

    [Fact]
    public void AFailedWeatherLeavesTheDateSaid()
    {
        var weathered = new HudDate(
            calendar, library, new TextCleaner(TextCleanerRules.None), announcer, new FreeRoamGate(field), () => now,
            weather: () => throw new InvalidOperationException("unreadable"));

        now += HudDate.PollMilliseconds;
        weathered.Keys([]);

        Assert.Equal(["Watersday, month 6, day 2, Afternoon"], Said());
    }

    [Fact]
    public void AFailedCountdownLeavesTheDateSaid()
    {
        var counted = new HudDate(
            calendar, library, new TextCleaner(TextCleanerRules.None), announcer, new FreeRoamGate(field), () => now,
            countdown: _ => throw new InvalidOperationException("unreadable"));

        now += HudDate.PollMilliseconds;
        counted.Keys([]);

        Assert.Equal(["Watersday, month 6, day 2, Afternoon"], Said());
    }

    [Fact]
    public void TheLineIsTheDateReadNow()
    {
        Assert.Equal("Watersday, month 6, day 2, Afternoon", date.Line());

        calendar.Date = null;

        Assert.Null(date.Line());
    }
}
