using System.Globalization;
using System.Numerics;
using System.Text.Json;

namespace Metaphor.FieldGeometry;

/// <summary>One likely guidance problem on field <paramref name="Field"/> (in chapter <paramref name="Chapter"/> when
/// known): which <paramref name="Check"/> found it and what it saw.</summary>
public sealed record GuidanceLine(string Field, IReadOnlyList<int> Maps, int? Chapter, string Check, string Detail)
{
    /// <inheritdoc/>
    public override string ToString() => $"{Check} {Field}: {Detail}";
}

/// <summary>The repository's files the guidance report reads: every world model file by field, and the hand-made
/// objective data (<c>data/objectives/waypoints.json</c>, <c>story-triggers.json</c>, <c>row-setters.json</c>), area
/// descriptions (<c>data/fields/area-descriptions.json</c>) and each chapter's objective rows
/// (<c>data/objectives/chapters.json</c>) that say which chapter a field is in; and the calendar's
/// script conditions (<c>data/calendar/time-gates.json</c>, #2190) when there.</summary>
public sealed record GuidanceInputs(IReadOnlyDictionary<string, string> Models, string Waypoints, string Descriptions,
    string? StoryTriggers, string? RowSetters, string? ChapterRows = null, string? TimeGates = null);

/// <summary>Likely guidance problems from the world model, before a player meets them (#1869, the guidance report;
/// docs/findings/world-model-guidance-report-static.md). Each check flags a class of problem chapter 1 hit; a flag
/// is a place to look, not a proven fault. Reads only the repository's JSON.</summary>
public static class GuidanceReport
{
    /// <summary>A field with exits to other fields and no objective marker (#1215, #1407, #2022, #2023).</summary>
    public const string NoMarker = "no-marker";

    /// <summary>An objective marker over more than one floor level: it has no height (#2048).</summary>
    public const string FlatMarker = "flat-marker";

    /// <summary>An objective marker with no walkable ground under it (#2049, #1871).</summary>
    public const string MarkerOffGround = "marker-off-ground";

    /// <summary>A waypoint with no guidance feature within reach: short of the exit, or between things (#2049).</summary>
    public const string WaypointFar = "waypoint-far";

    /// <summary>A waypoint outside every walkable area's box (#1871).</summary>
    public const string WaypointOffGround = "waypoint-off-ground";

    /// <summary>Walkable ground with no walk link to where the player arrives, and what may join it (#1580, #2021,
    /// #2054, #2057, #2102).</summary>
    public const string Island = "island";

    /// <summary>A town field whose shortest way by exits to a dungeon of its chapter or a later one has a step with no
    /// objective marker by its exit (#2110), counted in the dungeon's chapter.</summary>
    public const string Chain = "chain";

    /// <summary>A door the guidance leads through whose open or shut state isn't in the files (#2056, #2109).</summary>
    public const string DoorCheck = "door-check";

    /// <summary>A door in a chapter's field whose script tests the calendar's time, weekday, day or weather, so it may
    /// be shut in some slots (#2109, #2190): its conditions from <c>data/calendar/time-gates.json</c>.</summary>
    public const string DoorTime = "door-time";

    /// <summary>A navmesh big enough to have hit the route search's old limit (#2035, #2040).</summary>
    public const string Large = "large";

    /// <summary>The checks in report order.</summary>
    public static IReadOnlyList<string> Checks { get; } =
        [NoMarker, FlatMarker, MarkerOffGround, WaypointFar, WaypointOffGround, Island, Chain, DoorCheck, DoorTime, Large];

    /// <summary>How near across the ground a feature must stand to explain a waypoint: the chapter score's reach.</summary>
    public const float Reach = ChapterScore.Reach;

    /// <summary>How near across the ground a marker must stand to an exit to mark the way on through it: twice the
    /// chapter score's reach, since a town marker may stand before the building it marks (a judgement).</summary>
    public const float ByTheWay = 2 * ChapterScore.Reach;

    /// <summary>The cell count the route search stopped at before #2035.</summary>
    public const int LargeCells = 200_000;

    // How far a waypoint may lie outside an area's box, across (the builder's 8 cells of 20) and up or down.
    private const float BoxAcross = 160;
    private const float BoxUp = FieldGeometryBuilder.AreaVertical;

    /// <summary>The calendar conditions of the door scripts' functions (<c>door/door_0011_001</c>, <c>INN01_KING02</c>),
    /// each condition's tests joined by "and" (or "and/or" when an <c>||</c> is among them), from <c>time-gates.json</c>'s lines (#2190).</summary>
    public static IReadOnlyDictionary<(string Script, string Function), List<string>> DoorGates(string? timeGates)
    {
        var gates = new Dictionary<(string, string), List<string>>();
        if (timeGates is null)
        {
            return gates;
        }
        using var d = JsonDocument.Parse(timeGates);
        foreach (var g in d.RootElement.GetProperty("gates").EnumerateArray())
        {
            var script = g.GetProperty("script").GetString() ?? "";
            if (!script.StartsWith("door/", StringComparison.Ordinal))
            {
                continue;
            }
            // An || joins some of the tests, which ones the calendar data doesn't say (#2190).
            var join = g.GetProperty("any").GetBoolean() ? " and/or " : " and ";
            var key = (script, g.GetProperty("function").GetString() ?? "");
            if (!gates.TryGetValue(key, out var list))
            {
                gates[key] = list = [];
            }
            list.Add(string.Join(join, g.GetProperty("tests").EnumerateArray().Select(t => t.GetString())));
        }
        return gates;
    }

    // A field's door script, as the calendar data names it: f_0011_001's is door/door_0011_001.
    private static (string, string) DoorScript(string field, string door) =>
        ("door/door_" + (field.StartsWith("f_", StringComparison.Ordinal) ? field[2..] : field), door);

    /// <summary>The chapter of each field the inputs place, the lowest when several do: the area descriptions'
    /// chapters, then the waypoints, the row setters and the story triggers by their objective row's chapter in
    /// <see cref="GuidanceInputs.ChapterRows"/> (a waypoint's own <c>chapter</c> first; a trigger by the row it fires
    /// in, the row whose start flag is the last at or below the flag before its step). A row no chapter lists places
    /// nothing; with no chapter rows at all, every row is chapter 1's. A field sharing its dungeon number
    /// (<c>f_&lt;a&gt;_*</c>) with a placed field that has a dungeon marker (kind 5) joins that chapter: the floors of
    /// one dungeon.</summary>
    public static IReadOnlyDictionary<string, int> Chapters(GuidanceInputs inputs)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        var chapters = new Dictionary<string, int>(StringComparer.Ordinal);
        using (var d = JsonDocument.Parse(inputs.Descriptions))
        {
            foreach (var c in d.RootElement.GetProperty("chapters").EnumerateArray())
            {
                foreach (var m in c.GetProperty("maps").EnumerateArray())
                {
                    Place(m.GetProperty("field").GetString() ?? "", c.GetProperty("chapter").GetInt32());
                }
            }
        }
        var rows = RowChapters(inputs.ChapterRows);
        int? ChapterOf(int row) => rows is null ? 1 : rows.TryGetValue(row, out var c) ? c : null;
        void Place(string field, int? chapter)
        {
            if (chapter is { } c && (!chapters.TryGetValue(field, out var had) || c < had))
            {
                chapters[field] = c;
            }
        }
        foreach (var w in Waypoints(inputs.Waypoints))
        {
            Place(w.Field, w.Chapter ?? ChapterOf(w.Row));
        }
        var starts = new List<(int Flag, int Row)>();
        foreach (var (row, start, fields) in RowSetters(inputs.RowSetters))
        {
            starts.Add((start, row));
            foreach (var field in fields)
            {
                Place(field, ChapterOf(row));
            }
        }
        foreach (var (field, step) in Triggers(inputs.StoryTriggers))
        {
            var row = starts.Where(s => s.Flag <= step - 1).OrderBy(s => s.Flag).Select(s => (int?)s.Row).LastOrDefault();
            Place(field, row is { } r ? ChapterOf(r) : rows is null ? 1 : null);
        }
        var dungeons = inputs.Models.OrderBy(m => m.Key, StringComparer.Ordinal)
            .Where(m => m.Value.Contains("\"markers\"", StringComparison.Ordinal))
            .Select(m => GuidanceField.Parse(m.Value)).Where(f => f.Markers.Any(x => x.Kind == 5)).ToList();
        foreach (var (prefix, chapter) in dungeons.Where(f => chapters.ContainsKey(f.Name))
            .Select(f => (Prefix(f.Name), chapters[f.Name])).Distinct().ToList())
        {
            foreach (var f in inputs.Models.Keys.Order(StringComparer.Ordinal).Where(k => Prefix(k) == prefix))
            {
                chapters.TryAdd(f, chapter);
            }
        }
        return chapters;
    }

    /// <summary>Every check over every field, fields in name order.</summary>
    public static IReadOnlyList<GuidanceLine> Build(GuidanceInputs inputs)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        var chapters = Chapters(inputs);
        var fields = inputs.Models.OrderBy(m => m.Key, StringComparer.Ordinal)
            .Select(m => GuidanceField.Parse(m.Value)).ToDictionary(f => f.Name, StringComparer.Ordinal);
        var waypoints = Waypoints(inputs.Waypoints).ToLookup(w => w.Field, StringComparer.Ordinal);
        var triggers = FieldsNamed(inputs.StoryTriggers, "triggers", null).ToLookup(f => f, StringComparer.Ordinal);
        var chains = Chains(fields, chapters);
        var gates = DoorGates(inputs.TimeGates);
        var lines = new List<GuidanceLine>();
        foreach (var f in fields.Values)
        {
            int? chapter = chapters.TryGetValue(f.Name, out var c) ? c : null;
            void Add(string check, string detail, int? into = null) => lines.Add(new(f.Name, f.Maps, into ?? chapter, check, detail));
            var exits = f.Exits.ToList();
            if (exits.Count > 0 && !f.Objective.Any())
            {
                Add(NoMarker, Inv($"{exits.Count} exits to {exits.Select(e => e.To).Distinct().Count()} fields, no marker; ") +
                    Inv($"{triggers[f.Name].Count()} story triggers, {waypoints[f.Name].Count()} waypoints"));
            }
            foreach (var m in f.Objective.Where(m => m.Levels > 1))
            {
                Add(FlatMarker, Inv($"kind {m.Kind} #{m.Index} at ({m.X:0}, {m.Z:0}) near {m.Levels} levels, areas {string.Join(" ", m.Areas)}"));
            }
            foreach (var m in f.Objective.Where(m => !m.Ground && f.Cells > 0))
            {
                Add(MarkerOffGround, Inv($"kind {m.Kind} #{m.Index} at ({m.X:0}, {m.Z:0}): no walkable ground within {FieldMarkers.GroundReach:0}"));
            }
            foreach (var w in waypoints[f.Name])
            {
                if (Nearest(Features(f), w.X, w.Z) is { } near && near.Distance > Reach)
                {
                    var exit = Nearest(exits.Where(e => e.At is not null).Select(e => ($"{e.Name} to {e.To}", e.At!.Value)), w.X, w.Z);
                    Add(WaypointFar, Inv($"row {w.Row} at ({w.X:0}, {w.Z:0}): nearest {near.Label} at {near.Distance:0}") +
                        (exit is { } x ? Inv($"; nearest exit {x.Label} at {x.Distance:0}") : ""));
                }
                if (w.Y is { } y && f.Areas.Count > 0 && !f.Areas.Any(a => w.X >= a.Min.X - BoxAcross &&
                    w.X <= a.Max.X + BoxAcross && w.Z >= a.Min.Z - BoxAcross && w.Z <= a.Max.Z + BoxAcross &&
                    y >= a.Min.Y - BoxUp && y <= a.Max.Y + BoxUp))
                {
                    Add(WaypointOffGround, Inv($"row {w.Row} at ({w.X:0}, {y:0}, {w.Z:0}) is outside every walkable area"));
                }
            }
            foreach (var island in GuidanceIslands.Find(f))
            {
                Add(Island, island);
            }
            if (chains.TryGetValue(f.Name, out var chain))
            {
                Add(Chain, chain.Detail, chain.Chapter);
            }
            if (chapter is not null)
            {
                foreach (var door in f.Doors.Where(d => d.To is { } to && to != f.Name && fields.TryGetValue(to, out var into) &&
                    (into.Objective.Any() || waypoints[to].Any())))
                {
                    Add(DoorCheck, $"{door.Name} to {door.To}, which has a marker or waypoint: whether it can be shut isn't in the files");
                }
                foreach (var door in f.Doors)
                {
                    if (gates.TryGetValue(DoorScript(f.Name, door.Name), out var tests))
                    {
                        Add(DoorTime, $"{door.Name} to {door.To ?? "no field"}: its script tests {string.Join("; ", tests)}");
                    }
                }
            }
            if (f.Cells > LargeCells)
            {
                Add(Large, Inv($"{f.Cells} cells, the largest area {f.Areas.Select(a => a.Cells).DefaultIfEmpty().Max()}"));
            }
        }
        return lines;
    }

    // The town fields (a field mission marker, kind 4) whose shortest way by exits to a dungeon field (kind 5) of
    // their chapter or a later one has a step with no marker by its exit, by town, with the dungeon's chapter: a town
    // is placed in the first chapter that visits it, its dungeon may come later (#2110's town is chapter 1's, its
    // dungeon chapter 2's).
    private static Dictionary<string, (string Detail, int Chapter)> Chains(IReadOnlyDictionary<string, GuidanceField> fields,
        IReadOnlyDictionary<string, int> chapters)
    {
        var found = new Dictionary<string, (string, int)>(StringComparer.Ordinal);
        foreach (var town in fields.Values.Where(f => chapters.ContainsKey(f.Name) && f.Objective.Any(m => m.Kind == 4)))
        {
            var chapter = chapters[town.Name];
            bool IsDungeon(string name) => chapters.TryGetValue(name, out var c) && c >= chapter &&
                fields.TryGetValue(name, out var f) && f.Objective.Any(m => m.Kind == 5);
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
                if (!ways.Any(e => from.Objective.Any(m =>
                    MathF.Sqrt(((m.X - e.At!.Value.X) * (m.X - e.At.Value.X)) + ((m.Z - e.At.Value.Z) * (m.Z - e.At.Value.Z))) <= ByTheWay)))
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
    }

    // The things a waypoint can mean: volumes, doors, arrivals, action spots and objects other than props and enemy spawns.
    private static IEnumerable<(string Label, Vector3 At)> Features(GuidanceField f) =>
        f.Volumes.Select(v => ($"volume {v.Name}", v.At))
            .Concat(f.Doors.Where(d => d.At is not null).Select(d => ($"door {d.Name}", d.At!.Value)))
            .Concat(f.Arrivals.Select(a => (Inv($"arrival {a.Index}"), a.At)))
            .Concat(f.Crossings.Select(c => ($"action spot {c.Name}", c.At)))
            .Concat(f.Objects.Where(o => o.Kind is not (PlacedObjects.Prop or PlacedObjects.Enemy))
                .Select(o => ($"{o.Kind} {o.Name}", o.At)));

    private static (string Label, float Distance)? Nearest(IEnumerable<(string Label, Vector3 At)> features, float x, float z) =>
        features.Select(f => (f.Label, Distance: MathF.Sqrt(((f.At.X - x) * (f.At.X - x)) + ((f.At.Z - z) * (f.At.Z - z)))))
            .OrderBy(f => f.Distance).ThenBy(f => f.Label, StringComparer.Ordinal).Cast<(string, float)?>().FirstOrDefault();

    internal sealed record Waypoint(string Field, int Row, float X, float? Y, float Z, int? Chapter);

    internal static IEnumerable<Waypoint> Waypoints(string json)
    {
        using var document = JsonDocument.Parse(json);
        return [.. document.RootElement.GetProperty("waypoints").EnumerateArray().Select(w => new Waypoint(
            w.GetProperty("field").GetString() ?? "", w.GetProperty("row").GetInt32(), w.GetProperty("x").GetSingle(),
            w.TryGetProperty("y", out var y) && y.ValueKind == JsonValueKind.Number ? y.GetSingle() : null,
            w.GetProperty("z").GetSingle(),
            w.TryGetProperty("chapter", out var c) && c.ValueKind == JsonValueKind.Number ? c.GetInt32() : null))];
    }

    // Each row of chapters.json's chapters ("rows": [first, last]) by its chapter; null with no file.
    private static Dictionary<int, int>? RowChapters(string? json)
    {
        if (json is null)
        {
            return null;
        }
        using var document = JsonDocument.Parse(json);
        var rows = new Dictionary<int, int>();
        foreach (var c in document.RootElement.GetProperty("chapters").EnumerateArray())
        {
            var range = c.GetProperty("rows");
            for (var row = range[0].GetInt32(); row <= range[1].GetInt32(); row++)
            {
                rows.TryAdd(row, c.GetProperty("chapter").GetInt32());
            }
        }
        return rows;
    }

    // row-setters.json: each row, its start flag and its setters' fields.
    private static IEnumerable<(int Row, int Start, IReadOnlyList<string> Fields)> RowSetters(string? json)
    {
        if (json is null)
        {
            return [];
        }
        using var document = JsonDocument.Parse(json);
        return [.. document.RootElement.GetProperty("rows").EnumerateArray().Select(r => (r.GetProperty("row").GetInt32(),
            Hex(r.GetProperty("starts").GetString()),
            (IReadOnlyList<string>)[.. r.GetProperty("setters").EnumerateArray()
                .Select(s => s.TryGetProperty("field", out var f) && f.ValueKind == JsonValueKind.String ? f.GetString() : null)
                .OfType<string>()]))];
    }

    // story-triggers.json: each trigger's field and the step flag it sets.
    private static IEnumerable<(string Field, int Step)> Triggers(string? json)
    {
        if (json is null)
        {
            return [];
        }
        using var document = JsonDocument.Parse(json);
        return [.. document.RootElement.GetProperty("triggers").EnumerateArray()
            .Where(t => t.TryGetProperty("field", out var f) && f.ValueKind == JsonValueKind.String)
            .Select(t => (t.GetProperty("field").GetString()!, t.TryGetProperty("step", out var s) && s.ValueKind == JsonValueKind.String
                ? Hex(s.GetString()) : int.MaxValue))];
    }

    private static int Hex(string? flag) => flag is { Length: > 2 } && int.TryParse(flag.AsSpan(2), NumberStyles.HexNumber,
        CultureInfo.InvariantCulture, out var value) ? value : int.MaxValue;

    // The "field" of each item of list `name` (or of each item of their `inner` lists), skipping nulls.
    private static IEnumerable<string> FieldsNamed(string? json, string name, string? inner)
    {
        if (json is null)
        {
            return [];
        }
        using var document = JsonDocument.Parse(json);
        var items = document.RootElement.GetProperty(name).EnumerateArray();
        var all = inner is null ? items.ToList() : [.. items.SelectMany(i => i.GetProperty(inner).EnumerateArray())];
        return [.. all.Select(i => i.TryGetProperty("field", out var f) && f.ValueKind == JsonValueKind.String ? f.GetString() : null)
            .OfType<string>()];
    }

    private static string Prefix(string field) => field.Length > 6 ? field[..6] : field;

    private static string Inv(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
