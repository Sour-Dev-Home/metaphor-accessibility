using System.Buffers.Binary;
using Metaphor.Core;

namespace Metaphor.Features.Menus;

/// <summary>The fields of a save file's slot header that match what the load list shows (#773): the in-game day count,
/// its weekday and time of day, the playtime in seconds, and the level (#622).</summary>
/// <remarks>On game build 548ddc95 (Steam build 18330018) each <c>save%04d.sav</c> starts with a 0x228-byte header:
/// <c>+0x00</c> format version 22, <c>+0x04</c> the slot number, <c>+0x08</c> the day count, <c>+0x0C</c> the weekday
/// (day count mod 5), <c>+0x10</c> the time-of-day index, <c>+0x54</c> the playtime in seconds and the byte at
/// <c>+0x58</c> the level, each matched against the load list in docs/findings/save-slot-header-in-save-files.md and
/// docs/findings/save-slot-row-level-and-place-static.md. A header of another version or slot, or with a
/// field out of range, is not read, so another build's format says nothing rather than something wrong.</remarks>
public sealed record SaveSlotHeader(int DayCount, int Weekday, int TimeOfDay, int PlaytimeSeconds)
{
    /// <summary>How many bytes the header takes at the start of the file.</summary>
    public const int Size = 0x228;

    /// <summary>The format version the fields were matched on.</summary>
    public const int KnownVersion = 22;

    /// <summary>The header at the start of <paramref name="file"/> when it is slot <paramref name="slot"/>'s in the
    /// known format, or null.</summary>
    public static SaveSlotHeader? Parse(ReadOnlySpan<byte> file, int slot)
    {
        if (file.Length < Size || Int(file, 0x00) != KnownVersion || Int(file, 0x04) != slot)
        {
            return null;
        }
        var day = Int(file, 0x08);
        var weekday = Int(file, 0x0C);
        var time = Int(file, 0x10);
        var playtime = Int(file, 0x54);
        var level = file[LevelOffset];
        return GameDate.From(day, weekday, time) is null || playtime < 0
            ? null
            : new SaveSlotHeader(day, weekday, time, playtime) { Level = level is >= 1 and <= MaxLevel ? level : 0 };
    }

    /// <summary>The level the list shows for the slot, 1 to 99, or 0 when the header's byte holds no level (#622).
    /// </summary>
    /// <remarks>The byte at <c>+0x58</c>: the game's row builder <c>0x4c2590</c> copies it into the row's level, and it
    /// read 1, 55 and 60 in saves the list showed at those levels
    /// (docs/findings/save-slot-row-level-and-place-static.md).</remarks>
    public int Level { get; init; }

    /// <summary>The level as words: "level 60", or null when unread.</summary>
    public string? LevelWords => Level > 0 ? $"level {Level}" : null;

    private const int LevelOffset = 0x58;
    // Our sanity bound, not the game's: the list shows two digits ("Lv 01"); the true cap is [NEEDS VERIFICATION].
    private const int MaxLevel = 99;

    /// <summary>The month, 1 to 12, as the calendar computes it (<see cref="GameDate.Month"/>).</summary>
    public int Month => Date.Month;

    /// <summary>The day of the month, as the calendar computes it.</summary>
    public int Day => Date.Day;

    /// <summary>The weekday's message label, which the load list fetches for the row by serial 9285 plus the weekday.
    /// </summary>
    public string WeekdayLabel => Date.WeekdayLabel;

    /// <summary>The time of day's message label, which the load list fetches for the row by serial 9297 plus the index.
    /// </summary>
    public string TimeOfDayLabel => Date.TimeOfDayLabel;

    /// <summary>The date as words a screen reader says well: "month 10, day 5".</summary>
    public string DateWords => Date.DateWords;

    /// <summary>The playtime in hours and whole minutes, as the list shows it: "47 hours 18 minutes", "10 minutes",
    /// "less than a minute".</summary>
    public string PlaytimeWords
    {
        get
        {
            var hours = PlaytimeSeconds / 3600;
            var minutes = PlaytimeSeconds % 3600 / 60;
            var hourWords = hours == 0 ? null : hours == 1 ? "1 hour" : $"{hours} hours";
            var minuteWords = minutes == 0 ? null : minutes == 1 ? "1 minute" : $"{minutes} minutes";
            return (hourWords, minuteWords) switch
            {
                (null, null) => "less than a minute",
                (null, _) => minuteWords!,
                (_, null) => hourWords,
                _ => $"{hourWords} {minuteWords}",
            };
        }
    }

    // Parse made it from a date that fits together; one built by hand must fit too.
    private GameDate Date =>
        GameDate.From(DayCount, Weekday, TimeOfDay) ?? throw new InvalidOperationException("not a game date");

    private static int Int(ReadOnlySpan<byte> file, int offset) =>
        BinaryPrimitives.ReadInt32LittleEndian(file[offset..]);
}
