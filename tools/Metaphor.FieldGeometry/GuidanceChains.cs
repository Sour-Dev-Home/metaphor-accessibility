using System.Globalization;
using System.Numerics;

namespace Metaphor.FieldGeometry;

/// <summary>The guidance report's chains (#1869, #2110, #2186): a town's way by exits to its dungeon with a step no
/// marker or waypoint marks.</summary>
internal static class GuidanceChains
{
    // The town fields (a field mission marker, kind 4) whose shortest way by exits to a dungeon field (kind 5) of
    // their chapter or a later one has a step with no marker by its exit, by town, with the dungeon's chapter: a town
    // is placed in the first chapter that visits it, its dungeon may come later (#2110's town is chapter 1's, its
    // dungeon chapter 2's).
    // A way marked at every step, to any floor of the dungeon (a field sharing its dungeon number with one that has a
    // dungeon marker), is no chain: towns 1 to 3 lead on row 16 to map 157 by #2110's waypoints, not to map 156 by
    // the row 11 event's exit.
    public static Dictionary<string, (string Detail, int Chapter)> Find(IReadOnlyDictionary<string, GuidanceField> fields,
        IReadOnlyDictionary<string, int> chapters, ILookup<string, GuidanceReport.Waypoint> waypoints)
    {
        var found = new Dictionary<string, (string, int)>(StringComparer.Ordinal);
        var dungeons = DungeonPrefixes(fields.Values);
        bool Marked(GuidanceField from, (string Name, Vector3? At, string To) e) => e.At is { } at &&
            (from.Objective.Any(m => Across(m.X, m.Z, at) <= GuidanceReport.ByTheWay || PastTheExit(from, m, at)) ||
            waypoints[from.Name].Any(w => Across(w.X, w.Z, at) <= GuidanceReport.ByTheWay));
        foreach (var town in fields.Values.Where(f => chapters.ContainsKey(f.Name) && f.Objective.Any(m => m.Kind == 4)))
        {
            var chapter = chapters[town.Name];
            bool IsDungeon(string name) => name != town.Name && chapters.TryGetValue(name, out var c) && c >= chapter &&
                fields.ContainsKey(name) && dungeons.Contains(GuidanceReport.Prefix(name)) && GuidanceReport.Prefix(name) != GuidanceReport.Prefix(town.Name);
            if (Reaches(town.Name, IsDungeon, (from, e) => Marked(from, e)) is not null)
            {
                continue;
            }
            var before = new Dictionary<string, string?>(StringComparer.Ordinal) { [town.Name] = null };
            var queue = new Queue<string>([town.Name]);
            string? reached = null;
            while (queue.Count > 0 && reached is null)
            {
                var at = queue.Dequeue();
                foreach (var next in fields.TryGetValue(at, out var f) ? f.Exits.Select(e => e.To).Distinct().Order(StringComparer.Ordinal) : Enumerable.Empty<string>())
                {
                    if (before.TryAdd(next, at))
                    {
                        if (IsDungeon(next))
                        {
                            reached = next;
                            break;
                        }
                        queue.Enqueue(next);
                    }
                }
            }
            if (reached is null)
            {
                continue;
            }
            var path = new List<string>();
            for (var step = reached; step is not null; step = before[step])
            {
                path.Insert(0, step);
            }
            // Each step's exits toward the next field, and whether an objective marker stands by one.
            var bare = new List<string>();
            for (var i = 0; i < path.Count - 1; i++)
            {
                var from = fields[path[i]];
                var ways = from.Exits.Where(e => e.To == path[i + 1] && e.At is not null).ToList();
                if (!ways.Any(e => Marked(from, e)))
                {
                    bare.Add($"{path[i]} ({string.Join(" ", ways.Select(e => e.Name).DefaultIfEmpty("no placed exit"))})");
                }
            }
            if (bare.Count > 0)
            {
                found[town.Name] = (Inv($"to {reached} over {path.Count - 1} exits ({string.Join(" > ", path)}); no marker by the way on at {string.Join(", ", bare)}"),
                    chapters[reached]);
            }
        }
        return found;

        // The first dungeon field a breadth-first walk over the steps that pass reaches, or null.
        string? Reaches(string start, Func<string, bool> goal, Func<GuidanceField, (string Name, Vector3? At, string To), bool> pass)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal) { start };
            var queue = new Queue<string>([start]);
            while (queue.Count > 0)
            {
                var from = fields[queue.Dequeue()];
                foreach (var next in from.Exits.Where(e => pass(from, e)).Select(e => e.To).Distinct().Order(StringComparer.Ordinal))
                {
                    if (goal(next))
                    {
                        return next;
                    }
                    if (fields.ContainsKey(next) && seen.Add(next))
                    {
                        queue.Enqueue(next);
                    }
                }
            }
            return null;
        }
    }

    // The dungeon numbers (f_<a>_*) of the fields with a dungeon marker (kind 5).
    public static HashSet<string> DungeonPrefixes(IEnumerable<GuidanceField> fields) =>
        fields.Where(f => f.Objective.Any(m => m.Kind == 5)).Select(f => GuidanceReport.Prefix(f.Name)).ToHashSet(StringComparer.Ordinal);

    // Whether a marker off the walkable ground stands within PastExit of one of the field's exits: past the doorway it
    // leads through. Only on a dungeon's floors: a town has exits everywhere.
    public static bool PastAnExit(GuidanceField f, FieldMarker m) =>
        f.Exits.Any(e => e.At is { } at && Across(m.X, m.Z, at) <= GuidanceReport.PastExit);

    // Whether a marker off the walkable ground stands within PastExit of a door whose lock, or whose ending of the
    // dungeon, the mechanisms file reads: past the door it leads through, as past an exit. Map 219's #60 stands 956
    // units past door10, whose script ends the warship (#2345, docs/findings/chapter7-story-steps-static.md); map 574's
    // #83, 1,702 past door_0002, which ends the dungeon by SeqCallCalendar. A door no script of which is read stays a line.
    public static bool PastALockedDoor(IEnumerable<GuidanceMechanism> mechanisms, FieldMarker m) =>
        mechanisms.Any(d => d.Kind is DungeonMechanisms.Lock or DungeonMechanisms.End && d.At is { } at && Across(m.X, m.Z, at) <= GuidanceReport.PastExit);

    // Whether a field mission marker (kind 4) stands past the exit at `at`: within PastTownExit of it, and on the line
    // from the field's arrival nearest the exit (where the game sets the player down coming back through it) on through
    // the exit, within PastExitCone of it. The second town's markers stand at a cosine of 0.96 to 1.00; the runner's,
    // beside an arrival 105 units from its exit, at -0.07 (#2230).
    public static bool PastTheExit(GuidanceField f, FieldMarker m, Vector3 at)
    {
        var out_ = Across(m.X, m.Z, at);
        if (m.Kind != 4 || out_ > GuidanceReport.PastTownExit || out_ == 0 || f.Arrivals.Count == 0)
        {
            return false;
        }
        var arrival = f.Arrivals.MinBy(a => Across(a.At.X, a.At.Z, at)).At;
        var into = Across(at.X, at.Z, arrival);
        if (into == 0)
        {
            return false;
        }
        var cos = (((at.X - arrival.X) * (m.X - at.X)) + ((at.Z - arrival.Z) * (m.Z - at.Z))) / (into * out_);
        return cos >= PastExitCone;
    }

    // The least cosine between the way in through an exit and the way on to a marker past it (a judgement).
    private const float PastExitCone = 0.9f;

    private static float Across(float x, float z, Vector3 at) => MathF.Sqrt(((x - at.X) * (x - at.X)) + ((z - at.Z) * (z - at.Z)));

    private static string Inv(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
