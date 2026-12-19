using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using Metaphor.Features.Field;

namespace Metaphor.StoryFlags;

/// <summary>What one slot of one day's scheduler function does (#2190): its scene ids, the flags it turns on and off,
/// a day limit it sets (<c>set_day_limit(10)</c>), the map positions it places the player at, and its other calls by
/// name. <see cref="Script"/> is the scheduler script's name without its extension (<c>schedule_01_06</c>).</summary>
public sealed record ScheduleSlot(
    string Script, int Day, int Slot, IReadOnlyList<string> Events, IReadOnlyList<int> On, IReadOnlyList<int> Off,
    int? DayLimit, IReadOnlyList<string> Places, IReadOnlyList<string> Calls);

/// <summary>One placed person's row of a field's people table (<c>layout/npc/f_*.npctbl</c>) with the bytes the
/// calendar may gate it by (#2190): <see cref="Field"/>, the row's index, its placed name and script, the flag pair
/// at <c>+0x12</c> and <c>+0x14</c> (null when <c>0xffff</c>), and the eleven 0-or-1 bytes at <c>+0x7e</c>, written
/// 2, 5 and 4 apart (<c>11/11111/1100</c>). What the three groups mean is
/// <c>[NEEDS VERIFICATION]</c> (docs/findings/calendar-schedule-and-time-gates-static.md).</summary>
public sealed record PersonHours(string Field, int Row, string Name, string Script, int? From, int? Until, string Bits);

/// <summary>Reads the calendar from the extracted game files (#2190): the scheduler scripts' day-and-slot functions and
/// the people tables' calendar bytes. On game build 548ddc95… (Steam build 18330018).</summary>
public static class CalendarSchedule
{
    /// <summary>The scheduler scripts' folder under the extracted folder.</summary>
    public const string SchedulerFolder = "COMMON/scheduler/script";

    /// <summary>The people tables' folder under the extracted folder.</summary>
    public const string PeopleFolder = "COMMON/field/source/layout/npc";

    /// <summary>A people table's rows: <c>NPCTBL</c>, the count at <c>+0x8</c>, rows from <c>+0x10</c>
    /// (docs/findings/world-model-objects-static.md).</summary>
    public const int RowSize = 0x194, RowsAt = 0x10;

    private const int FromAt = 0x12, UntilAt = 0x14, BitsAt = 0x7e, NameAt = 0xac, ScriptAt = 0xec, NameSize = 0x20;
    private static readonly int[] BitGroups = [2, 5, 4];

    // Calls the slot's other fields already hold, or the scripts' wait helpers.
    private static readonly HashSet<string> Held = new(StringComparer.Ordinal)
    {
        "BitOn", "BitOff", "SeqCallEvent", "set_day_limit", "Func_CallField_MapID",
    };

    /// <summary>The played slots of one scheduler script, a slot being played when its function makes a call; in day
    /// and slot order.</summary>
    public static IReadOnlyList<ScheduleSlot> Read(string script, IReadOnlyList<SquirrelFunction> functions)
    {
        ArgumentNullException.ThrowIfNull(functions);
        var slots = new List<ScheduleSlot>();
        foreach (var f in functions)
        {
            if (CalendarSlots.Parse(f.Name) is not { } when)
            {
                continue;
            }
            var calls = CalendarConditions.Calls(f);
            if (calls.Count == 0)
            {
                continue;
            }
            List<int> Flags(string name) => [.. calls.Where(c => c.Name == name && c.Arguments is [int]).Select(c => (int)c.Arguments[0]!)];
            var limit = calls.LastOrDefault(c => c.Name == "set_day_limit" && c.Arguments is [int])?.Arguments[0] as int?;
            slots.Add(new(script, when.Day, when.Slot,
                [.. calls.Where(c => c.Name == "SeqCallEvent" && c.Arguments is [string]).Select(c => (string)c.Arguments[0]!)],
                Flags("BitOn"), Flags("BitOff"), limit,
                [.. calls.Where(c => c.Name == "Func_CallField_MapID").Select(c => c.Arguments is [int map, int at]
                    ? string.Create(CultureInfo.InvariantCulture, $"map {map} position {at}") : "a map from a variable")],
                [.. calls.Select(c => c.Name).Where(n => !n.StartsWith('_') && !Held.Contains(n)).Distinct(StringComparer.Ordinal)]));
        }
        return [.. slots.OrderBy(s => s.Day).ThenBy(s => s.Slot)];
    }

    /// <summary>A people table's rows that name a person, or null when the bytes aren't a people table.</summary>
    public static IReadOnlyList<PersonHours>? People(string field, ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < RowsAt || !bytes[..6].SequenceEqual("NPCTBL"u8))
        {
            return null;
        }
        var count = BinaryPrimitives.ReadInt32LittleEndian(bytes[8..]);
        if (count < 0 || RowsAt + (long)count * RowSize != bytes.Length)
        {
            return null;
        }
        var rows = new List<PersonHours>();
        for (var i = 0; i < count; i++)
        {
            var row = bytes.Slice(RowsAt + i * RowSize, RowSize);
            var name = Text(row.Slice(NameAt, NameSize));
            if (name.Length == 0 || name == "-")
            {
                continue;
            }
            var bits = new StringBuilder();
            var at = BitsAt;
            foreach (var size in BitGroups)
            {
                if (bits.Length > 0)
                {
                    bits.Append('/');
                }
                for (var k = 0; k < size; k++)
                {
                    bits.Append(row[at++] != 0 ? '1' : '0');
                }
            }
            rows.Add(new(field, i, name, Text(row.Slice(ScriptAt, NameSize)), Flag(row, FromAt), Flag(row, UntilAt), bits.ToString()));
        }
        return rows;
    }

    private static int? Flag(ReadOnlySpan<byte> row, int at) =>
        BinaryPrimitives.ReadUInt16LittleEndian(row[at..]) is var v && v != 0xffff ? v : null;

    private static string Text(ReadOnlySpan<byte> bytes)
    {
        var end = bytes.IndexOf((byte)0);
        return Encoding.ASCII.GetString(end < 0 ? bytes : bytes[..end]);
    }
}
