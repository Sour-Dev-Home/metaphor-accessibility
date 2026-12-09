using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Menus;

/// <summary>Speaks the Calendar's day grid (#193): on entering it "Calendar, day n of total", then on each focus move
/// "Day n of total", each cutting off the last. The day is the grid cursor's index plus 1 and the total the cell count
/// the game keeps (<see cref="ScreenEvent.Total"/>), the position alone when it can't be read. Safe to call from
/// several threads.</summary>
/// <remarks>On build 548ddc95 (Steam build 18330018) the Calendar's grid has one cell per day, so the index is the day
/// of the month minus 1 (docs/findings/calendar-screen-and-quest-list-rows.md, heard 2026-11-22). The weekday is the
/// column, five names as heard in session "c" (the text of serials 9290 to 9294 is not logged). The shown month is the
/// choice's own field, static only (docs/findings/calendar-shown-month-static.md), so it is said only while tested. The
/// day's events come from the game's calendar data by month and day, static only
/// (docs/findings/calendar-day-events-static.md), so they too are said only while tested. Not spoken: a day's discounts.
/// </remarks>
[FeatureSetting<CampMenusFeature>(CampMenusFeature.Calendar)]
public sealed class CalendarFocus : IScreenObserver
{
    /// <summary>The Calendar: its class on build 548ddc95, as the mod's cursor hook logs it
    /// (tests/fixtures/sessions/title-file-during-play.txt).</summary>
    public static Screen Screen { get; } = new("Calendar", CalendarMonth.ScreenClass);

    // The five weekdays, by grid column (index mod 5): the columns' headings are serials 9290 to 9294, whose text the log
    // never records, so the names are as heard in session 2026-11-22 "c" (issue #193), exact spelling
    // [NEEDS VERIFICATION].
    private static readonly string[] Weekdays = ["Flames Day", "Waters Day", "Arbors Day", "Metals Day", "Idols Day"];

    private readonly IAnnouncer announcer;
    private readonly Lock gate = new();

    // The month last spoken or read, so only a change of month is said again.
    private int? spokenMonth;
    private int lastIndex = -1;
    private int? lastTotal;

    public CalendarFocus(IAnnouncer announcer)
    {
        ArgumentNullException.ThrowIfNull(announcer);
        this.announcer = announcer;
    }

    /// <summary>Whether the shown month is said (#193, while tested): on entering, "Calendar, month 6, …", and on a
    /// change of month, "Month 7, …". Off by default.</summary>
    public Func<bool> SayMonth { get; init; } = () => false;

    /// <summary>The events the day panel lists for a month and day, as said, in order (#193, while tested): after the
    /// date, "Waters Day, day 27 of 30, Day of the Hero". Asked only when the month is read; none by default.</summary>
    public Func<int, int, IReadOnlyList<string>> DayEvents { get; init; } = (_, _) => [];

    /// <summary>Speaks the focused day when the Calendar is entered or its focus moves.</summary>
    public void Observe(ScreenEvent change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (change.Screen != Screen || change.Change == ScreenChange.Left || change.Index < 0)
        {
            return;
        }
        var entered = change.Change == ScreenChange.Entered;
        var sayMonth = SayMonth();
        int? month;
        lock (gate)
        {
            var last = entered ? null : spokenMonth;
            var sameCell = !entered && change.Index == lastIndex && change.Total == lastTotal;
            spokenMonth = change.Month ?? spokenMonth;
            (lastIndex, lastTotal) = (change.Index, change.Total);
            month = change.Month is { } shown && shown != last && sayMonth ? shown : null;
            if (sameCell && month is null)
            {
                // A change of month alone, with the month not said: nothing new to say.
                return;
            }
        }
        var said = $"{Weekdays[change.Index % Weekdays.Length]}, day {change.Position()}";
        if (change.Month is { } shownMonth && DayEvents(shownMonth, change.Index + 1) is { Count: > 0 } events)
        {
            said = $"{said}, {string.Join(", ", events)}";
        }
        if (month is { } m)
        {
            said = entered ? $"month {m}, {said}" : $"Month {m}, {said}";
        }
        if (entered)
        {
            said = $"Calendar, {said}";
        }
        announcer.Announce(new Announcement(said, Interrupt: true));
    }
}
