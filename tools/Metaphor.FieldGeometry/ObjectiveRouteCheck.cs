using System.Globalization;
using System.Numerics;
using System.Text;
using Metaphor.Core.Navigation;
using Metaphor.Features.Field;

namespace Metaphor.FieldGeometry;

/// <summary>Where the objective key's target came from: a hand-written waypoint, the game's marker, the story guess, the
/// exit fallback, or nothing.</summary>
public enum TargetSource
{
    /// <summary>No target: the key says why instead.</summary>
    None,

    /// <summary>A waypoint of <c>waypoints.json</c>.</summary>
    Waypoint,

    /// <summary>The game's own marker (kind 4) or dungeon point (kind 5).</summary>
    Marker,

    /// <summary>The story guess (testing): a trigger here or the exit toward it.</summary>
    Story,

    /// <summary>The exit fallback (testing).</summary>
    Exit,

    /// <summary>A draft waypoint of <c>waypoints.json</c> (#1097), mined from the game's data and not yet walked.</summary>
    Draft,
}

/// <summary>One line of the route check (#652): an objective row on a field, in one dungeon state, what the key
/// targets from the field's arrival points, and from how many of them a route reaches it.</summary>
/// <param name="Row">The field objective row.</param>
/// <param name="Flag">Its story flag.</param>
/// <param name="Field">The field.</param>
/// <param name="Map">The map the check stood on.</param>
/// <param name="Dungeon">The current dungeon row set for the check, or null with none.</param>
/// <param name="Source">Where the target came from; the first arrival's, when they differ.</param>
/// <param name="Target">The target's <c>x, z</c>, or the key's text when there is none.</param>
/// <param name="Arrivals">How many arrival points the check started from.</param>
/// <param name="Routed">From how many of them a route reaches the target.</param>
/// <param name="Steps">The step flags past <paramref name="Flag"/> also on (<see cref="ObjectiveRouteCheck.StepsBefore"/>).
/// </param>
public sealed record RouteCheckLine(
    int Row, int Flag, string Field, int Map, int? Dungeon, TargetSource Source, string Target, int Arrivals, int Routed,
    IReadOnlyList<int>? Steps = null);

/// <summary>The route check (#652): for each field objective row from <c>first</c> to <c>last</c>, the fields the row
/// leads through, statically: those with a story trigger toward the next row, a marker or a waypoint for it. On each,
/// with the story flags up to the row's set and no other, it asks the objective key (with the testing story guess and
/// exit fallback on) from each of the field's arrival points (its <c>.pos</c> file), and plans the navmesh route to the
/// target. Flags other than the steps are off, so a trigger behind one is shut: a by-ear run's flags may differ.</summary>
public static class ObjectiveRouteCheck
{
    /// <summary>How long a field's reads may take before the check gives up on them.</summary>
    public static readonly TimeSpan Wait = TimeSpan.FromSeconds(120);

    /// <summary>The story flags set at row <paramref name="row"/>: every flag from row 1's up to the row's own, so the
    /// row is the current one, plus the dungeon flags up to <paramref name="dungeon"/>'s and the step flags
    /// <paramref name="steps"/> (<see cref="StepsBefore"/>).</summary>
    public static IReadOnlySet<int> FlagsAt(
        IReadOnlyList<MainMissionRow> rows, int row, int? dungeon = null, IEnumerable<int>? steps = null)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var set = new HashSet<int>(steps ?? []);
        for (var flag = rows[1].Flag; flag <= rows[row].Flag; flag++)
        {
            set.Add(flag);
        }
        for (var d = 0; dungeon is { } top && d <= top; d++)
        {
            set.Add(DungeonMissionFlags.FirstFlag + d);
        }
        return set;
    }

    /// <summary>The step flags past row <paramref name="row"/>'s own that are on when the player is on
    /// <paramref name="field"/> (#1821): those before the first step its triggers for the row wait on that some trigger
    /// sets, as f_0151_003's w_2 sets 0x1171 before the mine's triggers wait on 0x1172. A step no trigger sets stays off,
    /// as does every one for a field with no trigger for the row.</summary>
    public static IReadOnlyList<int> StepsBefore(
        IReadOnlyList<MainMissionRow> rows, int row, StoryTriggers triggers, string field)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(triggers);
        var from = rows[row].Flag;
        var to = row + 1 < rows.Count ? rows[row + 1].Flag : int.MaxValue;
        var first = triggers.All.Where(t => t.Field == field && t.Step is { } step && step > from && step <= to)
            .Select(t => t.Step!.Value).DefaultIfEmpty(from + 1).Min();
        return [.. Enumerable.Range(from + 1, first - from - 1).Where(step => triggers.All.Any(t => t.Sets.Contains(step)))];
    }

    /// <summary>The fields row <paramref name="row"/> leads through, in first-seen order: those holding a trigger whose
    /// step is after the row's flag and at most the next row's, those with a kind-4 marker for the row in
    /// <paramref name="markers"/> (field to its points), and those with a hand-placed waypoint for it.</summary>
    public static IReadOnlyList<string> FieldsFor(
        IReadOnlyList<MainMissionRow> rows, int row, StoryTriggers triggers,
        IReadOnlyDictionary<string, IReadOnlyList<MapIconPoint>> markers, IReadOnlyList<ObjectiveWaypoint> waypoints)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(triggers);
        ArgumentNullException.ThrowIfNull(markers);
        ArgumentNullException.ThrowIfNull(waypoints);
        var from = rows[row].Flag;
        var to = row + 1 < rows.Count ? rows[row + 1].Flag : int.MaxValue;
        var fields = new List<string>();
        void Add(string field)
        {
            if (!fields.Contains(field))
            {
                fields.Add(field);
            }
        }
        foreach (var trigger in triggers.All.Where(t => t.Step is { } step && step > from && step <= to))
        {
            Add(trigger.Field);
        }
        foreach (var (field, points) in markers.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            if (points.Any(point => point.Kind == MapIconPoints.MissionKind && point.Index == row))
            {
                Add(field);
            }
        }
        // A draft (#1097) covers a field's way out at every row, so it says nothing of where the row leads.
        foreach (var waypoint in waypoints.Where(w => w.Row == row && !w.Draft))
        {
            Add(waypoint.Field);
        }
        return fields;
    }

    /// <summary>The dungeon rows to check a field <c>f_&lt;fileA&gt;_*</c> in: none, then each dungeon row with a kind-5
    /// point among its <paramref name="points"/>, in order. Only a story dungeon's field (<see cref="DungeonMissionFlags.IsStoryDungeon"/>) has any.
    /// </summary>
    public static IReadOnlyList<int?> DungeonStates(int fileA, IReadOnlyList<MapIconPoint> points)
    {
        ArgumentNullException.ThrowIfNull(points);
        if (!DungeonMissionFlags.IsStoryDungeon(fileA))
        {
            return [null];
        }
        return [null, .. points.Where(p => p.Kind == DungeonMissionFlags.Kind).Select(p => (int?)p.Index).Distinct().Order()];
    }

    /// <summary>The lines as a Markdown table, then the lines with no target or no route.</summary>
    public static string Render(IReadOnlyList<RouteCheckLine> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        var text = new StringBuilder();
        text.AppendLine("| Row | Flag | Field (map) | Dungeon row | Target from | Target | Routes from arrivals |");
        text.AppendLine("|---|---|---|---|---|---|---|");
        foreach (var line in lines)
        {
            text.AppendLine(string.Create(CultureInfo.InvariantCulture,
                $"| {line.Row} | {Flags(line)} | {(line.Field.Length == 0 ? "none" : $"`{line.Field}` ({line.Map})")} | {(line.Dungeon is { } d ? d.ToString(CultureInfo.InvariantCulture) : "none")} | {Name(line.Source)} | {line.Target} | {Routes(line)} |"));
        }
        var gaps = lines.Where(line => line.Source == TargetSource.None || line.Routed < line.Arrivals || line.Arrivals == 0)
            .ToList();
        text.AppendLine();
        text.AppendLine(string.Create(CultureInfo.InvariantCulture,
            $"{lines.Count} lines; {lines.Count(l => l.Source == TargetSource.None)} with no target, " +
            $"{gaps.Count(l => l.Source != TargetSource.None)} with a target some arrival can't route to."));
        return text.ToString();
    }

    /// <summary>The lines field by field (#1097), each run of rows with the same dungeon row, target and routes as one
    /// line ("8-14"), as a Markdown table, then the count of lines with no target.</summary>
    public static string RenderByField(IReadOnlyList<RouteCheckLine> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        var text = new StringBuilder();
        text.AppendLine("| Rows | Field (map) | Dungeon row | Target from | Target | Routes from arrivals |");
        text.AppendLine("|---|---|---|---|---|---|");
        var merged = 0;
        var none = 0;
        foreach (var group in lines.Where(line => line.Field.Length > 0)
            .GroupBy(line => (line.Field, line.Dungeon)))
        {
            var ordered = group.OrderBy(line => line.Row).ToList();
            for (var i = 0; i < ordered.Count;)
            {
                var start = ordered[i];
                var end = i;
                while (end + 1 < ordered.Count && ordered[end + 1].Row == ordered[end].Row + 1 && Same(ordered[end + 1], start))
                {
                    end++;
                }
                var rows = end == i ? start.Row.ToString(CultureInfo.InvariantCulture)
                    : string.Create(CultureInfo.InvariantCulture, $"{start.Row}-{ordered[end].Row}");
                text.AppendLine(string.Create(CultureInfo.InvariantCulture,
                    $"| {rows} | `{start.Field}` ({start.Map}) | {(start.Dungeon is { } d ? d.ToString(CultureInfo.InvariantCulture) : "none")} | {Name(start.Source)} | {start.Target} | {Routes(start)} |"));
                merged++;
                none += start.Source == TargetSource.None ? 1 : 0;
                i = end + 1;
            }
        }
        text.AppendLine();
        text.AppendLine(string.Create(CultureInfo.InvariantCulture, $"{merged} lines; {none} with no target."));
        return text.ToString();

        static bool Same(RouteCheckLine a, RouteCheckLine b) =>
            a.Source == b.Source && a.Target == b.Target && a.Arrivals == b.Arrivals && a.Routed == b.Routed;
    }

    /// <summary>Runs the check over rows <paramref name="first"/> to <paramref name="last"/> with the archive's files
    /// through <paramref name="read"/> (path to bytes, or null), <paramref name="open"/> for the sources that open the
    /// archive themselves, and the objective data in <paramref name="objectives"/>. Without
    /// <paramref name="withWaypoints"/> the key guides with no hand-written waypoint, though their fields are still
    /// checked: what each waypoint's field would get without it.</summary>
    public static IReadOnlyList<RouteCheckLine> Run(
        Func<string, byte[]?> read, Func<Stream> open, string objectives, int first, int last, Action<string> log,
        bool withWaypoints = true) => Run(read, open, objectives, first, last, log, withWaypoints, null);

    /// <summary>As the other overload; with <paramref name="only"/>, every row checks those fields (file names such as
    /// <c>f_0150_005</c>) instead of the fields it leads through (#1097: the gap list's fields, which no row's trigger,
    /// marker or waypoint names).</summary>
    public static IReadOnlyList<RouteCheckLine> Run(
        Func<string, byte[]?> read, Func<Stream> open, string objectives, int first, int last, Action<string> log,
        bool withWaypoints, IReadOnlyList<string>? only)
    {
        ArgumentNullException.ThrowIfNull(read);
        ArgumentNullException.ThrowIfNull(open);
        ArgumentNullException.ThrowIfNull(log);
        var tables = FieldTables.From(read);
        var rows = tables.Objectives ?? throw new InvalidDataException("no objective table");
        var data = ObjectiveData.Load(objectives, problem => log("objectives: " + problem));
        var triggers = StoryTriggers.Load(objectives, problem => log("objectives: " + problem));
        var maps = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var map = 0; map < 1000; map++)
        {
            if (tables.FileOf(map) is { } file)
            {
                maps.TryAdd(MapIconPoints.FieldName(file.A, file.B), map);
            }
        }
        // Every per-field source reads on the asking thread, so an answer never meets a read still running.
        var points = new MapIconPointSource(read, _ => { }, work => Task.FromResult(work()));
        var exits = new FieldExitSource((path, _) => read(path), _ => { }, work => Task.FromResult(work()));
        var volumes = new TriggerVolumeSource((path, _) => read(path), _ => { }, work => Task.FromResult(work()));
        var markers = new Dictionary<string, IReadOnlyList<MapIconPoint>>(StringComparer.Ordinal);
        var listed = read(MapIconPoints.ExistingPath) is { } bytes ? MapIconPoints.ParseExisting(bytes) : null;
        foreach (var (a, b) in listed?.Keys ?? [])
        {
            markers[MapIconPoints.FieldName(a, b)] = points.For(a, b)?.Points ?? [];
        }
        var toWorld = new OverriddenMapToWorld(data.Conversions, MiniMapFrameSource.FromArchive(open, _ => { }));
        var meshes = new NavMeshSource(open, _ => { }, capacity: 64);
        HashSet<int> set = [];
        // Over the cells with the jump-off spots blocked, as the mod's routes are (#2394).
        var floors = new JumpOffGraphs(meshes.Load, (a, b) => FieldLinks.ForCrossings(a, b)?.JumpOffs ?? []);
        var planner = Planner(tables.FileOf, floors.Load, flag => set.Contains(flag));
        if (!SpinWait.SpinUntil(() => !toWorld.Loading, Wait))
        {
            log("route check: the minimap tables didn't load in time");
        }
        var storyOn = false;
        var exitsOn = false;
        bool? Flag(int flag) => set.Contains(flag);
        var guiding = withWaypoints ? data.Waypoints : Array.Empty<ObjectiveWaypoint>();
        // A fresh guide per ask: a guide keeps its progress along a waypoint route between asks.
        ObjectiveGuide Guide() => new(
            Flag, () => rows, tables.FileOf, points, toWorld, guiding, meshes.Get,
            new ExitFallback(exits, () => exitsOn), data.MarkerGates,
            new ObjectiveFieldIndex(points, guiding, data.MarkerGates),
            new StoryTriggerGuess(triggers, volumes.For, () => storyOn, planner),
            run: work => Task.FromResult(work()), free: data.FreeRows);
        var lines = new List<RouteCheckLine>();
        for (var row = first; row <= last && row < rows.Count; row++)
        {
            var fields = only ?? FieldsFor(rows, row, triggers, markers, data.Waypoints);
            if (fields.Count == 0)
            {
                // A row no field leads through, such as the travel map's "Choose a destination".
                lines.Add(new(row, rows[row].Flag, "", -1, null, TargetSource.None, "no field leads through this row", 0, 0));
            }
            foreach (var field in fields)
            {
                if (FieldGeometryCommand.ParseField(field) is not { } file || !maps.TryGetValue(field, out var map))
                {
                    if (only is not null && row == first)
                    {
                        // A field named by hand that no map loads: said once, not left out unsaid.
                        log($"route check: no map loads {field}");
                    }
                    continue;
                }
                var (a, b) = file;
                if (meshes.Load(a, b) is { } mesh && !mesh.Wait(Wait))
                {
                    log($"route check: {field}'s navmesh didn't load in time");
                }
                var arrivals = read(FieldGeometryBuilder.PosPath(a, b)) is { } pos ? LayoutRecords.Parse(pos, "POS") ?? [] : [];
                var steps = StepsBefore(rows, row, triggers, field);
                foreach (var dungeon in DungeonStates(a, markers.GetValueOrDefault(field) ?? []))
                {
                    set = [.. FlagsAt(rows, row, dungeon, steps)];
                    var answers = arrivals.Select(arrival => Ask(arrival.Position)).ToList();
                    var lead = answers.FirstOrDefault(answer => answer.Source != TargetSource.None);
                    var shown = answers.Count == 0 ? (TargetSource.None, "no arrival point", (Vector3?)null) : lead.Source == TargetSource.None ? answers[0] : lead;
                    var routed = arrivals.Zip(answers).Count(pair => pair.Second.At is { } at &&
                        (float.IsNaN(at.X) || Plan(planner, map, pair.First.Position, at, log) == RouteOutcome.Found));
                    lines.Add(new(row, rows[row].Flag, field, map, dungeon, shown.Item1, shown.Item2, arrivals.Count, routed,
                        steps));
                }

                (TargetSource Source, string Text, Vector3? At) Ask(Vector3 at)
                {
                    var pose = new FieldPose(at.X, at.Y, at.Z, 0);
                    (storyOn, exitsOn) = (false, false);
                    var plain = Guide().Find(map, pose);
                    if (Target(plain, pose) is { } found)
                    {
                        var waypoint = guiding.FirstOrDefault(w => w.Field == field && w.Row == row &&
                            Math.Abs(w.X - found.X) < 0.5 && Math.Abs(w.Z - found.Z) < 0.5);
                        var source = waypoint is null ? TargetSource.Marker
                            : waypoint.Draft ? TargetSource.Draft : TargetSource.Waypoint;
                        return (source, Place(found), found);
                    }
                    (storyOn, exitsOn) = (true, false);
                    if (Target(Guide().Find(map, pose), pose) is { } story)
                    {
                        return (TargetSource.Story, Place(story), story);
                    }
                    (storyOn, exitsOn) = (true, true);
                    var last = Guide().Find(map, pose);
                    return Target(last, pose) is { } exit ? (TargetSource.Exit, Place(exit), exit) : (TargetSource.None, $"\"{last.Text}\"", null);
                }

                static Vector3? Target(ObjectiveAnswer answer, FieldPose at)
                {
                    // A choice between places (#2040) is made on this thread, and arrival told as the beacon tells it.
                    var target = answer.Target ?? answer.Choice?.Begin().GetAwaiter().GetResult();
                    if (target?.Unit is not { } unit)
                    {
                        return answer.Text == ObjectiveGuide.ArrivedText ? new Vector3(float.NaN) : null;
                    }
                    return answer.Choice is not null && WaypointRoute.SameFloor(at, target.Height) &&
                        Beacon.Arrived(Vector2.Distance(new(at.X, at.Z), new(unit.X, unit.Z)), inReach: false)
                        ? new Vector3(float.NaN) : new Vector3(unit.X, target.Height ?? unit.Y, unit.Z);
                }
            }
        }
        return lines;
    }

    /// <summary>The check's planner: the testing settings are on, as for the story guess and exit fallback, so gap
    /// bridges (#1580) and the action crossings, holes and ladders (#2054, #2224; map 169's stair top, map 215's decks)
    /// are used, each crossing and ladder by <paramref name="set"/>, the row's flags: one waiting for a flag is a way
    /// once it is set, and a ladder is shut while the flag that shuts it is.</summary>
    public static NavRoutePlanner Planner(
        Func<int, (int A, int B)?> fileOf, Func<int, int, Task<WalkGraph?>?> load, Func<int, bool> set,
        Func<int, int, FieldLinks?>? crossings = null) =>
        new(fileOf, load, FieldLinks.For, () => true, crossings ?? FieldLinks.ForCrossings,
            flag => flag is not { } id || set(id), shut => shut is not { } id || !set(id));

    private static string Place(Vector3 at) => float.IsNaN(at.X) ? "already there"
        : string.Create(CultureInfo.InvariantCulture, $"({at.X:0},{at.Z:0})");

    // "`0x1170`", then " +`0x1171`" for each step also on.
    private static string Flags(RouteCheckLine line) =>
        string.Join(" +", new[] { line.Flag }.Concat(line.Steps ?? []).Select(flag =>
            "`0x" + flag.ToString("x", CultureInfo.InvariantCulture) + "`"));

    private static string Name(TargetSource source) => source switch
    {
        TargetSource.Waypoint => "waypoint",
        TargetSource.Draft => "draft waypoint",
        TargetSource.Marker => "marker",
        TargetSource.Story => "story guess",
        TargetSource.Exit => "exit fallback",
        _ => "**none**",
    };

    private static string Routes(RouteCheckLine line) => line.Arrivals == 0 ? "no arrival"
        : string.Create(CultureInfo.InvariantCulture,
            $"{(line.Routed == line.Arrivals ? "yes" : line.Routed == 0 ? "**no**" : "some")} ({line.Routed}/{line.Arrivals})");

    // The plan's outcome once the meshes it needs have loaded, up to Wait; a plan still loading then is said in the log,
    // so a "no" in the table is never a timeout unsaid.
    private static RouteOutcome Plan(NavRoutePlanner planner, int map, Vector3 from, Vector3 to, Action<string> log)
    {
        var until = DateTime.UtcNow + Wait;
        var outcome = planner.Plan(map, from, to).Outcome;
        while (outcome == RouteOutcome.Loading && DateTime.UtcNow < until)
        {
            Thread.Sleep(100);
            outcome = planner.Plan(map, from, to).Outcome;
        }
        if (outcome == RouteOutcome.Loading)
        {
            log(string.Create(CultureInfo.InvariantCulture, $"route check: map {map}'s route still loading after {Wait.TotalSeconds:0} s"));
        }
        return outcome;
    }
}
