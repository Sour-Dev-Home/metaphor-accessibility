using System.Globalization;
using System.Numerics;
using System.Text.Json;
using Metaphor.Core.Navigation;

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
/// (<c>data/objectives/chapters.json</c>) that say which chapter a field is in, each released field's edges
/// (<c>data/fields/edges</c>, #2197) by field, and the dungeon mechanisms (<c>data/fields/mechanisms.json</c>, #2192)
/// that join islands and lock doors, and the calendar's script conditions
/// (<c>data/calendar/time-gates.json</c>, #2190) when there, and the placed sounds (<c>data/fields/ambient/ambient.json</c>,
/// #2196) with the released fields' list (<c>data/fields/released-fields.txt</c>) for the sound-landmark check (#2260),
/// and the quests (<c>data/quests/quests.json</c>) with the travel region files (<c>data/travel</c>) for the quest check
/// (#2241), and the field enemies (<c>data/fields/field-enemies.json</c>, #2212).</summary>
public sealed record GuidanceInputs(IReadOnlyDictionary<string, string> Models, string Waypoints, string Descriptions,
    string? StoryTriggers, string? RowSetters, string? ChapterRows = null, IReadOnlyDictionary<string, string>? Edges = null,
    string? Mechanisms = null, string? TimeGates = null, string? FailedMaps = null, string? Ambient = null, string? Released = null,
    string? Quests = null, IReadOnlyDictionary<string, string>? Travel = null, string? FieldEnemies = null);

/// <summary>Likely guidance problems from the world model, before a player meets them (#1869, the guidance report;
/// docs/findings/world-model-guidance-report-static.md). Each check flags a class of problem chapter 1 hit; a flag
/// is a place to look, not a proven fault. Reads only the repository's JSON.</summary>
public static class GuidanceReport
{
    /// <summary>A field with exits to other fields and no objective marker (#1215, #1407, #2022, #2023).</summary>
    public const string NoMarker = "no-marker";

    /// <summary>An objective marker over more than one floor level whose floor the mod can't tell from its variant: it
    /// has no height (#2048).</summary>
    public const string FlatMarker = "flat-marker";

    /// <summary>An objective marker with no walkable ground under it and, on a dungeon's floor, no exit within
    /// <see cref="PastExit"/> (#2049, #1871); a field mission marker past an exit within <see cref="PastTownExit"/>
    /// isn't one (#2230).</summary>
    public const string MarkerOffGround = "marker-off-ground";

    /// <summary>A waypoint with no guidance feature within reach: short of the exit, or between things (#2049).</summary>
    public const string WaypointFar = "waypoint-far";

    /// <summary>A waypoint outside every walkable area's box (#1871).</summary>
    public const string WaypointOffGround = "waypoint-off-ground";

    /// <summary>Walkable ground with no walk link to where the player arrives, and what may join it (#1580, #2021,
    /// #2054, #2057, #2102).</summary>
    public const string Island = "island";

    /// <summary>A town field whose shortest way by exits to a dungeon of its chapter or a later one has a step with no
    /// objective marker by its exit, or past it within <see cref="PastTownExit"/> (#2110, #2230), counted in the dungeon's
    /// chapter.</summary>
    public const string Chain = "chain";

    /// <summary>A door the guidance leads through whose open or shut state isn't in the files (#2056, #2109): one into a
    /// field with a marker, or with a waypoint that doesn't stand by that field's way back out through it (#2234).</summary>
    public const string DoorCheck = "door-check";

    /// <summary>A door in a chapter's field whose script tests the calendar's time, weekday, day or weather, so it may
    /// be shut in some slots (#2109, #2190): its conditions from <c>data/calendar/time-gates.json</c>.</summary>
    public const string DoorTime = "door-time";

    /// <summary>A navmesh with more cells than the route search closes (<see cref="PathFinder.DefaultMaxVisited"/>;
    /// #2035, #2040).</summary>
    public const string Large = "large";

    /// <summary>An objective marker or waypoint within an agent's radius plus 100 (the ledge points' spacing) of a
    /// ledge deeper than a step (#2197).</summary>
    public const string EdgeNear = "edge-near";

    /// <summary>A map with no field file that a script or travel point loads as a field, so the player may walk there
    /// with no ground in the model (#2202, <c>data/fields/failed-maps.json</c>).</summary>
    public const string WalkableNoFile = "walkable-no-file";

    /// <summary>A released field with no placed looping emitter, no crowd volume and no ambience bed that names a source,
    /// so nothing to steer by ear (#2260, <see cref="GuidanceSounds"/>).</summary>
    public const string NoSoundLandmark = "no-sound-landmark";

    /// <summary>A quest's giver or target the walk data can't reach, or can't place, and why (#2241,
    /// <see cref="GuidanceQuests"/>).</summary>
    public const string QuestReach = "quest-reach";

    /// <summary>A waypoint or objective marker inside the sight radius of an enemy that stands (#2212,
    /// <see cref="GuidanceEnemies"/>): the player may be seen there.</summary>
    public const string EnemySight = "enemy-sight";

    /// <summary>The checks in report order.</summary>
    public static IReadOnlyList<string> Checks { get; } =
        [NoMarker, FlatMarker, MarkerOffGround, WaypointFar, WaypointOffGround, Island, Chain, DoorCheck, DoorTime, Large, EdgeNear,
            EnemySight, WalkableNoFile, NoSoundLandmark, QuestReach];

    /// <summary>How near across the ground a feature must stand to explain a waypoint: the chapter score's reach.</summary>
    public const float Reach = ChapterScore.Reach;

    /// <summary>How near across the ground a marker must stand to an exit to mark the way on through it: twice the
    /// chapter score's reach, since a town marker may stand before the building it marks (a judgement).</summary>
    public const float ByTheWay = 2 * ChapterScore.Reach;

    /// <summary>How far past an exit a marker off the walkable ground may stand and still mark the way on through it.
    /// The cathedral's dungeon points stand 1,812 to 2,329 units past the doorway they lead through, in the next room
    /// (maps 156, 157, 165, 167 and 171, chapter 2), and the route check reaches the nearest ground by that doorway; a
    /// judgement [NEEDS VERIFICATION] against play.</summary>
    public const float PastExit = 2500;

    /// <summary>How far past a town's exit a field mission marker (kind 4) may stand and still mark the way on through
    /// it. The second town's markers stand 686 to 874 units past the exit they lead through, in line with the way in
    /// from the arrival by it (maps 5, 6, 7 and 152, rows 29, 34 and 38: #2230, docs/findings/chapter4-story-steps-static.md),
    /// where twice the reach missed them; a judgement [NEEDS VERIFICATION] against play.</summary>
    public const float PastTownExit = 1000;

    /// <summary>The cell count past which a navmesh is large: the route search's bound since #2035, every cell a
    /// navmesh file may hold.</summary>
    public const int LargeCells = PathFinder.DefaultMaxVisited;

    // How far a waypoint may lie outside an area's box, across (the builder's 8 cells of 20) and up or down.
    internal const float BoxAcross = 160;
    internal const float BoxUp = FieldGeometryBuilder.AreaVertical;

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
    public static IReadOnlyList<GuidanceLine> Build(GuidanceInputs inputs) => Report(inputs).Lines;

    /// <summary>Every check over every field, fields in name order, then the quest lines; and each quest's loop as the
    /// walk data sees it (#2241).</summary>
    public static (IReadOnlyList<GuidanceLine> Lines, IReadOnlyList<QuestReach> Quests) Report(GuidanceInputs inputs)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        var chapters = Chapters(inputs);
        var fields = inputs.Models.OrderBy(m => m.Key, StringComparer.Ordinal)
            .Select(m => GuidanceField.Parse(m.Value)).ToDictionary(f => f.Name, StringComparer.Ordinal);
        var waypoints = Waypoints(inputs.Waypoints).ToLookup(w => w.Field, StringComparer.Ordinal);
        var off = MarkersOff(inputs.Waypoints);
        var triggers = FieldsNamed(inputs.StoryTriggers, "triggers", null).ToLookup(f => f, StringComparer.Ordinal);
        var chains = GuidanceChains.Find(fields, chapters, waypoints);
        var dungeons = GuidanceChains.DungeonPrefixes(fields.Values);
        var gates = DoorGates(inputs.TimeGates);
        var (mechanisms, setters) = GuidanceMechanisms.Parse(inputs.Mechanisms);
        var rows = RowChapters(inputs.ChapterRows);
        var quiet = GuidanceSounds.Missing(inputs.Ambient, inputs.Released);
        var enemies = GuidanceEnemies.Parse(inputs.FieldEnemies);
        var lines = new List<GuidanceLine>();
        foreach (var f in fields.Values)
        {
            int? chapter = chapters.TryGetValue(f.Name, out var c) ? c : null;
            void Add(string check, string detail, int? into = null) => lines.Add(new(f.Name, f.Maps, into ?? chapter, check, detail));
            // A field mission marker's number is its objective row (docs/findings/objective-map-icon-points-static.md):
            // a placed field's line about markers of one chapter's rows counts in that chapter (#2232).
            int? RowsChapter(IReadOnlyList<FieldMarker> ms) => chapter is not null && rows is not null && ms.Count > 0 &&
                ms.All(m => m.Kind == 4 && rows.ContainsKey(m.Index)) && ms.Select(m => rows[m.Index]).Distinct().Count() == 1
                ? rows[ms[0].Index] : null;
            // A field mission marker turned off for its row is never led to, so no line is about it (#2233).
            var led = f with { Markers = [.. f.Markers.Where(m => !(m.Kind == 4 && off.Contains((f.Name, m.Index))))] };
            var exits = f.Exits.ToList();
            if (exits.Count > 0 && !f.Objective.Any())
            {
                Add(NoMarker, Inv($"{exits.Count} exits to {exits.Select(e => e.To).Distinct().Count()} fields, no marker; ") +
                    Inv($"{triggers[f.Name].Count()} story triggers, {waypoints[f.Name].Count()} waypoints"));
            }
            foreach (var m in led.Objective.Where(m => m.Levels > 1 && m.Floor is null))
            {
                Add(FlatMarker, Inv($"kind {m.Kind} #{m.Index} at ({m.X:0}, {m.Z:0}) near {m.Levels} levels, areas {string.Join(" ", m.Areas)}"),
                    RowsChapter([m]));
            }
            var here = mechanisms.GetValueOrDefault(f.Name) ?? [];
            foreach (var m in led.Objective.Where(m => !m.Ground && f.Cells > 0 &&
                !(dungeons.Contains(Prefix(f.Name)) && (GuidanceChains.PastAnExit(f, m) || GuidanceChains.PastALockedDoor(here, m))) &&
                !exits.Any(e => e.At is { } at && GuidanceChains.PastTheExit(f, m, at))))
            {
                Add(MarkerOffGround, Inv($"kind {m.Kind} #{m.Index} at ({m.X:0}, {m.Z:0}): no walkable ground within {FieldMarkers.GroundReach:0}"),
                    RowsChapter([m]));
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
            foreach (var island in GuidanceIslands.Find(led, here))
            {
                Add(Island, island.Detail, RowsChapter(island.OnlyMarkers));
            }
            if (chains.TryGetValue(f.Name, out var chain))
            {
                Add(Chain, chain.Detail, chain.Chapter);
            }
            if (chapter is not null)
            {
                foreach (var door in f.Doors.Where(d => d.To is { } to && to != f.Name && fields.TryGetValue(to, out var into) &&
                    (into.Objective.Any() || waypoints[to].Any(w => !LeadsBackTo(into, w, f.Name)))))
                {
                    var lockOn = GuidanceMechanisms.LockDetail(here, door.Name, setters);
                    // A door into a later chapter's field is gone through in that chapter (#2232).
                    Add(DoorCheck, $"{door.Name} to {door.To}, which has a marker or waypoint: whether it can be shut isn't in the files" +
                        (lockOn is null ? "" : "; " + lockOn), chapters.TryGetValue(door.To!, out var to) && to > chapter ? to : null);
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
            foreach (var edge in GuidanceEdges.Lines(inputs.Edges?.GetValueOrDefault(f.Name), led.Objective.Where(m => m.Ground),
                waypoints[f.Name].Select(w => (w.Row, w.X, w.Y, w.Z))))
            {
                Add(EdgeNear, edge);
            }
            foreach (var w in waypoints[f.Name])
            {
                if (enemies.Seeing(f.Name, w.X, w.Z, w.Y is { } h ? (h - BoxUp, h + BoxUp) : null) is { } seen)
                {
                    Add(EnemySight, Inv($"row {w.Row} waypoint at ({w.X:0}, {w.Z:0}) ") + seen);
                }
            }
            foreach (var m in led.Objective)
            {
                if (enemies.Seeing(f.Name, m.X, m.Z, FloorBand(m)) is { } seen)
                {
                    Add(EnemySight, Inv($"kind {m.Kind} #{m.Index} marker at ({m.X:0}, {m.Z:0}) ") + seen, RowsChapter([m]));
                }
            }
            if (quiet.TryGetValue(f.Name, out var why))
            {
                Add(NoSoundLandmark, why);
            }
        }
        lines.AddRange(Metaphor.FieldGeometry.FailedMaps.Guidance(inputs.FailedMaps));
        var quests = GuidanceQuests.Find(inputs.Quests, fields, mechanisms, inputs.Travel ?? new Dictionary<string, string>(), inputs.Released,
            inputs.Models);
        lines.AddRange(GuidanceQuests.Lines(quests, fields));
        return (lines, quests);
    }


    // The heights of the floor a marker is on, as the mod's MarkerFloors spans it: from its floor's height (no limit
    // below on the lowest floor) to just under the next floor's (none on the top one); any height when the variant names
    // no floor.
    private static (float Low, float High)? FloorBand(FieldMarker m) => m.Floor is { } floor
        ? (m.Lowest ? float.MinValue : floor, m.FloorTop is { } top ? MathF.BitDecrement(top) : float.MaxValue)
        : null;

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

    // How near a waypoint stands to a field's door back out to count as leading through it: the drafts that do stand 0
    // to 76 from their doors (#2234), while a shopkeeper in a 340-wide room may stand 250 from it.
    private const float AtTheDoor = 100;

    // Whether waypoint w stands within AtTheDoor of field into's own exit back to field back: it leads the player out
    // through that exit, not in, as the village inns' drafts on maps 43 and 44 stand at their doors (#2234).
    private static bool LeadsBackTo(GuidanceField into, Waypoint w, string back) =>
        into.Exits.Any(e => e.To == back && e.At is { } at &&
            MathF.Sqrt(((w.X - at.X) * (w.X - at.X)) + ((w.Z - at.Z) * (w.Z - at.Z))) <= AtTheDoor);

    // waypoints.json's marker gates that are "off": true, by field and row: markers the objective key never leads to.
    private static HashSet<(string Field, int Row)> MarkersOff(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.TryGetProperty("markers", out var markers)
            ? [.. markers.EnumerateArray().Where(m => m.TryGetProperty("off", out var o) && o.ValueKind == JsonValueKind.True)
                .Select(m => (m.GetProperty("field").GetString() ?? "", m.GetProperty("row").GetInt32()))]
            : [];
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

    // row-setters.json: each row, its start flag and its setters' fields, but for a setter in a shared clear function.
    private static IEnumerable<(int Row, int Start, IReadOnlyList<string> Fields)> RowSetters(string? json)
    {
        if (json is null)
        {
            return [];
        }
        using var document = JsonDocument.Parse(json);
        return [.. document.RootElement.GetProperty("rows").EnumerateArray().Select(r => (r.GetProperty("row").GetInt32(),
            Hex(r.GetProperty("starts").GetString()),
            (IReadOnlyList<string>)[.. r.GetProperty("setters").EnumerateArray().Where(s => !InSharedClear(s))
                .Select(s => s.TryGetProperty("field", out var f) && f.ValueKind == JsonValueKind.String ? f.GetString() : null)
                .OfType<string>()]))];
    }

    // Whether a setter's id (<script>:<function>[#n][:+flag]) names a shared dungeon-clear function,
    // [common_]D<n>_clear_*: every field script read holds a copy (the 26 waterway scripts on game build 548ddc95,
    // docs/findings/chapter5-story-steps-static.md), so the script it was found in isn't where the player is.
    private static bool InSharedClear(JsonElement setter)
    {
        if (!setter.TryGetProperty("id", out var id) || id.ValueKind != JsonValueKind.String ||
            id.GetString()!.Split(':') is not [_, var function, ..])
        {
            return false;
        }
        var name = function.StartsWith("common_", StringComparison.Ordinal) ? function["common_".Length..] : function;
        if (!name.StartsWith('D'))
        {
            return false;
        }
        var dungeon = name[1..];
        var digits = dungeon.Length - dungeon.TrimStart("0123456789".ToCharArray()).Length;
        return digits > 0 && dungeon[digits..].StartsWith("_clear_", StringComparison.Ordinal);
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

    internal static string Prefix(string field) => field.Length > 6 ? field[..6] : field;

    private static string Inv(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
