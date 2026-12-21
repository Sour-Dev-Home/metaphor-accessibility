using Metaphor.Core;
using Metaphor.Core.Navigation;
using Metaphor.FieldGeometry;

namespace Metaphor.FieldWalk;

/// <summary>The game's archive for a walk over real maps (#1871): <c>base.cpk</c> beside <c>METAPHOR_GAME_EXE</c>, read
/// in place, never copied. Its navmeshes are read once each and kept.</summary>
public sealed class GameArchive
{
    /// <summary>The archive's file name beside the game's exe.</summary>
    public const string FileName = "base.cpk";

    private readonly Dictionary<(int A, int B), (WalkGraph? Graph, NavSourceMesh? Mesh)> navs = [];
    private readonly Lock gate = new();

    /// <summary>The archive at <paramref name="path"/>.</summary>
    public GameArchive(string path) => Path = path;

    /// <summary>Where the archive is.</summary>
    public string Path { get; }

    /// <summary>The archive beside the exe <paramref name="environment"/> names in <c>METAPHOR_GAME_EXE</c>, or null
    /// when it isn't set or there is no archive there.</summary>
    public static GameArchive? Find(Func<string, string?> environment)
    {
        ArgumentNullException.ThrowIfNull(environment);
        return environment("METAPHOR_GAME_EXE") is { Length: > 0 } exe &&
            System.IO.Path.GetDirectoryName(exe) is { } folder &&
            System.IO.Path.Combine(folder, FileName) is var path && File.Exists(path)
            ? new GameArchive(path)
            : null;
    }

    /// <summary>Opens the archive for reading, shared.</summary>
    public Stream Open() => new FileStream(Path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16);

    /// <summary>Field <c>f_a_b</c>'s walk graph, or null when it has no navmesh or it doesn't parse.</summary>
    public WalkGraph? Nav(int a, int b) => Read(a, b).Graph;

    /// <summary>Field <c>f_a_b</c>'s triangle mesh, from the same file, or null when it has none.</summary>
    public NavSourceMesh? Mesh(int a, int b) => Read(a, b).Mesh;

    private (WalkGraph? Graph, NavSourceMesh? Mesh) Read(int a, int b)
    {
        lock (gate)
        {
            if (!navs.TryGetValue((a, b), out var nav))
            {
                using var archive = Open();
                var bytes = NavMeshSource.ArchivePath(a, b) is { } path
                    ? CpkArchive.ReadFile(archive, path, NavMeshFile.MaxFileSize)
                    : null;
                nav = bytes is not null && NavMeshFile.Parse(bytes) is { } file
                    ? (new WalkGraph(file), NavSourceMesh.Parse(bytes))
                    : default;
                navs[(a, b)] = nav;
            }
            return nav;
        }
    }
}

/// <summary>How a walk of one chapter 1 row goes over real maps (#1871): the event that ends the row, the map and thing
/// it is on, and where the walk starts; or why there is no walk.</summary>
/// <param name="Row">The row.</param>
/// <param name="Setter">The event the walk sets off, or null.</param>
/// <param name="Goal">The target, or null.</param>
/// <param name="Start">The row's map entry: the target map's first arrival point on its ground, or null.</param>
/// <param name="Problem">Why there is no walk, or null.</param>
public sealed record RowPlan(StoryRow Row, RowSetter? Setter, WalkGoal? Goal, Arrival? Start, string? Problem);

/// <summary>Plans and runs walks of chapter 1's rows over the real world model (#1871).</summary>
public sealed class RealWalks
{
    /// <summary>The most navmesh cells a reachability check visits: a whole large field (f_0001_001 has 536,365).
    /// </summary>
    public const int MaxReachCells = 3_000_000;

    private readonly FieldFilesWorld world;
    private readonly IReadOnlyList<StoryRow> rows;
    private readonly IReadOnlyList<StoryTriggerRecord> triggers;
    private readonly IReadOnlyList<StoryTriggerRecord> events;
    private readonly string dataFolder;
    private readonly Func<Stream>? archive;
    private readonly PeopleTalks talks;

    /// <summary>Walks over the repository's <paramref name="dataFolder"/> (<c>data</c>) and its world model
    /// <paramref name="world"/>; the mod reads <paramref name="archive"/> when given. <paramref name="events"/> are #1870's
    /// story events (<see cref="StoryData.Events"/>), for <see cref="Passed"/>; none when not given.</summary>
    public RealWalks(
        string dataFolder, FieldFilesWorld world, Func<Stream>? archive, IReadOnlyList<StoryTriggerRecord>? events = null)
    {
        ArgumentNullException.ThrowIfNull(dataFolder);
        ArgumentNullException.ThrowIfNull(world);
        this.dataFolder = dataFolder;
        this.world = world;
        this.archive = archive;
        this.events = events ?? [];
        // Row 24's end, 0x118b, is set by an engine call no script BitOn shows (EngineFlagSets).
        rows = [.. StoryData.Rows(System.IO.Path.Combine(dataFolder, "objectives", "row-setters.json"))
            .Select(EngineFlagSets.Retarget).Select(row => EntryPlaces(row, this.events))];
        triggers = StoryData.Triggers(System.IO.Path.Combine(dataFolder, "objectives", "story-triggers.json"));
        var people = System.IO.Path.Combine(dataFolder, "people", "placements.json");
        talks = new(File.Exists(people) ? PeopleTalks.Spots(File.ReadAllText(people)) : [],
            rows.Min(row => row.Starts), rows.Max(row => row.EndedBy));
    }

    /// <summary>Over the repository's data and the game's archive, when there is one, and the story events of
    /// <paramref name="eventsFile"/> when given.</summary>
    public static RealWalks Load(string dataFolder, GameArchive? game, string? eventsFile = null)
    {
        ArgumentNullException.ThrowIfNull(dataFolder);
        var world = FieldFilesWorld.Load(
            System.IO.Path.Combine(dataFolder, "fields", "maps"), (a, b) => game?.Nav(a, b), (a, b) => game?.Mesh(a, b));
        // The stealth sections' enemies, stunned to end them (#2397), with the story events only.
        var sneaks = eventsFile is null ? [] : SneakSections.Load(System.IO.Path.Combine(dataFolder, "fields"));
        world.Add(SneakSections.Things(sneaks));
        return new(dataFolder, world, game is null ? null : game.Open,
            eventsFile is null ? null : [.. StoryData.Events(eventsFile), .. SneakSections.Records(sneaks)])
        {
            Unplaced = eventsFile is null ? new Dictionary<int, IReadOnlyList<string>>() : StoryData.Unplaced(eventsFile),
        };
    }

    /// <summary>By flag, the functions of the story events that set it which no map's thing or entry runs
    /// (<see cref="StoryData.Unplaced"/>); empty when not given.</summary>
    public IReadOnlyDictionary<int, IReadOnlyList<string>> Unplaced { get; init; } = new Dictionary<int, IReadOnlyList<string>>();

    /// <summary><paramref name="row"/> with each shared entry setter (<c>*:init</c>, no field) as one setter per field whose
    /// entry script holds it, by the story events of the same id (#2349 row 73: <c>fini_0005_001</c> and <c>_002</c>, maps
    /// 14 and 15, and <c>fini_0015_003</c> to <c>_007</c>, docs/findings/chapter8-story-steps-static.md). The block's own
    /// needs say when it fires, as they do for one field's init. One the events place nowhere stays as it is.</summary>
    public static StoryRow EntryPlaces(StoryRow row, IReadOnlyList<StoryTriggerRecord> events)
    {
        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(events);
        if (!row.Setters.Any(Shared))
        {
            return row;
        }
        return row with
        {
            Setters = [.. row.Setters.SelectMany(setter => Shared(setter) &&
                events.Where(record => record.Id == setter.Id && record.Kind == "entry").Select(record => record.Field)
                    .Distinct().ToList() is { Count: > 0 } fields
                ? fields.Select(field => setter with { Field = field })
                : [setter])],
        };

        static bool Shared(RowSetter setter) =>
            setter is { Field: null, Trigger: "entry" } && setter.Id.StartsWith("*:", StringComparison.Ordinal);
    }

    /// <summary>The world model walked.</summary>
    public FieldFilesWorld World => world;

    /// <summary>Chapter 1's rows.</summary>
    public IReadOnlyList<StoryRow> Rows => rows;

    /// <summary>The story events given, for <see cref="Passed"/> and <see cref="StageWalks"/>.</summary>
    public IReadOnlyList<StoryTriggerRecord> Events => events;

    /// <summary>The plan for <paramref name="row"/>: its first setter a walk can set off whose thing the world model
    /// places, and that map's first arrival on ground. A row only the calendar ends is walked to the field event that
    /// calls the calendar while it is current (<see cref="CalendarCalls"/>); a call a placed person's script holds is
    /// walked as a talk to them (<see cref="PeopleTalks"/>).</summary>
    public RowPlan Plan(StoryRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        row = talks.With(CalendarCalls(row));
        var walkable = row.Setters.Where(setter => setter.Walk is not null).ToList();
        if (walkable.Count == 0)
        {
            var kinds = string.Join(", ", row.Setters.Select(setter => setter.Trigger).Distinct());
            return new(row, null, null, null, $"no field event ends it ({(kinds.Length == 0 ? "none" : kinds)})");
        }
        string? problem = null;
        foreach (var setter in walkable)
        {
            var maps = world.MapsOf(setter.Field!).ToList();
            if (maps.Count == 0)
            {
                problem ??= $"its field {setter.Field} isn't in the world model";
                continue;
            }
            foreach (var map in maps.Select(world.Map).OfType<WorldMap>())
            {
                var thing = setter.Walk == TriggerKind.Entry
                    ? null
                    : map.Things.FirstOrDefault(placed => setter.Is(placed.Id, world.FunctionOf(map.Id, placed.Id)));
                if (thing is null && setter.Walk != TriggerKind.Entry)
                {
                    problem ??= $"its {setter.Thing ?? "thing"} isn't placed on {setter.Field}";
                    continue;
                }
                if (StartOn(map) is not { } first)
                {
                    // #2349 row 75: f_0159_001 (map 238) has ground but no .pos in the archive, so no point to start at.
                    problem ??= world.Arrivals(map.Id).Count == 0
                        ? $"{setter.Field} has no arrival points in its file"
                        : $"{setter.Field} has no arrival on its ground";
                    continue;
                }
                var (x, y, z) = thing is null ? (first.X, first.Y, first.Z) : Approach(map, thing);
                var start = StartFor(map, x, y, z);
                if (start is null && thing is { Kind: ThingKind.Person or ThingKind.Door } &&
                    GroundsEnd(map, first, thing.X, thing.Y, thing.Z) is { } end &&
                    (thing.Kind == ThingKind.Person
                        ? Flat(end.X - thing.X, end.Z - thing.Z) <= FakeFieldGame.TalkReach
                        : Flat(end.X - thing.X, end.Z - thing.Z) <= FakeFieldGame.DoorReach && thing.OnFloor(end.Y)))
                {
                    // Behind a counter (#1871 row 23): the end of the first arrival's ground, within talk reach. A door on
                    // its own step past the floor's edge (#2349, as ReachesThing): within the reach the fake game opens it.
                    ((x, y, z), start) = (end, first);
                }
                if (start is null)
                {
                    problem ??= $"no arrival on map {map.Id} reaches its {setter.Thing ?? "thing"} on foot" +
                        (Shortfall(map, first, x, y, z) is { } gap ? $" (the first's ground ends {gap:0} units from it)" : "");
                    continue;
                }
                var goal = new WalkGoal(row.Target, map.Id, x, z, Confirm: setter.Walk == TriggerKind.Interact, Y: y);
                return new(row, setter, goal, start, null);
            }
        }
        return new(row, null, null, null, problem);
    }

    /// <summary><paramref name="row"/>, when only calendar steps end it, with the story events that call the calendar
    /// while it is current as setters (#1871 row 3): a volume or door of a field, whose block calls
    /// <c>SeqCallCalendar()</c> (<c>story-events.json</c>'s <c>calendar</c>, docs/findings/story-events-from-scripts-static.md),
    /// that needs the row's own flag. Row 3's is <c>f_0011_007</c>'s <c>Col_e02_003_001</c>
    /// (needs <c>0x116a</c>, sets <c>0x116b</c>); the next slot whose scheduler sets a row flag is <c>day_03_asa</c>, which
    /// sets <c>0x116c</c> (<c>data/calendar/schedule.json</c>). That the call moves time on to that slot, with nothing
    /// else for the player to do between, is [NEEDS VERIFICATION]. A row an event both starts and ends by its calendar
    /// call (rows 10 and 21) has no such event: its call needs the row before's flag.</summary>
    public StoryRow CalendarCalls(StoryRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (row.Setters.Count == 0 || row.Setters.Any(setter => setter.Trigger != "calendar"))
        {
            return row;
        }
        var calls = events
            .Where(record => record.Calendar && record.Function is not null && record.Needs.Contains(row.Starts) &&
                StoryFlagGraph.Kind(record) is TriggerKind.WalkIn or TriggerKind.Interact)
            .Select(record => new RowSetter(
                $"{record.Field}:{record.Function}", StoryFlagGraph.Kind(record) == TriggerKind.WalkIn ? "walk-in" : "interact",
                record.Field, record.Kind == "door" ? "door" : "volume", record.Function, [], record.Needs, record.NeedsOff,
                CallsCalendar: true))
            .ToList();
        return calls.Count == 0 ? row : row with { Setters = [.. row.Setters, .. calls] };
    }

    /// <summary>Whether the field event that sets <paramref name="row"/>'s start flag calls the calendar in the same run,
    /// so time moves on from there with no other step: marked <c>calendar</c> in <c>story-events.json</c>, with the call
    /// on the branch that sets the flag (<see cref="StoryTriggerRecord.CallsCalendarWith"/>, #2326). Map 3's
    /// Col_e05_002_001m sets 0x1187 and calls it (row 21, docs/findings/calendar-time-movers-static.md); the inn's door
    /// KING02_INN01 calls it on another branch than the one that sets 0x1176.</summary>
    public bool StartedByCall(StoryRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return events.Any(record => record.CallsCalendarWith(row.Starts));
    }

    /// <summary>The fixture for <paramref name="plan"/>, which has a goal.</summary>
    public FieldFixture Fixture(RowPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        if (plan is not { Goal: { } goal, Start: { } start })
        {
            throw new ArgumentException($"row {plan.Row.Row} has no walk: {plan.Problem}", nameof(plan));
        }
        return Fixture(
            new StoryFlagGraph(
                [.. rows.Select(row => row.Row == plan.Row.Row ? plan.Row : row)], triggers, plan.Row, plan.Setter,
                world.FieldOf, world.FunctionOf, Passed(plan)),
            start, goal);
    }

    /// <summary>The fixture for a walk from <paramref name="start"/> to <paramref name="goal"/> with the story of
    /// <paramref name="graph"/>.</summary>
    internal FieldFixture Fixture(IFlagGraph graph, Arrival start, WalkGoal goal) =>
        new(world, graph, start, Goal: goal, Archive: archive, ModData: dataFolder);

    /// <summary>The story events on <paramref name="plan"/>'s start map that its walk starts past: when it starts at
    /// another arrival than the map's first, the volumes and doors no route over the ground reaches from the start (#1871
    /// rows 11-13: the walk starts at <c>f_0153_004</c>'s top arrival, above the dungeon's <c>e_2</c> and <c>e_3</c>). A
    /// thing the start can't reach is taken as behind the player [NEEDS VERIFICATION]: it may be a part of the map the
    /// story only opens later.</summary>
    public IReadOnlyList<StoryTriggerRecord> Passed(RowPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        if (plan is not { Start: { } start } || world.Map(start.Map) is not { } map || world.FieldOf(map.Id) is not { } field ||
            StartOn(map) == start)
        {
            return [];
        }
        // Every copy of the thing out of reach: one the start reaches stays for the walk.
        return [.. events.Where(record => record.Field == field && record.Function is { } function &&
            map.Things.Where(thing => thing.Id == function || world.FunctionOf(map.Id, thing.Id) == function)
                .Select(thing => Approach(map, thing))
                .ToList() is { Count: > 0 } copies &&
            copies.All(at => !Reaches(map, start.X, start.Y, start.Z, at.X, at.Y, at.Z)))];
    }

    /// <summary>Map <paramref name="map"/>'s first arrival point, in index order, from which a route over the ground
    /// reaches (<paramref name="x"/>, <paramref name="y"/>, <paramref name="z"/>): the target's area of the map, as a
    /// player arriving there would be in. Null when none does.</summary>
    public Arrival? StartFor(WorldMap map, float x, float y, float z)
    {
        ArgumentNullException.ThrowIfNull(map);
        return world.Arrivals(map.Id)
            .Where(arrival => map.GroundAt(arrival.X, arrival.Z, arrival.Y, 200) is not null)
            .FirstOrDefault(arrival => Reaches(map, arrival.X, arrival.Y, arrival.Z, x, y, z));
    }

    /// <summary>Where a walk aims for <paramref name="thing"/>: on a navmesh, the middle of the walkable cell nearest it
    /// that lies in its box (a volume's middle may be in a wall or the air); otherwise its own position.</summary>
    public static (float X, float Y, float Z) Approach(WorldMap map, PlacedThing thing)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(thing);
        if (map.Surface is NavSurface { Graph: { } graph } &&
            graph.CellsNear(new System.Numerics.Vector3(thing.X, thing.Y, thing.Z), 400, 32)
                .Select(graph.Centre)
                .Where(centre => thing.Box is null || thing.Holds(centre.X, centre.Z))
                .Select(centre => (System.Numerics.Vector3?)centre)
                .FirstOrDefault() is { } at)
        {
            return (at.X, at.Y, at.Z);
        }
        return (thing.X, thing.Y, thing.Z);
    }

    /// <summary>Whether the ground joins (<paramref name="x"/>, <paramref name="y"/>, <paramref name="z"/>) to within
    /// 200 of (<paramref name="toX"/>, <paramref name="toY"/>, <paramref name="toZ"/>): over the navmesh's own links
    /// (<see cref="WalkGraph.IsReachable"/>) on a map that has one, else by a bounded route search.</summary>
    public static bool Reaches(WorldMap map, float x, float y, float z, float toX, float toY, float toZ)
    {
        ArgumentNullException.ThrowIfNull(map);
        if (map.Surface is not NavSurface { Graph: { } graph })
        {
            return GroundRoute.Search(map, x, y, z, toX, toZ, toY, Sweep.MapRouteCells).Route is not null;
        }
        if (graph.NearestCell(new System.Numerics.Vector3(x, y, z), 200, 10) is not { } from)
        {
            return false;
        }
        // The target may stand in a wall or on a ledge: any of the cells near it will do.
        return graph.CellsNear(new System.Numerics.Vector3(toX, toY, toZ), 200, 10).Take(8)
            .Any(to => graph.IsReachable(from, to, MaxReachCells) == Reachability.Reachable);
    }

    /// <summary>Whether a player on the ground joined to <paramref name="from"/> can set off <paramref name="thing"/>:
    /// <see cref="Reaches"/> its place, or that ground ends within its reach, on its floor, as the fake game opens a door
    /// (<see cref="FakeFieldGame.DoorReach"/>) or sets off a volume (its box, a player's body further) (#2349: a door
    /// placed on its own step past the floor's edge: map 21's <c>INN02_KING01</c> stands at z -774 and the floor's area 0
    /// ends at z -695, a 69-cell area 24 between, by data/fields/maps/f_0011_002.json, build 548ddc95).</summary>
    public static bool ReachesThing(WorldMap map, Arrival from, PlacedThing thing) => ReachesThing(map, from, thing, Reaches);

    /// <summary>As <see cref="ReachesThing(WorldMap, Arrival, PlacedThing)"/>, with <paramref name="reaches"/> for
    /// <see cref="Reaches"/>, such as <see cref="FloodReach.Reaches"/>'s same answer kept between asks.</summary>
    public static bool ReachesThing(WorldMap map, Arrival from, PlacedThing thing, WayCauses.Reach reaches)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(thing);
        ArgumentNullException.ThrowIfNull(reaches);
        return reaches(map, from.X, from.Y, from.Z, thing.X, thing.Y, thing.Z) ||
            (GroundsEnd(map, from, thing.X, thing.Y, thing.Z) is { } end &&
                (thing.Kind == ThingKind.Door
                    ? Flat(end.X - thing.X, end.Z - thing.Z) <= FakeFieldGame.DoorReach
                    : thing.Holds(end.X, end.Z, FakeFieldGame.BodyRadius)) && thing.OnFloor(end.Y));
    }

    /// <summary>How far across the ground (<paramref name="x"/>, <paramref name="y"/>, <paramref name="z"/>) is from the
    /// nearest navmesh cell joined to <paramref name="from"/>, or null on a map without a navmesh or an arrival off it
    /// (#1871 row 23: the barracks' clerk stands in a nav area of its own, behind a wall).</summary>
    public static float? Shortfall(WorldMap map, Arrival from, float x, float y, float z) =>
        GroundsEnd(map, from, x, y, z) is { } at ? Flat(at.X - x, at.Z - z) : null;

    /// <summary>The middle of the navmesh cell joined to <paramref name="from"/> nearest (<paramref name="x"/>,
    /// <paramref name="y"/>, <paramref name="z"/>) across the ground: where the arrival's ground ends toward it, as the
    /// objective key's nearest walkable point (#1900). Null on a map without a navmesh or an arrival off it.</summary>
    public static (float X, float Y, float Z)? GroundsEnd(WorldMap map, Arrival from, float x, float y, float z)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(from);
        if (map.Surface is not NavSurface { Graph: { } graph } ||
            graph.NearestCell(new System.Numerics.Vector3(from.X, from.Y, from.Z), 200, 10) is not { } start)
        {
            return null;
        }
        var areas = AreaLabels.For(graph);
        if (areas.Nearest(graph, areas.Of(start), new System.Numerics.Vector3(x, y, z)) is not { } near)
        {
            return null;
        }
        var at = graph.Centre(near);
        return (at.X, at.Y, at.Z);
    }

    private static float Flat(float dx, float dz) => MathF.Sqrt((dx * dx) + (dz * dz));

    /// <summary>Map <paramref name="map"/>'s first arrival point on ground, or null.</summary>
    public Arrival? StartOn(WorldMap map)
    {
        ArgumentNullException.ThrowIfNull(map);
        return world.Arrivals(map.Id).FirstOrDefault(arrival => map.GroundAt(arrival.X, arrival.Z, arrival.Y, 200) is not null);
    }
}
