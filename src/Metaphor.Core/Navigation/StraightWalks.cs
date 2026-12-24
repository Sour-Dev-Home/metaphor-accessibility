using System.Numerics;

namespace Metaphor.Core.Navigation;

/// <summary>Straight walks over the walking map routes use (#2457), what the beacon aims by: at the farthest corner of
/// its route a straight walk reaches (<see cref="RouteFollower.Step"/>). A map's file is named by <c>fileFor</c> and its
/// graph comes from <c>load</c>, the one the planner plans on (round props and off ledges as the settings say, so a
/// straight walk keeps the ledges' margin and a route's corner stays where the margin needs it); the test is
/// <see cref="PathFinder.Clear"/> between the cells each point stands on or nearest (<see cref="WalkGraph.WallStart"/>,
/// as the player stands in the border along a wall), on the line, and on lines <see cref="SideCells"/> either side of it
/// whose ends stand on cells themselves, so a walk a little off the line is clear too (by the virtual walks of #1871, a
/// walk that only just cleared a wall's corner or a step's edge left the player stuck; and a side line's end moved to
/// the nearest cell tested nothing beside a narrow way, where four sweep walks then stuck). Making that graph can take
/// a while (the ledges' margin), so it is asked for inside <c>run</c>, off the game's thread, at most every <see cref="RefreshMilliseconds"/> by
/// <c>milliseconds</c>; the last one made is used meanwhile. False while <c>on</c> says no, and before a graph of the
/// map is made: it never waits for one. The same graph tells what the player stands on (<see cref="Under"/>).</summary>
public sealed class StraightWalks(
    Func<int, (int A, int B)?> fileFor, Func<int, int, Task<WalkGraph?>?> load, Func<bool> on,
    Func<Func<WalkGraph?>, Task<WalkGraph?>> run, Func<long> milliseconds)
{
    /// <summary>How often the graph is asked for again, so a change of settings or blocked spots reaches the walks:
    /// the mod's own choice.</summary>
    public const long RefreshMilliseconds = 500;

    private readonly Lock gate = new();
    private (int A, int B)? shownFile;
    private WalkGraph? shown;
    private bool refreshing;
    private long? refreshedAt;

    /// <summary>Whether, on map <paramref name="mapId"/>, the straight line across the ground from
    /// <paramref name="start"/> to <paramref name="goal"/> crosses only steps a route takes: no wall, drop or climb on
    /// it. False when it can't tell.</summary>
    public bool Clear(int? mapId, Vector3 start, Vector3 goal)
    {
        if (!on() || mapId is not { } id || fileFor(id) is not { } file || Graph(file.A, file.B) is not { } graph)
        {
            return false;
        }
        if (graph.WallStart(start) is not { } first || graph.WallStart(goal) is not { } last ||
            !PathFinder.Clear(graph, first, last))
        {
            return false;
        }
        // Two more lines either side, so a walk that strays a little off the line still meets no wall or edge.
        var across = new Vector2(goal.Z - start.Z, start.X - goal.X);
        if (across.Length() < 1e-3f)
        {
            return true;
        }
        across = Vector2.Normalize(across) * (SideCells * graph.File.CellSize);
        var side = new Vector3(across.X, 0, across.Y);
        // At the floors the line itself is on: at the points' own heights 311 of 715 tests on map 565 found no cells
        // beside open ground, at the floors none (#2482: Metaphor.FieldWalk flag 0x3c54, straight aim on, build
        // 548ddc95).
        (start.Y, goal.Y) = (graph.Centre(first).Y, graph.Centre(last).Y);
        return Beside(graph, start + side, goal + side) && Beside(graph, start - side, goal - side);
    }

    /// <summary>What <paramref name="at"/> on map <paramref name="mapId"/> stands on (#2498), whatever <c>on</c> says;
    /// <see cref="Footing.Unknown"/> before a graph of the map is made.</summary>
    public Footing Under(int? mapId, Vector3 at) =>
        mapId is { } id && fileFor(id) is { } file && Graph(file.A, file.B) is { } graph
            ? LeftOutGround.Under(graph, at)
            : Footing.Unknown;

    /// <summary>Whether <c>on</c> says yes: <see cref="Clear"/> can.</summary>
    public bool On => on();

    /// <summary>How far, in cells, the two lines beside the walk's own lie from it.</summary>
    public const int SideCells = 2;

    // A side line: its ends on cells of their own (within the climb, as the ground is), never moved to the nearest, so
    // beside a way narrower than the lines lie apart it is no straight walk and the route's corners are walked.
    private static bool Beside(WalkGraph graph, Vector3 start, Vector3 goal) =>
        graph.CellAt(start, graph.Climb) is { } first && graph.CellAt(goal, graph.Climb) is { } last &&
        PathFinder.Clear(graph, first, last);

    /// <summary>The last graph of field file <c>f_&lt;a&gt;_&lt;b&gt;</c> made off the game's thread, or null before one
    /// is; asks for it again when it is due. Never waits.</summary>
    public WalkGraph? Graph(int a, int b)
    {
        var now = milliseconds();
        bool due;
        lock (gate)
        {
            due = !refreshing && (shownFile != (a, b) || refreshedAt is not { } at || now - at >= RefreshMilliseconds);
            if (due)
            {
                (refreshing, refreshedAt) = (true, now);
            }
        }
        if (due)
        {
            try
            {
                run(() => load(a, b) is { IsCompletedSuccessfully: true, Result: { } made } ? made : null)
                    .ContinueWith(done => Shown(a, b, done), CancellationToken.None,
                        TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
            }
            catch (InvalidOperationException)
            {
                // A runner shut down: the last graph stays, and a new one is asked for again when due.
                lock (gate)
                {
                    refreshing = false;
                }
            }
        }
        lock (gate)
        {
            return shownFile == (a, b) ? shown : null;
        }
    }

    // Keeps a graph made off the game's thread; a failed one shows none.
    private void Shown(int a, int b, Task<WalkGraph?> done)
    {
        lock (gate)
        {
            (shownFile, shown, refreshing) = ((a, b), done.IsCompletedSuccessfully ? done.Result : null, false);
        }
    }
}

/// <summary><c>routes</c>, whose <see cref="IRoutePlanner.Straight"/> is <c>straight</c>'s (#2457): the field's planner
/// with its straight walks, so the beacon's route follows them where it plans.</summary>
public sealed class StraightRoutePlanner(IRoutePlanner routes, StraightWalks straight) : IRoutePlanner
{
    /// <inheritdoc/>
    public RoutePlan Plan(int? mapId, Vector3 start, Vector3 target) => routes.Plan(mapId, start, target);

    /// <inheritdoc/>
    public RoutePlan Plan(int? mapId, Vector3 start, Vector3 target, Vector3? avoid) =>
        routes.Plan(mapId, start, target, avoid);

    /// <inheritdoc/>
    public RoutePlan Plan(int? mapId, Vector3 start, Vector3 target, Vector3? avoid, bool floorKnown) =>
        routes.Plan(mapId, start, target, avoid, floorKnown);

    /// <inheritdoc/>
    public RoutePlan Plan(int? mapId, Vector3 start, Vector3 target, Vector3? avoid, bool floorKnown, FloorSpan? floor) =>
        routes.Plan(mapId, start, target, avoid, floorKnown, floor);

    /// <inheritdoc/>
    public bool Straight(int? mapId, Vector3 start, Vector3 goal) => straight.Clear(mapId, start, goal);

    /// <inheritdoc/>
    public bool StraightAim => straight.On;

    /// <inheritdoc/>
    public Footing Under(int? mapId, Vector3 at) => straight.Under(mapId, at);
}
