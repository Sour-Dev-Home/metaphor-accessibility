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
        if (f.Areas.Count < 2)
        {
            yield break;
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
            yield break;
        }
        int? GroupOf(int? area) => area is { } a && group.ContainsKey(a) ? Root(a) : null;
        // The main floor is the biggest group that an arrival stands on, or the biggest when none does: not arrival
        // 0's, which may stand on a ledge (f_2000_002), nor a bigger side room no one arrives in (map 156's is bigger
        // than the corridor with its way on). Arrival counts aren't compared: cutscene places count as arrivals too.
        var first = groups.OrderByDescending(g => f.Arrivals.Any(a => GroupOf(a.Area) == g.Key))
            .ThenByDescending(g => g.Value.Sum(id => f.Areas.First(a => a.Id == id).Cells))
            .ThenBy(g => g.Value[0]).First().Key;
        // A marker over several unjoined steps is one place to reach: a group whose only reason is markers an earlier
        // such group already counted makes no line of its own (map 10's row 44 marker over four steps, #2232). A group
        // with an exit or an object on it counts for itself and hides none.
        var counted = new HashSet<FieldMarker>();
        foreach (var (root, ids) in groups.Where(g => g.Key != first).OrderBy(g => g.Value[0]))
        {
            var things = new List<string>();
            var exits = f.Volumes.Count(v => v.To is not null && GroupOf(v.Area) == root);
            if (exits > 0)
            {
                things.Add(Inv($"{exits} exits"));
            }
            // A marker counts on each group with ground of its own floor near it, the main floor's too: map 138's ledge
            // (#1580) is on one floor with the ground below it. A town marker past its exit marks the exit, not the
            // ground it lands on (map 7's #34, #2230).
            var markers = f.Objective.Where(m => OwnFloor(m, f).Any(a => GroupOf(a) == root) &&
                !f.Exits.Any(e => e.At is { } at && GuidanceChains.PastTheExit(f, m, at))).ToList();
            if (markers.Count > 0)
            {
                things.Add(Inv($"{markers.Count} markers"));
            }
            things.AddRange(f.Objects.Where(o => Worth.Contains(o.Kind) && GroupOf(o.Area) == root)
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
            var arrivals = f.Arrivals.Where(a => GroupOf(a.Area) == root).Select(a => a.Index).ToList();
            var joins = new List<string>();
            // One end on it is enough: a spot over a gap often has no walkable area under its start (map 143).
            joins.AddRange(f.Crossings.Where(c => (GroupOf(c.Area) == root) != (GroupOf(c.LandArea) == root))
                .Select(c => Inv($"action spot {c.Name} (kind {c.Kind}, {(GroupOf(c.Area) == root ? "from" : "onto")} it)")));
            // A ladder goes both ways; a row that is off joins nothing, and the flag that shuts it is named, not weighed.
            joins.AddRange((f.Ladders ?? []).Where(l => l.On && GroupOf(l.Area) is not null && GroupOf(l.TopArea) is not null &&
                    (GroupOf(l.Area) == root) != (GroupOf(l.TopArea) == root))
                .Select(l => Inv($"ladder {l.Id} ({(GroupOf(l.Area) == root ? "foot" : "top")} on it") +
                    (l.Until is { } until ? $", shut by {until})" : ")")));
            joins.AddRange(f.Objects.Where(o => o.Kind == PlacedObjects.Gimmick && GroupOf(o.Area) == root)
                .Select(o => $"gimmick {o.Name}"));
            var steps = f.Gaps.Where(g => !g.Crossable && !g.Wall && g.Rise > 0 &&
                ((GroupOf(g.From) == root) != (GroupOf(g.To) == root))).Select(g => g.Rise).ToList();
            if (steps.Count > 0)
            {
                joins.Add(Inv($"{steps.Count} steps or stairs, the lowest rising {steps.Min():0}"));
            }
            joins.AddRange(GuidanceMechanisms.Joins(mechanisms, f.Areas, a => GroupOf(a) == root));
            // A volume that moves the player to an arrival of the field's own map in another part (#2229: map 114's
            // corridor and engine room), counted only where a move leads out of that part again: a death plane, a
            // push-back stop or a one-off scene leaves the player where no move leads back, and joins nothing. Map
            // 114's way in starts on the door's own step, a part the walk map doesn't join to the corridor, so a rule
            // asking for a move straight back would join neither.
            var moves = f.Volumes.Where(v => v.Moves is not null)
                .Select(v => (v.Name, Position: v.Moves!.Value, Source: GroupOf(v.Area),
                    Target: f.Arrivals.Any(a => a.Index == v.Moves) ? GroupOf(f.Arrivals.First(a => a.Index == v.Moves).Area) : null))
                .Where(m => m.Source is not null && m.Target is not null && m.Source != m.Target)
                .ToList();
            joins.AddRange(moves.Where(m => (m.Source == root || m.Target == root) &&
                    moves.Any(back => back.Source == m.Target))
                .Select(m => Inv($"move {m.Name} (to arrival {m.Position}, {(m.Source == root ? "from" : "onto")} it)")));
            var holes = f.Gaps.Count(g => g.Hole && ((GroupOf(g.From) == root) != (GroupOf(g.To) == root)));
            if (holes > 0)
            {
                joins.Add(Inv($"{holes} narrow holes"));
            }
            var cells = ids.Sum(id => f.Areas.First(a => a.Id == id).Cells);
            yield return new(Inv($"areas {string.Join(" ", ids)} ({cells} cells") +
                (arrivals.Count > 0 ? Inv($", arrivals {string.Join(" ", arrivals)}") : "") +
                $"): {string.Join(", ", things)}; joined by {(joins.Count > 0 ? string.Join(", ", joins) : "none found")}",
                markersOnly ? markers : []);
        }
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
