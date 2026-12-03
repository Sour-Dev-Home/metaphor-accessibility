namespace Metaphor.Core.Menus;

/// <summary>The month the Calendar shows (#193): an <c>int</c> on its choice, 1 to 12, that the choice builds its day
/// grid and day cells from. Static only, on game build 548ddc95… (Steam build 18330018)
/// (docs/findings/calendar-shown-month-static.md); the run-time value is <c>[NEEDS VERIFICATION]</c>.</summary>
public static class CalendarMonth
{
    /// <summary>The Calendar's choice class, as run-time type information names it.</summary>
    public const string ScreenClass = "CalendarChoice@ope@ui@app";

    /// <summary>The month's offset in the choice.</summary>
    public const int Offset = 0x980;

    /// <summary>The month in <paramref name="raw"/>, or null when it is unread or not 1 to 12.</summary>
    public static int? Of(int? raw) => raw is >= 1 and <= 12 ? raw : null;
}
