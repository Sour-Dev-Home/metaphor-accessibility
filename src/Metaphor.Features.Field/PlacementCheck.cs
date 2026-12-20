using Metaphor.Core;

namespace Metaphor.Features.Field;

/// <summary>What a spot's gates say now (#2247).</summary>
public enum PlacementState
{
    /// <summary>Every gate passes: the engine places them there now.</summary>
    Here,

    /// <summary>Every gate passes but the time of day or the weekday: they stand there at another time.</summary>
    NotNow,

    /// <summary>A flag, day-count or weather gate fails, or a list allows nothing: not there in this stretch of the
    /// story, or never by the table alone.</summary>
    Gone,

    /// <summary>A gate needs a read that failed or that the mod doesn't make (the weather, a holiday).</summary>
    Unknown,
}

/// <summary>A spot's gates against the game now (#2247).</summary>
/// <param name="State">What they say.</param>
/// <param name="WrongSlot">With <see cref="PlacementState.NotNow"/>, whether the time of day is what fails.</param>
/// <param name="WrongWeekday">With <see cref="PlacementState.NotNow"/>, whether the weekday is what fails.</param>
public readonly record struct PlacementCheck(PlacementState State, bool WrongSlot = false, bool WrongWeekday = false)
{
    /// <summary>The gates of <paramref name="gates"/> against the date <paramref name="date"/> (null when unread), the
    /// story flags through <paramref name="flag"/> (null when unread) and the weather value <paramref name="weather"/>
    /// (0 to 9, null when unread), as the engine's test <c>0x5a3450</c> applies them on game build 548ddc95… (Steam build
    /// 18330018; docs/findings/people-placements-static.md). A definite failure of a flag, day-count or weather gate
    /// wins over a gate that can't be read; the time of day and the weekday only count when every other gate passes.
    /// A holiday mode (#2191; the test's holiday is IsCalendarHoliday's, #2249) isn't read by the mod, so it makes the
    /// weekday unknown.</summary>
    public static PlacementCheck Of(PlacementGates gates, GameDate? date, Func<int, bool?> flag, int? weather = null)
    {
        ArgumentNullException.ThrowIfNull(gates);
        ArgumentNullException.ThrowIfNull(flag);
        var gone = false;
        var unknown = false;
        var slot = Test(gates.Slots, PlacementGates.AllSlots, date?.TimeOfDay, ref gone, ref unknown);
        var weekday = gates.Holiday != 0
            ? Unread(ref unknown)
            : Test(gates.Weekdays, PlacementGates.AllWeekdays, date?.Weekday, ref gone, ref unknown);
        // Weather 0 or 8, 1, 2, and 3 to 7 or 9 are the four groups (the row's +0x85 to +0x88).
        if (Test(gates.Weather, PlacementGates.AllWeather, weather is { } w ? WeatherGroup(w) : null, ref gone, ref unknown) == false)
        {
            gone = true;
        }
        foreach (var on in gates.From)
        {
            Need(flag(on), true, ref gone, ref unknown);
        }
        foreach (var off in gates.Until)
        {
            Need(flag(off), false, ref gone, ref unknown);
        }
        foreach (var (on, off) in gates.Hidden)
        {
            // Hidden while the first is on and the second off; a missing flag counts as on first, off second.
            var first = on is { } a ? flag(a) : true;
            bool? second = off is not { } b ? true : flag(b) is { } set ? !set : null;
            if (first == true && second == true)
            {
                gone = true;
            }
            else if (first != false && second != false)
            {
                unknown = true;
            }
        }
        if (gates.Days is { } days)
        {
            Need(date is { } d ? Within(days, d.DayCount) : null, true, ref gone, ref unknown);
        }
        foreach (var window in gates.HiddenDays)
        {
            Need(date is { } d ? Within(window, d.DayCount) : null, false, ref gone, ref unknown);
        }
        return gone ? new(PlacementState.Gone)
            : unknown ? new(PlacementState.Unknown)
            : slot == false || weekday == false ? new(PlacementState.NotNow, slot == false, weekday == false)
            : new(PlacementState.Here);
    }

    // Whether the list `bits` holds `value`: true for a full list, null for an unread value; an empty list never passes.
    private static bool? Test(int bits, int all, int? value, ref bool gone, ref bool unknown)
    {
        if (bits == all)
        {
            return true;
        }
        if (bits == 0)
        {
            gone = true;
            return false;
        }
        return value is { } v ? (bits & (1 << v)) != 0 : Unread(ref unknown);
    }

    private static bool? Unread(ref bool unknown)
    {
        unknown = true;
        return null;
    }

    private static void Need(bool? read, bool wanted, ref bool gone, ref bool unknown)
    {
        if (read is not { } value)
        {
            unknown = true;
        }
        else if (value != wanted)
        {
            gone = true;
        }
    }

    // Whether `day` is in [from, until), an open end null.
    private static bool Within((int? From, int? Until) window, int day) =>
        (window.From is not { } from || day >= from) && (window.Until is not { } until || day < until);

    private static int? WeatherGroup(int weather) => weather switch
    {
        0 or 8 => 0,
        1 => 1,
        2 => 2,
        >= 3 and <= 7 or 9 => 3,
        _ => null,
    };
}
