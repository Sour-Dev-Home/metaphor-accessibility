using System.Globalization;

namespace Metaphor.FieldGeometry;

/// <summary>The guidance report's islands (#1869; #1580, #2021, #2054, #2057, #2102): a field's walkable areas grouped
/// by the gaps a player walks across (<c>crossable</c>), then each group other than the main floor that holds a way on,
/// a marker (on its own floor, where known), a chest, an examine point or a gimmick, with what may join it: an action spot from or onto it, a gimmick on it
/// (a lift or contraption), a step or stair (a gap that rises without a wall), or a narrow hole in level floor that a
/// route walks over with <c>field.routeCrossings</c> (#1580, #2082: map 169's stair head), and from the dungeon mechanisms
/// (#2192) a lift on it or an action spot landing beside it, a volume that moves the player within the map into a
/// part another move leaves (#2229), and a ladder with one end on it (#2345).
/// "none found" when nothing does.
/// </summary>
internal static class GuidanceIslands
{
    // The kinds of object worth reaching beside exits and markers: the ones a story step or a chest sends a player to.
    // Gather points and people are left out: they often stand on ledges the navmesh leaves as their own small area.
    private static readonly HashSet<string> Worth = new(StringComparer.Ordinal)
    {
        PlacedObjects.Chest, PlacedObjects.Examine, PlacedObjects.Gimmick,
    };

    public static IEnumerable<GuidanceIsland> Find(GuidanceField f, IReadOnlyList<GuidanceMechanism> mechanisms)
    {
        if (Group(f) is not { } walk)
        {
            yield break;
        }
        var (groupOf, groups, first) = (walk.Of, walk.Groups, walk.Main);
        // A marker over several unjoined steps is one place to reach: a group whose only reason is markers an earlier
        // such group already counted makes no line of its own (map 10's row 44 marker over four steps, #2232). A group
        // with an exit or an object on it counts for itself and hides none.
        var counted = new HashSet<FieldMarker>();
        foreach (var (root, ids) in groups.Where(g => g.Key != first).OrderBy(g => g.Value[0]))
        {
            var things = new List<string>();
            var exits = f.Volumes.Count(v => v.To is not null && groupOf(v.Area) == root);
            if (exits > 0)
            {
                things.Add(Inv($"{exits} exits"));
            }
            // A marker counts on each group with ground of its own floor near it, the main floor's too: map 138's ledge
            // (#1580) is on one floor with the ground below it. A town marker past its exit marks the exit, not the
            // ground it lands on (map 7's #34, #2230).
            var markers = f.Objective.Where(m => OwnFloor(m, f).Any(a => groupOf(a) == root) &&
                !f.Exits.Any(e => e.At is { } at && GuidanceChains.PastTheExit(f, m, at))).ToList();
            if (markers.Count > 0)
            {
                things.Add(Inv($"{markers.Count} markers"));
            }
            things.AddRange(f.Objects.Where(o => Worth.Contains(o.Kind) && groupOf(o.Area) == root)
                .GroupBy(o => o.Kind).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => Inv($"{g.Count()} {g.Key}")));
            if (things.Count == 0)
            {
                continue;
            }
            var markersOnly = things.Count == 1 && markers.Count > 0;
            if (markersOnly)
            {
                if (markers.All(counted.Contains))
                {
                    continue;
                }
                counted.UnionWith(markers);
            }
            var arrivals = f.Arrivals.Where(a => groupOf(a.Area) == root).Select(a => a.Index).ToList();
            var joins = Joins(f, mechanisms, walk, root);
            var cells = ids.Sum(id => f.Areas.First(a => a.Id == id).Cells);
            yield return new(Inv($"areas {string.Join(" ", ids)} ({cells} cells") +
                (arrivals.Count > 0 ? Inv($", arrivals {string.Join(" ", arrivals)}") : "") +
                $"): {string.Join(", ", things)}; joined by {(joins.Count > 0 ? string.Join(", ", joins) : "none found")}",
                markersOnly ? markers : []);
        }
    }

    /// <summary>The field's walkable areas grouped by the gaps a player walks across, and the main floor's group; null
    /// with fewer than two groups.</summary>
    public static WalkGroups? Group(GuidanceField f)
    {
        if (f.Areas.Count < 2)
        {
            return null;
        }
        var group = f.Areas.ToDictionary(a => a.Id, a => a.Id);
        int Root(int id)
        {
            while (group[id] != id)
            {
                id = group[id] = group[group[id]];
            }
            return id;
        }
        foreach (var gap in f.Gaps.Where(g => g.Crossable && group.ContainsKey(g.From) && group.ContainsKey(g.To)))
        {
            group[Root(gap.From)] = Root(gap.To);
        }
        var groups = f.Areas.GroupBy(a => Root(a.Id)).ToDictionary(g => g.Key, g => g.Select(a => a.Id).Order().ToList());
        if (groups.Count < 2)
        {
            return null;
        }
        var roots = f.Areas.ToDictionary(a => a.Id, a => Root(a.Id));
        int? groupOf(int? area) => area is { } a && roots.TryGetValue(a, out var r) ? r : null;
        // The main floor is the biggest group that an arrival stands on, or the biggest when none does: not arrival
        // 0's, which may stand on a ledge (f_2000_002), nor a bigger side room no one arrives in (map 156's is bigger
        // than the corridor with its way on). Arrival counts aren't compared: cutscene places count as arrivals too.
        var first = groups.OrderByDescending(g => f.Arrivals.Any(a => groupOf(a.Area) == g.Key))
            .ThenByDescending(g => g.Value.Sum(id => f.Areas.First(a => a.Id == id).Cells))
            .ThenBy(g => g.Value[0]).First().Key;
        return new(groupOf, groups, first);
    }

    /// <summary>What may join group <paramref name="root"/> of <paramref name="walk"/> to the rest of the field: action
    /// spots, ladders, gimmicks, steps or stairs, the dungeon mechanisms, moves within the map and narrow holes.</summary>
    public static List<string> Joins(GuidanceField f, IReadOnlyList<GuidanceMechanism> mechanisms, WalkGroups walk, int root)
    {
        var groupOf = walk.Of;
        var joins = new List<string>();
        // One end on it is enough: a spot over a gap often has no walkable area under its start (map 143).
        joins.AddRange(f.Crossings.Where(c => (groupOf(c.Area) == root) != (groupOf(c.LandArea) == root))
            .Select(c => Inv($"action spot {c.Name} (kind {c.Kind}, {(groupOf(c.Area) == root ? "from" : "onto")} it)")));
        // A ladder goes both ways; a row that is off joins nothing, and the flag that shuts it is named, not weighed.
        joins.AddRange((f.Ladders ?? []).Where(l => l.On && groupOf(l.Area) is not null && groupOf(l.TopArea) is not null &&
                (groupOf(l.Area) == root) != (groupOf(l.TopArea) == root))
            .Select(l => Inv($"ladder {l.Id} ({(groupOf(l.Area) == root ? "foot" : "top")} on it") +
                (l.Until is { } until ? $", shut by {until})" : ")")));
        joins.AddRange(f.Objects.Where(o => o.Kind == PlacedObjects.Gimmick && groupOf(o.Area) == root)
            .Select(o => $"gimmick {o.Name}"));
        var steps = f.Gaps.Where(g => !g.Crossable && !g.Wall && g.Rise > 0 &&
            ((groupOf(g.From) == root) != (groupOf(g.To) == root))).Select(g => g.Rise).ToList();
        if (steps.Count > 0)
        {
            joins.Add(Inv($"{steps.Count} steps or stairs, the lowest rising {steps.Min():0}"));
        }
        joins.AddRange(GuidanceMechanisms.Joins(mechanisms, f.Areas, a => groupOf(a) == root));
        // A volume that moves the player to an arrival of the field's own map in another part (#2229: map 114's
        // corridor and engine room), counted only where a move leads out of that part again: a death plane, a
        // push-back stop or a one-off scene leaves the player where no move leads back, and joins nothing. Map
        // 114's way in starts on the door's own step, a part the walk map doesn't join to the corridor, so a rule
        // asking for a move straight back would join neither.
        var moves = f.Volumes.Where(v => v.Moves is not null)
            .Select(v => (v.Name, Position: v.Moves!.Value, Source: groupOf(v.Area),
                Target: f.Arrivals.Any(a => a.Index == v.Moves) ? groupOf(f.Arrivals.First(a => a.Index == v.Moves).Area) : null))
            .Where(m => m.Source is not null && m.Target is not null && m.Source != m.Target)
            .ToList();
        joins.AddRange(moves.Where(m => (m.Source == root || m.Target == root) &&
                moves.Any(back => back.Source == m.Target))
            .Select(m => Inv($"move {m.Name} (to arrival {m.Position}, {(m.Source == root ? "from" : "onto")} it)")));
        var holes = f.Gaps.Count(g => g.Hole && ((groupOf(g.From) == root) != (groupOf(g.To) == root)));
        if (holes > 0)
        {
            joins.Add(Inv($"{holes} narrow holes"));
        }
        return joins;
    }

    // The areas near a marker on its own floor: with its floor known, those with ground from that floor's height up to
    // the next floor's, the lowest floor reaching down without limit (the mod aims it there, #2048); else all of them.
    private static IEnumerable<int> OwnFloor(FieldMarker m, GuidanceField f) => m.Floor is { } floor
        ? m.Areas.Where(id => f.Areas.Any(a => a.Id == id && (m.Lowest || a.Max.Y >= floor) && (m.FloorTop is not { } top || a.Min.Y < top)))
        : m.Areas;

    private static string Inv(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}

/// <summary>One island line: its detail, and the markers that are its only reason to be reached (none when an exit or
/// an object on it is a reason too), so the report can count it in their rows' chapter (#2232).</summary>
internal sealed record GuidanceIsland(string Detail, IReadOnlyList<FieldMarker> OnlyMarkers);

/// <summary>A field's walkable areas grouped by the gaps a player walks across: each area's group (<see cref="Of"/>,
/// null for no area or an unknown one), each group's areas, and the main floor's group.</summary>
internal sealed record WalkGroups(Func<int?, int?> Of, IReadOnlyDictionary<int, List<int>> Groups, int Main);
