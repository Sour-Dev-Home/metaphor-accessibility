using Metaphor.Core.Navigation;

namespace Metaphor.FieldWalk;

/// <summary>The game's archive for a walk over real maps (#1871): <c>base.cpk</c> beside <c>METAPHOR_GAME_EXE</c>, read
/// in place, never copied. Its navmeshes are read once each and kept.</summary>
public sealed class GameArchive
{
    /// <summary>The archive's file name beside the game's exe.</summary>
    public const string FileName = "base.cpk";

    private readonly Dictionary<(int A, int B), WalkGraph?> graphs = [];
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
    public WalkGraph? Nav(int a, int b)
    {
        lock (gate)
        {
            if (!graphs.TryGetValue((a, b), out var graph))
            {
                using var archive = Open();
                graph = NavMeshSource.ArchivePath(a, b) is { } path && NavMeshFile.FromArchive(archive, path) is { } file
                    ? new WalkGraph(file)
                    : null;
                graphs[(a, b)] = graph;
            }
            return graph;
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
    private readonly string dataFolder;
    private readonly Func<Stream>? archive;

    /// <summary>Walks over the repository's <paramref name="dataFolder"/> (<c>data</c>) and its world model
    /// <paramref name="world"/>; the mod reads <paramref name="archive"/> when given.</summary>
    public RealWalks(string dataFolder, FieldFilesWorld world, Func<Stream>? archive)
    {
        ArgumentNullException.ThrowIfNull(dataFolder);
        ArgumentNullException.ThrowIfNull(world);
        this.dataFolder = dataFolder;
        this.world = world;
        this.archive = archive;
        rows = StoryData.Rows(System.IO.Path.Combine(dataFolder, "objectives", "row-setters.json"));
        triggers = StoryData.Triggers(System.IO.Path.Combine(dataFolder, "objectives", "story-triggers.json"));
    }

    /// <summary>Over the repository's data and the game's archive, when there is one.</summary>
    public static RealWalks Load(string dataFolder, GameArchive? game)
    {
        ArgumentNullException.ThrowIfNull(dataFolder);
        var world = FieldFilesWorld.Load(
            System.IO.Path.Combine(dataFolder, "fields", "maps"), (a, b) => game?.Nav(a, b));
        return new(dataFolder, world, game is null ? null : game.Open);
    }

    /// <summary>The world model walked.</summary>
    public FieldFilesWorld World => world;

    /// <summary>Chapter 1's rows.</summary>
    public IReadOnlyList<StoryRow> Rows => rows;

    /// <summary>The plan for <paramref name="row"/>: its first setter a walk can set off whose thing the world model
    /// places, and that map's first arrival on ground.</summary>
    public RowPlan Plan(StoryRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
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
                    problem ??= $"{setter.Field} has no arrival on its ground";
                    continue;
                }
                var (x, y, z) = thing is null ? (first.X, first.Y, first.Z) : Approach(map, thing);
                if (StartFor(map, x, y, z) is not { } start)
                {
                    problem ??= $"no arrival on map {map.Id} reaches its {setter.Thing ?? "thing"} on foot";
                    continue;
                }
                var goal = new WalkGoal(row.Target, map.Id, x, z, Confirm: setter.Walk == TriggerKind.Interact, Y: y);
                return new(row, setter, goal, start, null);
            }
        }
        return new(row, null, null, null, problem);
    }

    /// <summary>The fixture for <paramref name="plan"/>, which has a goal.</summary>
    public FieldFixture Fixture(RowPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        if (plan is not { Goal: { } goal, Start: { } start })
        {
            throw new ArgumentException($"row {plan.Row.Row} has no walk: {plan.Problem}", nameof(plan));
        }
        var graph = new StoryFlagGraph(rows, triggers, plan.Row, plan.Setter, world.FieldOf, world.FunctionOf);
        return new FieldFixture(world, graph, start, Goal: goal, Archive: archive, ModData: dataFolder);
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

    /// <summary>Map <paramref name="map"/>'s first arrival point on ground, or null.</summary>
    public Arrival? StartOn(WorldMap map)
    {
        ArgumentNullException.ThrowIfNull(map);
        return world.Arrivals(map.Id).FirstOrDefault(arrival => map.GroundAt(arrival.X, arrival.Z, arrival.Y, 200) is not null);
    }
}
