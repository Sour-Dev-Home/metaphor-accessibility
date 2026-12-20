using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.Json;
using Metaphor.Core;

namespace Metaphor.Features.Field;

/// <summary>A story deadline as the calendar sets it: the day count and time-of-day slot whose scheduler function calls
/// <c>set_day_limit</c>, and its days.</summary>
/// <param name="DayCount">The day count it is set on (day 0 is month 6, day 1).</param>
/// <param name="Slot">The time-of-day index of the slot that sets it, 0 (<c>yoake</c>) to 6 (<c>shinya</c>).</param>
/// <param name="Days">The days <c>set_day_limit</c> gives.</param>
public sealed record DeadlineStart(int DayCount, int Slot, int Days);

/// <summary>The days left to the current story deadline (#192), from the calendar's <c>set_day_limit</c> slots in
/// <c>data/calendar/schedule.json</c> and the live date and story flags, as "8 days left".</summary>
/// <remarks>Game build 548ddc95… (Steam build 18330018), docs/findings/calendar-schedule-and-time-gates-static.md
/// ("Deadlines"): <c>set_day_limit(n)</c> sets the days left (counter 3) and <c>init_everyday</c> takes one off each
/// morning, so the days left are the day it was set plus n, less today. Every slot that sets a limit clears flag
/// <c>0x1163</c>, and the calendar sets it again on each limit's last day (or the night before), so the count is said
/// only while <c>0x1163</c> is off. The mod doesn't read counter 3 itself: its address is unknown. That the count
/// matches the game's own is [NEEDS VERIFICATION] by ear.</remarks>
public sealed class Deadlines
{
    /// <summary>The story flag the calendar sets while no deadline runs (see the remarks).</summary>
    public const int NoDeadlineFlag = 0x1163;

    private const string Resource = "Metaphor.Features.Field.schedule.json";

    // The slot names, in the engine's time order 0 to 6 (docs/findings/calendar-schedule-and-time-gates-static.md).
    private static readonly string[] SlotNames = ["yoake", "asa", "gozen", "hiru", "yugata", "yoru", "shinya"];

    private Deadlines(IReadOnlyList<DeadlineStart> starts) => Starts = starts;

    /// <summary>No deadlines: what a missing or broken file gives.</summary>
    public static Deadlines Empty { get; } = new([]);

    /// <summary>The deadlines, in date order.</summary>
    public IReadOnlyList<DeadlineStart> Starts { get; }

    /// <summary>The deadlines built into the mod; <see cref="Empty"/>, told to <paramref name="problem"/>, when the file
    /// is missing or breaks the schema.</summary>
    public static Deadlines Shipped(Action<string> problem)
    {
        ArgumentNullException.ThrowIfNull(problem);
        using var stream = typeof(Deadlines).Assembly.GetManifestResourceStream(Resource);
        if (stream is null)
        {
            problem("schedule.json: not built in");
            return Empty;
        }
        using var reader = new StreamReader(stream);
        try
        {
            return Parse(reader.ReadToEnd());
        }
        catch (FormatException e)
        {
            problem(e.Message);
            return Empty;
        }
    }

    /// <summary>The deadlines in a calendar file (format 2); throws a <see cref="FormatException"/> saying what breaks
    /// the schema. A slot's script names its month, <c>schedule_01_06</c> being month 6 of the first year.</summary>
    public static Deadlines Parse(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.GetProperty("format").GetInt32() != 2)
            {
                throw Refused("format must be 2");
            }
            var starts = new List<DeadlineStart>();
            foreach (var slot in root.GetProperty("slots").EnumerateArray())
            {
                if (slot.GetProperty("dayLimit") is { ValueKind: JsonValueKind.Number } limit)
                {
                    starts.Add(new DeadlineStart(
                        DayCount(slot.GetProperty("script").GetString(), slot.GetProperty("day").GetInt32()),
                        Slot(slot.GetProperty("slot").GetString()), limit.GetInt32()));
                }
            }
            return new Deadlines([.. starts.OrderBy(start => start.DayCount).ThenBy(start => start.Slot)]);
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            throw Refused(e.Message);
        }
    }

    /// <summary>The days left to the deadline running on <paramref name="today"/>, or null when none runs or the flag
    /// can't be read.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "A failed read must never reach the game; it says nothing.")]
    public int? DaysLeft(GameDate today, Func<int, bool?> storyFlag)
    {
        ArgumentNullException.ThrowIfNull(today);
        ArgumentNullException.ThrowIfNull(storyFlag);
        try
        {
            if (storyFlag(NoDeadlineFlag) != false)
            {
                return null;
            }
        }
        catch (Exception)
        {
            return null;
        }
        var start = Starts.LastOrDefault(start =>
            start.DayCount < today.DayCount || (start.DayCount == today.DayCount && start.Slot <= today.TimeOfDay));
        return start is not null && start.DayCount + start.Days - today.DayCount is var left and >= 0 ? left : null;
    }

    /// <summary>The countdown a date ends with (#192): <paramref name="deadlines"/>, read on first use, counted with the
    /// live flags while <paramref name="isOn"/> says the setting is on; null while it is off or no deadline runs.
    /// </summary>
    public static Func<GameDate, string?> Countdown(
        Func<bool> isOn, Func<Deadlines> deadlines, Func<int, bool?> storyFlag)
    {
        ArgumentNullException.ThrowIfNull(isOn);
        ArgumentNullException.ThrowIfNull(deadlines);
        ArgumentNullException.ThrowIfNull(storyFlag);
        return today => isOn() ? Spoken(deadlines().DaysLeft(today, storyFlag)) : null;
    }

    /// <summary>The countdown as said: "8 days left", "1 day left", "Deadline today"; null for none.</summary>
    public static string? Spoken(int? days) => days switch
    {
        null => null,
        0 => "Deadline today",
        1 => "1 day left",
        _ => string.Create(CultureInfo.InvariantCulture, $"{days} days left"),
    };

    // schedule_YY_MM's day D: year YY's day of the year less the 150 before month 6, day 1 (GameDate's calendar).
    private static int DayCount(string? script, int day)
    {
        var parts = script?.Split('_');
        if (parts is not ["schedule", var year, var month]
            || !int.TryParse(year, NumberStyles.None, CultureInfo.InvariantCulture, out var y)
            || !int.TryParse(month, NumberStyles.None, CultureInfo.InvariantCulture, out var m)
            || y < 1 || m is < 1 or > 12 || day is < 1 or > 35)
        {
            throw Refused($"a slot's script or day can't be read: {script} {day}");
        }
        var count = (y - 1) * 365 + (m - 1) * 30 + day - 1 - 150;
        return count >= 0 ? count : throw Refused($"{script} day {day} is before the first day");
    }

    private static int Slot(string? name) =>
        Array.IndexOf(SlotNames, name) is var index and >= 0 ? index : throw Refused($"an unknown slot: {name}");

    private static FormatException Refused(string why) => new($"schedule.json: {why}");
}
