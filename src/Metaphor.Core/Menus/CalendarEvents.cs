using System.Text;
using Metaphor.Core.Messages;

namespace Metaphor.Core.Menus;

/// <summary>The events the Calendar's day panel lists (#193), from the game's own calendar data: up to three
/// <c>Calendar_Message</c> labels per day, each shown unless the main-quest calendar gates its label's MD5 behind a
/// story flag that is not set. Their text is in <c>Calendar_Message.msg</c>, which the game compiles as the Calendar
/// opens, so it is found by label. Static only, on game build 548ddc95… (Steam build 18330018)
/// (docs/findings/calendar-day-events-static.md); that the read finds the shown event in memory is
/// <c>[NEEDS VERIFICATION]</c> by ear.</summary>
public static class CalendarEvents
{
    /// <summary>The labels a day has: the panel fills three rows (<c>0xf2be40</c>).</summary>
    public const int PerDay = 3;

    /// <summary>One label's field in a day's record.</summary>
    public const int LabelSize = 0x80;

    /// <summary>A day's record in the calendar data's day table.</summary>
    public const int DaySize = 0x260;

    /// <summary>Where a day's first label sits in its record.</summary>
    public const int FirstLabel = 8;

    /// <summary>The gate table's row: a 16-bit story flag, -1 for none, then a label's 16-byte MD5.</summary>
    public const int GateRowSize = 18;

    /// <summary>The most gate rows read: a bound on a count read from memory, not a known size
    /// (<c>[NEEDS VERIFICATION]</c>).</summary>
    public const int MaxGateRows = 1024;

    // Days below this index are the table's plain records (0x72a1f0); the rest are special cases not followed.
    private const int TableDays = 0x16d;

    /// <summary>The day table's index for <paramref name="month"/> and <paramref name="day"/>, as <c>0x729960</c>
    /// computes it with the 1 the panel passes: <c>(day + 365 + month × 30 + 0x225) mod 0x447</c>. Null for a month
    /// or day out of range, or an index past the plain records (months 1 to 5).</summary>
    public static int? DayIndex(int month, int day)
    {
        if (month is < 1 or > 12 || day is < 1 or > 35)
        {
            return null;
        }
        var index = (day + 365 + month * 30 + 0x225) % 0x447;
        return index < TableDays ? index : null;
    }

    /// <summary>The non-empty labels in a day's three label fields (<see cref="PerDay"/> × <see cref="LabelSize"/>
    /// bytes from <see cref="FirstLabel"/>), in order, or null when the bytes aren't three fields or a field holds
    /// anything but a label's letters, digits and underscores before its terminator.</summary>
    public static IReadOnlyList<string>? Labels(ReadOnlySpan<byte> fields)
    {
        if (fields.Length != PerDay * LabelSize)
        {
            return null;
        }
        var labels = new List<string>(PerDay);
        for (var i = 0; i < PerDay; i++)
        {
            var field = fields.Slice(i * LabelSize, LabelSize);
            var end = field.IndexOf((byte)0);
            if (end < 0)
            {
                return null;
            }
            foreach (var b in field[..end])
            {
                if (!(b is >= (byte)'A' and <= (byte)'Z' or >= (byte)'a' and <= (byte)'z' or >= (byte)'0' and <= (byte)'9'
                    or (byte)'_'))
                {
                    return null;
                }
            }
            if (end > 0)
            {
                labels.Add(Encoding.ASCII.GetString(field[..end]));
            }
        }
        return labels;
    }

    /// <summary>The gate's rows, label MD5 (upper-case hex, as <see cref="MessageLibrary.LabelHash"/>) to story flag,
    /// skipping rows whose flag is -1; the first row of a hash wins, as <c>0x3bdf10</c> stops at the first match. Null
    /// when the bytes aren't whole rows.</summary>
    public static IReadOnlyDictionary<string, int>? Gate(ReadOnlySpan<byte> rows)
    {
        if (rows.Length % GateRowSize != 0)
        {
            return null;
        }
        var gate = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var at = 0; at < rows.Length; at += GateRowSize)
        {
            var flag = (short)(rows[at] | rows[at + 1] << 8);
            if (flag != -1)
            {
                gate.TryAdd(Convert.ToHexString(rows.Slice(at + 2, 16)), flag);
            }
        }
        return gate;
    }

    /// <summary>The labels the panel shows: each of <paramref name="labels"/> whose MD5 the gate doesn't name, or whose
    /// story flag is set (<c>0x3bdf10</c>). A flag that can't be read hides its label, so a locked event is never
    /// said. Null when the labels or the gate are unknown.</summary>
    public static IReadOnlyList<string>? Shown(
        IReadOnlyList<string>? labels, IReadOnlyDictionary<string, int>? gate, Func<int, bool?> storyFlag)
    {
        ArgumentNullException.ThrowIfNull(storyFlag);
        if (labels is null || gate is null)
        {
            return null;
        }
        return labels.Where(label =>
            !gate.TryGetValue(MessageLibrary.LabelHash(label), out var flag) || storyFlag(flag) == true).ToList();
    }

    /// <summary>The text of each label found in <paramref name="messages"/>, cleaned by <paramref name="clean"/>, in
    /// order; a label with no message or empty text is left out.</summary>
    public static IReadOnlyList<string> Names(
        IEnumerable<string> labels, IMessageLookup messages, Func<string, string> clean)
    {
        ArgumentNullException.ThrowIfNull(labels);
        ArgumentNullException.ThrowIfNull(messages);
        ArgumentNullException.ThrowIfNull(clean);
        return labels.Select(label => messages.Find(label) is { } message ? clean(message.Text).Trim() : "")
            .Where(name => name.Length > 0).ToList();
    }
}
