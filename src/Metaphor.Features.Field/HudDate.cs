using System.Diagnostics.CodeAnalysis;
using Metaphor.Core;
using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>The HUD's date panel (#192): the weekday, the month and day without the panel's leading zeros, and the time
/// of day, as "Watersday, month 6, day 2, afternoon", then the weather and the story deadline's countdown when given.
/// Said, queued, the first time free roam is seen after the mod starts or the load screen's list opens, and again whenever
/// the day count or the time of day changes, looked for at most once a second on each input read; a change outside free
/// roam waits for it. "Where am I" ends with <see cref="Line"/>. Safe to call from several threads.
/// </summary>
/// <remarks>Game build 548ddc95… (Steam build 18330018). The values are the game-data block's day count, weekday and
/// time of day, which the script getters <c>GetCalendarDay</c>, <c>GetCalendarDow</c> and <c>GetCalendarTime</c> read
/// (docs/findings/calendar-date-time-and-quests-static.md); the weekday and time words are the game's own
/// <c>System_General_Week_</c> and <c>_Time_</c> labels, as the save slots say them. [NEEDS VERIFICATION] by ear: that
/// <c>G+0x311f0</c> changes as the panel's time of day does; the log writes each read said, with its values. The
/// temperature is left out: its getter computes it from tables (<c>0x72a5c0</c>), with no field of its own to read. The
/// weather is the getter's cache (<see cref="SpokenWeather"/>).</remarks>
[FeatureSetting<FieldFeature>(FieldFeature.HudDate)]
public sealed class HudDate : IInputControls, IScreenObserver
{
    /// <summary>How often the game is read, at most.</summary>
    public const long PollMilliseconds = 1000;

    private readonly IGameCalendar calendar;
    private readonly IMessageLookup messages;
    private readonly TextCleaner cleaner;
    private readonly IAnnouncer announcer;
    private readonly FreeRoamGate roaming;
    private readonly Func<long> milliseconds;
    private readonly Action<string>? log;
    private readonly Func<GameDate, string?>? countdown;
    private readonly Func<string?>? weather;
    private readonly Lock gate = new();
    private long? lastPoll;
    private (int Day, int Time)? said;

    /// <param name="calendar">The game's date.</param>
    /// <param name="messages">The compiled message files, for the weekday and time-of-day words.</param>
    /// <param name="cleaner">Cleans those words for speech.</param>
    /// <param name="announcer">Where the date is said, behind its setting.</param>
    /// <param name="roaming">The free-roam gate.</param>
    /// <param name="milliseconds">The clock.</param>
    /// <param name="log">The dev-mode log, or null.</param>
    /// <param name="countdown">The story deadline's countdown for a date, such as "8 days left", said after it as its
    /// own sentence (<see cref="Deadlines"/>), or null for none.</param>
    /// <param name="weather">The weather now, such as "rain", said after the time of day (<see cref="SpokenWeather"/>),
    /// or null for none.</param>
    public HudDate(
        IGameCalendar calendar, IMessageLookup messages, TextCleaner cleaner, IAnnouncer announcer,
        FreeRoamGate roaming, Func<long> milliseconds, Action<string>? log = null,
        Func<GameDate, string?>? countdown = null, Func<string?>? weather = null)
    {
        this.calendar = calendar ?? throw new ArgumentNullException(nameof(calendar));
        this.messages = messages ?? throw new ArgumentNullException(nameof(messages));
        this.cleaner = cleaner ?? throw new ArgumentNullException(nameof(cleaner));
        this.announcer = announcer ?? throw new ArgumentNullException(nameof(announcer));
        this.roaming = roaming ?? throw new ArgumentNullException(nameof(roaming));
        this.milliseconds = milliseconds ?? throw new ArgumentNullException(nameof(milliseconds));
        this.log = log;
        this.countdown = countdown;
        this.weather = weather;
    }

    /// <summary>Today's date as said, read now, or null when it can't be read.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "A failed read must never reach the game; it says nothing.")]
    public string? Line()
    {
        try
        {
            return calendar.Today() is { } date ? Spoken(date) : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>The load screen's slot list (<see cref="SlotScreens.LoadClass"/>) starts a new load: the date is said
    /// again at the next free roam, even when it is the one said before. A reload that skips that list, such as a
    /// retry after a game over, is [NEEDS VERIFICATION] by ear.</summary>
    public void Observe(ScreenEvent change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (CursorScreens.IdOf(change.ScreenClass) != CursorScreenId.LoadSlots)
        {
            return;
        }
        lock (gate)
        {
            said = null;
        }
    }

    /// <summary>Looks for a new date; hands the buttons on unchanged.</summary>
    public int Pad(int pad, int buttons, bool made)
    {
        Poll();
        return buttons;
    }

    /// <summary>Looks for a new date; hands the keys on unchanged.</summary>
    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        Poll();
        return keys;
    }

    [SuppressMessage("Design", "CA1031", Justification = "A failed read must never reach the game; it says nothing.")]
    private void Poll()
    {
        try
        {
            Look();
        }
        catch (Exception)
        {
            // Nothing is said; the next read tries again.
        }
    }

    private void Look()
    {
        var now = milliseconds();
        lock (gate)
        {
            if (lastPoll is { } last && now - last < PollMilliseconds)
            {
                return;
            }
            lastPoll = now;
        }
        if (!roaming.Open() || calendar.Today() is not { } date)
        {
            return;
        }
        lock (gate)
        {
            if (said == (date.DayCount, date.TimeOfDay))
            {
                return;
            }
            said = (date.DayCount, date.TimeOfDay);
        }
        var line = Spoken(date);
        announcer.Announce(StatusLine.Of(line, StatusLine.Date, lasting: true)); // #1485: never cuts speech.
        log?.Invoke($"hud date day={date.DayCount} weekday={date.Weekday} time={date.TimeOfDay} said=\"{line}\" (#192)");
    }

    // The weekday and the time of day are the game's words; one it has no text for is left out. The weather is ours,
    // after them. The countdown is a sentence of its own, so the reader pauses before it.
    private string Spoken(GameDate date)
    {
        string?[] parts = [Text(date.WeekdayLabel), date.DateWords, Text(date.TimeOfDayLabel), Weather()];
        var line = string.Join(", ", parts.Where(part => part is not null));
        return Countdown(date) is { Length: > 0 } left ? $"{line}. {left}" : line;
    }

    // A failed countdown leaves the date said without it.
    [SuppressMessage("Design", "CA1031", Justification = "A failed read must never reach the game; it says nothing.")]
    private string? Countdown(GameDate date)
    {
        try
        {
            return countdown?.Invoke(date);
        }
        catch (Exception)
        {
            return null;
        }
    }

    // A failed weather read leaves the date said without it.
    [SuppressMessage("Design", "CA1031", Justification = "A failed read must never reach the game; it says nothing.")]
    private string? Weather()
    {
        try
        {
            return weather?.Invoke() is { Length: > 0 } word ? word : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private string? Text(string label) =>
        messages.Find(label) is { } message && cleaner.Clean(message.Text) is { Length: > 0 } text ? text : null;
}
