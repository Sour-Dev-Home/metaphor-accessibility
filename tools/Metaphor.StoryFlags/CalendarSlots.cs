using System.Globalization;
using System.Text.RegularExpressions;

namespace Metaphor.StoryFlags;

/// <summary>The calendar's seven time slots (#2190), in the order of the time index <c>GetCalendarTime</c> returns: the
/// scheduler's name table at <c>0x27a7dc8</c> lists <c>day_%02d_yoake</c> to <c>day_%02d_shinya</c> in this order, on
/// game build 548ddc95… (Steam build 18330018; docs/findings/calendar-schedule-and-time-gates-static.md).</summary>
public static partial class CalendarSlots
{
    /// <summary>The slot names, index 0 to 6.</summary>
    public static readonly IReadOnlyList<string> Names = ["yoake", "asa", "gozen", "hiru", "yugata", "yoru", "shinya"];

    /// <summary>The slot's name for a time index, or the number when it is out of range.</summary>
    public static string Name(int index) =>
        index >= 0 && index < Names.Count ? Names[index] : index.ToString(CultureInfo.InvariantCulture);

    /// <summary>The day and slot index a scheduler function's name gives (<c>day_10_yugata</c> is day 10, slot 4), or
    /// null for any other name.</summary>
    public static (int Day, int Slot)? Parse(string? function)
    {
        if (function is null || DayFunction().Match(function) is not { Success: true } m)
        {
            return null;
        }
        var slot = Names.ToList().IndexOf(m.Groups[2].Value);
        return slot < 0 ? null : (int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture), slot);
    }

    [GeneratedRegex(@"^day_(\d{2})_([a-z]+)$")]
    private static partial Regex DayFunction();
}
