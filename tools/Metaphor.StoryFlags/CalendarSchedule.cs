using System.Globalization;
using Metaphor.Features.Field;

namespace Metaphor.StoryFlags;

/// <summary>What one slot of one day's scheduler function does (#2190): its scene ids, the flags it turns on and off,
/// a day limit it sets (<c>set_day_limit(10)</c>), the map positions it places the player at, and its other calls by
/// name. <see cref="Script"/> is the scheduler script's name without its extension (<c>schedule_01_06</c>).
/// <see cref="LoadsField"/>: it loads a field, itself or through its script's own functions (#1871), which ends the
/// scheduler's run of slots (docs/findings/calendar-time-movers-static.md).</summary>
public sealed record ScheduleSlot(
    string Script, int Day, int Slot, IReadOnlyList<string> Events, IReadOnlyList<int> On, IReadOnlyList<int> Off,
    int? DayLimit, IReadOnlyList<string> Places, IReadOnlyList<string> Calls, bool LoadsField = false);

/// <summary>One placed person's row of a field's people table (<c>layout/npc/f_*.npctbl</c>) with the bytes the
/// calendar gates it by (#2190, #2209): <see cref="Field"/>, the row's index, its placed name and script, the flag pair
/// at <c>+0x12</c> and <c>+0x14</c> (null when <c>0xffff</c>), and the eleven 0-or-1 bytes from <c>+0x7e</c>: day and
/// night (<c>10</c> is <c>asa</c> to <c>yugata</c> only), the five weekdays, and four weather groups. The engine's
/// loader and test prove the groups (<see cref="PeopleTable"/>; docs/findings/people-placements-static.md).</summary>
public sealed record PersonHours(
    string Field, int Row, string Name, string Script, int? From, int? Until, string DayNight, string Weekdays, string Weather);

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
    public const int RowSize = PeopleTable.RowSize, RowsAt = PeopleTable.RowsAt;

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
        var loaders = FieldLoaders(functions);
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
                [.. calls.Select(c => c.Name).Where(n => !n.StartsWith('_') && !Held.Contains(n)).Distinct(StringComparer.Ordinal)],
                loaders.Contains(f.Name!)));
        }
        return [.. slots.OrderBy(s => s.Day).ThenBy(s => s.Slot)];
    }

    /// <summary>The functions of a script that load a field: they call a <c>Func_CallField_</c> or
    /// <c>SeqCallField_</c> function, or one of the script's own functions that does. One that asks
    /// <c>FldMorningIsNeed()</c> (<c>commonTraverlTerm_asa</c>) loads only when a morning event waits, a state of the
    /// running game the static data doesn't hold, so it doesn't count ([NEEDS VERIFICATION] that none waits).</summary>
    public static IReadOnlySet<string> FieldLoaders(IReadOnlyList<SquirrelFunction> functions)
    {
        ArgumentNullException.ThrowIfNull(functions);
        var called = functions.Where(f => f.Name is not null)
            .Select(f => (Name: f.Name!, Calls: CalendarConditions.Calls(f).Select(c => c.Name).ToHashSet(StringComparer.Ordinal)))
            .Where(f => !f.Calls.Contains("FldMorningIsNeed"))
            .ToList();
        var loaders = new HashSet<string>(StringComparer.Ordinal);
        for (var grew = true; grew;)
        {
            grew = false;
            foreach (var (name, calls) in called.Where(f => !loaders.Contains(f.Name)))
            {
                if (calls.Any(c => c.StartsWith("Func_CallField", StringComparison.Ordinal) ||
                    c.StartsWith("SeqCallField", StringComparison.Ordinal) || loaders.Contains(c)))
                {
                    grew = loaders.Add(name) || grew;
                }
            }
        }
        return loaders;
    }

    /// <summary>A people table's rows that name a person, or null when the bytes aren't a people table.</summary>
    public static IReadOnlyList<PersonHours>? People(string field, ReadOnlySpan<byte> bytes) =>
        PeopleTable.Rows(field, bytes)?.Select(r =>
            new PersonHours(r.Field, r.Row, r.Name, r.Script, r.From, r.Until, r.DayNight, r.Weekdays, r.Weather)).ToList();
}
