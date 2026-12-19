namespace Metaphor.StoryFlags;

/// <summary>An objective row and what ends it (#1870): <see cref="Starts"/> is the row's own flag (the field objective
/// table's <c>u16</c> at <c>+0x20</c>), <see cref="EndedBy"/> the next row's, null for the last row, and
/// <see cref="Setters"/> every event that sets it. The objective shown is the row of the highest set flag
/// (docs/findings/field-map-and-objective-tables-static.md; <c>MissionLine</c>, <c>MainMissionFlags.CurrentIndex</c>),
/// so a row ends when any later row starts: when no event sets the next row's flag, <see cref="Later"/> is the first
/// later row's flag some event sets, and <see cref="Setters"/> are its setters.</summary>
public sealed record RowSetter(int Row, int Starts, int? EndedBy, IReadOnlyList<StoryEvent> Setters, int? Later = null);

/// <summary>The flags the row setters need, on or off: those some event sets, and those none does (explicit unknowns:
/// set by an unknown setter, by the engine, or never).</summary>
public sealed record NeededFlags(IReadOnlyDictionary<int, int> Set, IReadOnlyList<int> Unset);

/// <summary>Finds each objective row's setters among the story events.</summary>
public static class RowSetters
{
    /// <summary>Rows <paramref name="first"/> to <paramref name="last"/> of the table whose flags are
    /// <paramref name="rowFlags"/> (row n is index n).</summary>
    public static IReadOnlyList<RowSetter> For(IReadOnlyList<int> rowFlags, IReadOnlyList<StoryEvent> events, int first,
        int last)
    {
        ArgumentNullException.ThrowIfNull(rowFlags);
        ArgumentNullException.ThrowIfNull(events);
        var setters = SettersByFlag(events);
        var rows = new List<RowSetter>();
        for (var row = Math.Max(0, first); row <= Math.Min(last, rowFlags.Count - 1); row++)
        {
            int? ends = row + 1 < rowFlags.Count ? rowFlags[row + 1] : null;
            if (ends is { } f && setters.TryGetValue(f, out var list))
            {
                rows.Add(new(row, rowFlags[row], ends, list));
                continue;
            }
            var later = rowFlags.Skip(row + 2).Cast<int?>().FirstOrDefault(l => setters.ContainsKey(l!.Value));
            rows.Add(new(row, rowFlags[row], ends, later is { } l ? setters[l] : [], later));
        }
        return rows;
    }

    /// <summary>Rows <paramref name="first"/> to the table's last, the end of the game (#2226).</summary>
    public static IReadOnlyList<RowSetter> ToEnd(IReadOnlyList<int> rowFlags, IReadOnlyList<StoryEvent> events, int first)
    {
        ArgumentNullException.ThrowIfNull(rowFlags);
        return For(rowFlags, events, first, rowFlags.Count - 1);
    }

    /// <summary><see cref="AlsoSet(IReadOnlyList{StoryEvent}, int, int)"/> from the first of <paramref name="rows"/>'
    /// flags to the last's; empty with no rows.</summary>
    public static IReadOnlyList<int> AlsoSet(IReadOnlyList<StoryEvent> events, IReadOnlyList<RowSetter> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        return rows.Count == 0 ? [] : AlsoSet(events, rows[0].Starts, rows[^1].Starts);
    }

    /// <summary>Whether the game's data proves how <paramref name="row"/> ends (#2226): <c>proven</c> when an event that
    /// sets the next row's own flag has a place (a field's object) or a calendar slot; <c>guessed</c> when the row ends
    /// only through a later row's flag, only through unplaced calls, or by no event at all, and for the table's last
    /// row.</summary>
    public static string Proof(RowSetter row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return row.EndedBy is not null && row.Later is null && row.Setters.Any(e => e.Place is not null || e.Node.When is not null)
            ? "proven"
            : "guessed";
    }

    /// <summary>The flags the rows' setters need on or off, each with how many events set it, or listed as unset.
    /// </summary>
    public static NeededFlags Needed(IReadOnlyList<RowSetter> rows, IReadOnlyList<StoryEvent> events)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var setters = SettersByFlag(events);
        var needed = rows.SelectMany(r => r.Setters).SelectMany(e => e.Node.Needs.Concat(e.Node.NeedsOff)).Distinct().Order();
        var set = new SortedDictionary<int, int>();
        var unset = new List<int>();
        foreach (var flag in needed)
        {
            if (setters.TryGetValue(flag, out var list))
            {
                set[flag] = list.Count;
            }
            else
            {
                unset.Add(flag);
            }
        }
        return new(set, unset);
    }

    /// <summary>Every flag set by an event that also sets a flag from <paramref name="from"/> to <paramref name="to"/>
    /// (the chapter's story flags), the ones in the range included: what a playthrough log watches for those events,
    /// sorted.</summary>
    public static IReadOnlyList<int> AlsoSet(IReadOnlyList<StoryEvent> events, int from, int to)
    {
        ArgumentNullException.ThrowIfNull(events);
        return [.. events.Where(e => e.Node.Sets.Any(f => f >= from && f <= to)).SelectMany(e => e.Node.Sets).Distinct().Order()];
    }

    /// <summary>The flags any event tests (needs on or off) that no event sets: validation (a)'s global count.</summary>
    public static IReadOnlyList<int> TestedUnset(IReadOnlyList<StoryEvent> events)
    {
        var setters = SettersByFlag(events);
        return [.. events.SelectMany(e => e.Node.Needs.Concat(e.Node.NeedsOff)).Distinct().Where(f => !setters.ContainsKey(f)).Order()];
    }

    private static Dictionary<int, List<StoryEvent>> SettersByFlag(IReadOnlyList<StoryEvent> events)
    {
        ArgumentNullException.ThrowIfNull(events);
        var setters = new Dictionary<int, List<StoryEvent>>();
        foreach (var e in events)
        {
            foreach (var flag in e.Node.Sets.Distinct())
            {
                if (!setters.TryGetValue(flag, out var list))
                {
                    setters[flag] = list = [];
                }
                list.Add(e);
            }
        }
        return setters;
    }
}
