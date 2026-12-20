namespace Metaphor.Core;

/// <summary>The in-game date (#192, #773): the day count, its weekday and the time-of-day index, as the game-data block
/// holds them at <c>G+0x311e8</c>, <c>+0x311ec</c> and <c>+0x311f0</c> and a save file's slot header at <c>+0x08</c> to
/// <c>+0x10</c>. Game build 548ddc95… (Steam build 18330018): the month and day are computed from the count as the
/// calendar's <c>GetMonth</c> and <c>GetDay</c> do (docs/findings/calendar-date-time-and-quests-static.md); the weekday
/// is the count mod 5 and the time one of seven indexes (docs/findings/save-slot-header-in-save-files.md).</summary>
public sealed record GameDate
{
    // The time of day's serials, System_General_Time_01 to _07, run 9297 to 9303: seven indexes.
    private const int TimesOfDay = 7;

    // The calendar's weekdays (GetCalendarDow is the day count mod 5).
    private const int Weekdays = 5;

    // Far past any playthrough (ten in-game years), so a damaged count can't overflow the date's arithmetic.
    private const int MaxDays = 365 * 10;

    // A recording reads a date back through it (#1872).
    [System.Text.Json.Serialization.JsonConstructor]
    private GameDate(int dayCount, int weekday, int timeOfDay)
    {
        DayCount = dayCount;
        Weekday = weekday;
        TimeOfDay = timeOfDay;
    }

    /// <summary>The in-game day count; day 0 is month 6, day 1.</summary>
    public int DayCount { get; }

    /// <summary>The weekday, 0 to 4: the day count mod 5.</summary>
    public int Weekday { get; }

    /// <summary>The time-of-day index, 0 to 6.</summary>
    public int TimeOfDay { get; }

    /// <summary>The date when the three values fit together (a count in range, its own weekday, a known time of day),
    /// else null, so another build's layout or an unset block says nothing rather than something wrong.</summary>
    public static GameDate? From(int dayCount, int weekday, int timeOfDay) =>
        dayCount is < 0 or > MaxDays || weekday != dayCount % Weekdays || timeOfDay is < 0 or >= TimesOfDay
            ? null
            : new GameDate(dayCount, weekday, timeOfDay);

    /// <summary>The month, 1 to 12, as the calendar's <c>GetMonth</c> computes it: day 0 is month 6, day 1, and every
    /// month has 30 days but the last, which has 35.</summary>
    public int Month => Math.Min(DayOfYear / 30 + 1, 12);

    /// <summary>The day of the month, as the calendar's <c>GetDay</c> computes it.</summary>
    public int Day => Month == 12 ? DayOfYear - 329 : DayOfYear % 30 + 1;

    /// <summary>The date as words a screen reader says well, without the panel's leading zeros: "month 6, day 2".
    /// </summary>
    public string DateWords => $"month {Month}, day {Day}";

    /// <summary>The weekday's message label, <c>System_General_Week_01</c> to <c>_05</c>, which the load list fetches
    /// by serial 9285 plus the weekday.</summary>
    public string WeekdayLabel => $"System_General_Week_{Weekday + 1:D2}";

    /// <summary>The time of day's message label, <c>System_General_Time_01</c> to <c>_07</c>, which the load list
    /// fetches by serial 9297 plus the index.</summary>
    public string TimeOfDayLabel => $"System_General_Time_{TimeOfDay + 1:D2}";

    private int DayOfYear => (DayCount + 150) % 365;
}

/// <summary>Today's date in the game (#192), read from the game-data block.</summary>
public interface IGameCalendar
{
    /// <summary>The date now, or null when it can't be read or doesn't fit together.</summary>
    GameDate? Today();

    /// <summary>The days left to the story deadline (#192): the game's counter 3, which the script function
    /// <c>set_day_limit(n)</c> sets to n and <c>init_everyday</c> takes one off each morning while it is above 0; 0 while
    /// no deadline runs. Null when it can't be read.</summary>
    int? DaysLeft();

    /// <summary>The weather now, 0 to 9 (<see cref="GameWeather"/>), or null when it can't be read or the game hasn't
    /// worked it out for the current day and time yet.</summary>
    int? Weather();
}
