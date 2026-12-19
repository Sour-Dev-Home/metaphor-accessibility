using System.Globalization;

namespace Metaphor.FieldGeometry;

/// <summary>The guidance report's islands (#1869; #1580, #2021, #2054, #2057, #2102): a field's walkable areas grouped
/// by the gaps a player walks across (<c>crossable</c>), then each group other than the biggest that holds a way on,
/// a marker, a chest, an examine point or a gimmick, with what may join it: an action spot from or onto it, a gimmick on it
/// (a lift or contraption), or a step or stair (a gap that rises without a wall). "none found" when nothing does.
/// </summary>
internal static class GuidanceIslands
{
    // The kinds of object worth reaching beside exits and markers: the ones a story step or a chest sends a player to.
    // Gather points and people are left out: they often stand on ledges the navmesh leaves as their own small area.
    private static readonly HashSet<string> Worth = new(StringComparer.Ordinal)
    {
        PlacedObjects.Chest, PlacedObjects.Examine, PlacedObjects.Gimmick,
    };

    public static IEnumerable<string> Find(GuidanceField f)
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
        // The main floor is the biggest group, not arrival 0's: arrival 0 may stand on a ledge (f_2000_002).
        var first = groups.OrderByDescending(g => g.Value.Sum(id => f.Areas.First(a => a.Id == id).Cells))
            .ThenBy(g => g.Value[0]).First().Key;
        foreach (var (root, ids) in groups.Where(g => g.Key != first).OrderBy(g => g.Value[0]))
        {
            var things = new List<string>();
            var exits = f.Volumes.Count(v => v.To is not null && GroupOf(v.Area) == root);
            if (exits > 0)
            {
                things.Add(Inv($"{exits} exits"));
            }
            var markers = f.Objective.Count(m => m.Areas.Any(a => GroupOf(a) == root));
            if (markers > 0)
            {
                things.Add(Inv($"{markers} markers"));
            }
            things.AddRange(f.Objects.Where(o => Worth.Contains(o.Kind) && GroupOf(o.Area) == root)
                .GroupBy(o => o.Kind).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => Inv($"{g.Count()} {g.Key}")));
            if (things.Count == 0)
            {
                continue;
            }
            var arrivals = f.Arrivals.Where(a => GroupOf(a.Area) == root).Select(a => a.Index).ToList();
            var joins = new List<string>();
            // One end on it is enough: a spot over a gap often has no walkable area under its start (map 143).
            joins.AddRange(f.Crossings.Where(c => (GroupOf(c.Area) == root) != (GroupOf(c.LandArea) == root))
                .Select(c => Inv($"action spot {c.Name} (kind {c.Kind}, {(GroupOf(c.Area) == root ? "from" : "onto")} it)")));
            joins.AddRange(f.Objects.Where(o => o.Kind == PlacedObjects.Gimmick && GroupOf(o.Area) == root)
                .Select(o => $"gimmick {o.Name}"));
            var steps = f.Gaps.Where(g => !g.Crossable && !g.Wall && g.Rise > 0 &&
                ((GroupOf(g.From) == root) != (GroupOf(g.To) == root))).Select(g => g.Rise).ToList();
            if (steps.Count > 0)
            {
                joins.Add(Inv($"{steps.Count} steps or stairs, the lowest rising {steps.Min():0}"));
            }
            var cells = ids.Sum(id => f.Areas.First(a => a.Id == id).Cells);
            yield return Inv($"areas {string.Join(" ", ids)} ({cells} cells") +
                (arrivals.Count > 0 ? Inv($", arrivals {string.Join(" ", arrivals)}") : "") +
                $"): {string.Join(", ", things)}; joined by {(joins.Count > 0 ? string.Join(", ", joins) : "none found")}";
        }
    }

    private static string Inv(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
