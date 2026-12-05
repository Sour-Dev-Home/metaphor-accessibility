using System.Globalization;
using System.Numerics;

namespace Metaphor.Core.Navigation;

/// <summary>What came of planning a route.</summary>
public enum RouteOutcome
{
    /// <summary>A path joins the two; <see cref="RoutePlan.Corners"/> holds it.</summary>
    Found,

    /// <summary>The map's navmesh is still being read; asking again shortly may find it.</summary>
    Loading,

    /// <summary>No navmesh for the map: its id unread, no file for it, or the file unreadable.</summary>
    NoNavMesh,

    /// <summary>The player or the target isn't on, or near, a walkable cell of the map's navmesh.</summary>
    OffMesh,

    /// <summary>Both are on the navmesh, but no path joins them within the search's bound.</summary>
    NoPath,
}

/// <summary>A planned route (#690).</summary>
/// <param name="Outcome">What came of it.</param>
/// <param name="Corners">On <see cref="RouteOutcome.Found"/>, the points to walk to in turn, the last the target's own
/// position; otherwise empty.</param>
/// <param name="Detail">What was read, as numbers and file names, for the development log.</param>
public sealed record RoutePlan(RouteOutcome Outcome, IReadOnlyList<Vector3> Corners, string Detail)
{
    /// <summary>A plan that found no route.</summary>
    public static RoutePlan Failed(RouteOutcome outcome, string detail) => new(outcome, [], detail);
}

/// <summary>Plans walking routes on the player's map. Called off the game's thread.</summary>
public interface IRoutePlanner
{
    /// <summary>The route on map <paramref name="mapId"/> from <paramref name="start"/> to <paramref name="target"/>, in the
    /// game's units (<c>X</c> and <c>Z</c> across the ground, <c>Y</c> up). The target is the caller's choice (the
    /// objective, a door, or later the story order's next step, #1619); a planner only finds the way to it.</summary>
    RoutePlan Plan(int? mapId, Vector3 start, Vector3 target);
}

/// <summary>Routes over the map's <c>.NAV</c> cells (#690): the player's and the target's nearest walkable cells,
/// <see cref="PathFinder.Path"/> between them and <see cref="PathFinder.Corners"/>, as cell centres, ending at the
/// target's own position. The world-to-cell transform is <see cref="WalkGraph.CellAt"/>'s: the game's positions taken as
/// the file's coordinates, same units and axes, <c>Y</c> up [NEEDS VERIFICATION]; the log's cell for the player's
/// position is the check. Thread-safe: the graphs are read-only.</summary>
public sealed class NavRoutePlanner : IRoutePlanner
{
    /// <summary>How many cells across the player's cell is looked for, when the position isn't on one (the walkable
    /// area is eroded along walls by the agent's radius).</summary>
    public const int StartRadiusCells = 6;

    /// <summary>As <see cref="StartRadiusCells"/>, for the target: a chest or door may stand off the walkable cells.
    /// </summary>
    public const int GoalRadiusCells = 12;

    /// <summary>How far from the target, in cells, other cells are tried as the goal when the nearest one has no path
    /// from the player (a door in a wall snapped to its far side, #918) [NEEDS VERIFICATION by ear].</summary>
    public const int GoalRetryRadiusCells = 5;

    /// <summary>The most goal cells tried for one route; each failed try searches the player's whole connected area.
    /// </summary>
    public const int MaxGoalTries = 12;

    private readonly Func<int, (int A, int B)?> fileFor;
    private readonly Func<int, int, Task<WalkGraph?>?> load;
    private readonly Func<int, int, FieldLinks?> links;
    // The last goal found for a target past the mesh's edge: every replan toward it would walk back again (a second on
    // f_0150_004, #1580). Swapped whole, so a plan on another thread reads one or the other.
    private volatile EdgeMemo? edgeMemo;

    /// <summary>A planner that names a map's file with <paramref name="fileFor"/> and gets its graph from
    /// <paramref name="load"/> (as <see cref="NavMeshSource.Load"/>), never waiting on a read that hasn't finished.
    /// <paramref name="links"/> gives a file's decoded crossable gaps (as <see cref="FieldLinks.For"/>; none when
    /// omitted): a field with them routes between areas over those gaps first (#652); <see cref="NavGaps.Bridge"/>
    /// stays the last resort, and the only one for a field without them.</summary>
    public NavRoutePlanner(
        Func<int, (int A, int B)?> fileFor, Func<int, int, Task<WalkGraph?>?> load,
        Func<int, int, FieldLinks?>? links = null)
    {
        ArgumentNullException.ThrowIfNull(fileFor);
        ArgumentNullException.ThrowIfNull(load);
        this.fileFor = fileFor;
        this.load = load;
        this.links = links ?? ((_, _) => null);
    }

    /// <inheritdoc/>
    public RoutePlan Plan(int? mapId, Vector3 start, Vector3 target)
    {
        if (mapId is not { } id)
        {
            return RoutePlan.Failed(RouteOutcome.NoNavMesh, "map id unread");
        }
        if (fileFor(id) is not { } named || NavMeshSource.ArchivePath(named.A, named.B) is null)
        {
            return RoutePlan.Failed(RouteOutcome.NoNavMesh, Text($"map={id} file=none"));
        }
        var (a, b) = named;
        var file = Text($"map={id} file=f_{a:D4}_{b:D3}");
        var read = load(a, b);
        if (read is { IsCompleted: false })
        {
            return RoutePlan.Failed(RouteOutcome.Loading, file + " loading");
        }
        if (read is not { IsCompletedSuccessfully: true, Result: { } graph })
        {
            return RoutePlan.Failed(RouteOutcome.NoNavMesh, file + " unreadable");
        }
        var vertical = Vertical(graph.File);
        var player = Text($"{file} player=({start.X:0.#},{start.Y:0.#},{start.Z:0.#})");
        if (graph.NearestCell(start, vertical, StartRadiusCells) is not { } first)
        {
            return RoutePlan.Failed(RouteOutcome.OffMesh, player + " cell=none");
        }
        var goals = GoalCells(graph, target, vertical).Take(MaxGoalTries).ToList();
        // A target past the mesh's edge (#1580: f_0150_004's marker, 1280 units out) takes a cell on the way to it.
        if (goals.Count == 0 && EdgeGoal(graph, target, start, first) is { } edge)
        {
            goals.Add(edge);
        }
        if (goals.Count == 0)
        {
            return RoutePlan.Failed(RouteOutcome.OffMesh, Text($"{player} cell={Cell(graph, first)} goal=none"));
        }
        var (from, goal, path) = Search(graph, first, goals);
        // A start on an island the mesh left (#1580: the f_0150_001 cliff) tries the nearby cells of other areas.
        foreach (var other in path is null ? NavGaps.OtherStarts(graph, start, vertical, first) : [])
        {
            if (Search(graph, other, goals) is { Path: not null } found)
            {
                (from, goal, path) = found;
                break;
            }
        }
        var bridged = "";
        IReadOnlyList<NavCell> cut = [];
        var decoded = links(a, b)?.Gaps;
        if (path is not null)
        {
            cut = PathFinder.Corners(graph, path);
        }
        if (path is null && decoded is { Count: > 0 })
        {
            // Stairs the cells leave out (#652: the f_0150_002 fort's yard and upper floor): the mesh's crossable gaps
            // join the areas. The bridge below stays the last resort (finding's "What guidance should use instead").
            foreach (var candidate in goals)
            {
                if (NavAreas.Route(graph, first, candidate, decoded, vertical) is { } legs)
                {
                    (from, goal) = (first, candidate);
                    cut = Join(graph, legs);
                    path = [.. legs.SelectMany(leg => leg)];
                    bridged = Text($" gaps={string.Join(";", legs.Skip(1).Select(leg => Cell(graph, leg[0])))}");
                    break;
                }
            }
        }
        if (path is null && NavGaps.Bridge(graph, first, goals[0], target, graph.Climb) is { } bridge)
        {
            // Stairs or a slope missing from the cells (#1580: the f_0150_002 fort): across the gap as a straight leg.
            (from, goal) = (first, goals[0]);
            cut = [.. PathFinder.Corners(graph, bridge.Lead), bridge.Onward[0], .. PathFinder.Corners(graph, bridge.Onward)];
            path = [.. bridge.Lead, .. bridge.Onward];
            bridged = Text($" bridge={Cell(graph, bridge.Lead[^1])}->{Cell(graph, bridge.Onward[0])}");
        }
        var cells = Text($"{player} cell={Cell(graph, from)} goal={Cell(graph, goal)} goalY={graph.Centre(goal).Y:0.#} tried={goals.IndexOf(goal) + 1}");
        if (path is null)
        {
            // A kept edge goal that no longer has a path (the player moved to another area) is looked for again.
            edgeMemo = null;
            return RoutePlan.Failed(RouteOutcome.NoPath, cells + " path=none");
        }
        var corners = cut.Select(graph.Centre).ToList();
        if (corners.Count == 0)
        {
            corners.Add(target);
        }
        else
        {
            corners[^1] = target;
        }
        return new(RouteOutcome.Found, corners, Text($"{cells} path={path.Count} corners={corners.Count}{bridged}"));
    }

    // NavGaps.EdgeGoal, kept for the same graph and target.
    private NavCell? EdgeGoal(WalkGraph graph, Vector3 target, Vector3 start, NavCell first)
    {
        if (edgeMemo is { } memo && memo.Graph == graph && memo.Target == target)
        {
            return memo.Cell;
        }
        var cell = NavGaps.EdgeGoal(graph, target, start, first);
        if (cell is { } found)
        {
            edgeMemo = new(graph, target, found);
        }
        return cell;
    }

    private sealed record EdgeMemo(WalkGraph Graph, Vector3 Target, NavCell Cell);

    // The corners of NavAreas.Route's legs: each gap's near side (the last of a leg) and far side (the first of the
    // next) in turn, so the beacon aims across the stairs rather than at a corner beyond them.
    private static List<NavCell> Join(WalkGraph graph, IReadOnlyList<IReadOnlyList<NavCell>> legs)
    {
        var corners = new List<NavCell>();
        for (var i = 0; i < legs.Count; i++)
        {
            if (i > 0)
            {
                // A first leg of one cell is the player's own: not a corner to aim at.
                if ((i > 1 || legs[0].Count > 1) && (corners.Count == 0 || corners[^1] != legs[i - 1][^1]))
                {
                    corners.Add(legs[i - 1][^1]);
                }
                corners.Add(legs[i][0]);
            }
            corners.AddRange(PathFinder.Corners(graph, legs[i]));
        }
        return corners;
    }

    // The first of goals with a path from start, as before (#918): the last tried and no path when none has one.
    private static (NavCell Start, NavCell Goal, IReadOnlyList<NavCell>? Path) Search(
        WalkGraph graph, NavCell start, List<NavCell> goals)
    {
        foreach (var goal in goals)
        {
            if (PathFinder.Path(graph, start, goal) is { } path)
            {
                return (start, goal, path);
            }
        }
        return (start, goals[^1], null);
    }

    // The cells to try as the route's goal, best first (#918, #919). The nearest cell at about the target's height comes
    // first, as before. A door or chest in a wall may snap to the wall's far side, so then the cells within
    // GoalRetryRadiusCells of the target on any side follow. A target whose height matches no floor (the guide takes the
    // player's own height for a point the game gives only across the ground) then takes the nearest cells at any height.
    private static IEnumerable<NavCell> GoalCells(WalkGraph graph, Vector3 target, float vertical)
    {
        var seen = new HashSet<NavCell>();
        var first = graph.CellsNear(target, vertical, GoalRadiusCells).Take(1);
        foreach (var cell in first.Concat(graph.CellsNear(target, vertical, GoalRetryRadiusCells)))
        {
            if (seen.Add(cell))
            {
                yield return cell;
            }
        }
        foreach (var cell in graph.CellsNear(target, float.PositiveInfinity, GoalRadiusCells))
        {
            if (seen.Add(cell))
            {
                yield return cell;
            }
        }
    }

    // How far above or below a position its cell's floor may be: the agent's height, or 200 units when the file gives
    // none [NEEDS VERIFICATION: by the log's cells].
    private static float Vertical(NavMeshFile file) =>
        float.IsFinite(file.WalkableHeight) && file.WalkableHeight > 0 ? file.WalkableHeight : 200;

    private static string Cell(WalkGraph graph, NavCell cell)
    {
        var (column, row) = graph.GridCell(cell);
        return Text($"{cell.Tile}:{column},{row}");
    }

    private static string Text(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}

/// <summary>One step of <see cref="RouteFollower"/>.</summary>
/// <param name="Aim">The point to guide toward, or null when there is no route (guide straight to the target).</param>
/// <param name="Replan">Why a new route is wanted, or null when none is.</param>
public readonly record struct RouteStep(Vector3? Aim, string? Replan);

/// <summary>Follows a planned route (#690): aims at the next corner, moves on within <see cref="AdvanceRadius"/>, and
/// asks for a new route when the player is more than <see cref="OffPathDistance"/> from the leg being walked or makes no
/// progress toward its corner for <see cref="StuckMilliseconds"/> (the files miss the game's run-time obstacles). With
/// no route it asks again after <see cref="RetryMilliseconds"/> (<see cref="LoadingRetryMilliseconds"/> while the
/// navmesh loads). It asks once and waits for <see cref="Accept"/>. Distances are across the ground (<c>X</c>,
/// <c>Z</c>), in the game's units; the values are ours, to tune by ear [NEEDS VERIFICATION by ear]. Not thread-safe.
/// </summary>
public sealed class RouteFollower
{
    /// <summary>How near a corner counts as passed: five 20-unit cells.</summary>
    public const double AdvanceRadius = 100;

    /// <summary>How far from the leg being walked asks for a new route: eight 20-unit cells.</summary>
    public const double OffPathDistance = 160;

    /// <summary>How near the corner a step must bring the player to count as progress: one cell.</summary>
    public const double ProgressDistance = 20;

    /// <summary>How long without progress asks for a new route.</summary>
    public const long StuckMilliseconds = 3000;

    /// <summary>How long after a plan that found no route the next is asked for.</summary>
    public const long RetryMilliseconds = 5000;

    /// <summary>As <see cref="RetryMilliseconds"/>, while the map's navmesh loads.</summary>
    public const long LoadingRetryMilliseconds = 500;

    private IReadOnlyList<Vector3> corners = [];
    private int index;
    private Vector2 legStart;
    private bool requested;
    private RouteOutcome? last;
    private long acceptedAt;
    private double best;
    private long bestAt;

    /// <summary>Whether a route is being followed.</summary>
    public bool HasRoute => corners.Count > 0;

    /// <summary>The index in the route of the corner aimed at.</summary>
    public int Corner => index;

    /// <summary>Forgets the route and any plan asked for, so the next <see cref="Step"/> asks for one.</summary>
    public void Reset()
    {
        corners = [];
        requested = false;
        last = null;
    }

    /// <summary>Takes the plan last asked for, planned from <paramref name="from"/>: its route on
    /// <see cref="RouteOutcome.Found"/>, otherwise none.</summary>
    public void Accept(RoutePlan plan, Vector3 from, long now)
    {
        ArgumentNullException.ThrowIfNull(plan);
        requested = false;
        last = plan.Outcome;
        acceptedAt = now;
        corners = plan.Outcome == RouteOutcome.Found ? plan.Corners : [];
        index = 0;
        legStart = Flat(from);
        best = double.PositiveInfinity;
        bestAt = now;
    }

    /// <summary>Moves on to the player at <paramref name="player"/>: the corner to aim at, and whether to plan anew.
    /// </summary>
    public RouteStep Step(Vector3 player, long now)
    {
        var at = Flat(player);
        if (corners.Count == 0)
        {
            if (requested)
            {
                return new(null, null);
            }
            var wait = last == RouteOutcome.Loading ? LoadingRetryMilliseconds : RetryMilliseconds;
            if (last is not null && now - acceptedAt < wait)
            {
                return new(null, null);
            }
            requested = true;
            return new(null, last is null ? "start" : "retry");
        }
        while (index < corners.Count - 1 && Vector2.Distance(at, Flat(corners[index])) <= AdvanceRadius)
        {
            legStart = Flat(corners[index]);
            index++;
            best = double.PositiveInfinity;
            bestAt = now;
        }
        var aim = corners[index];
        if (requested)
        {
            return new(aim, null);
        }
        var distance = Vector2.Distance(at, Flat(aim));
        if (distance < best - ProgressDistance || double.IsPositiveInfinity(best))
        {
            (best, bestAt) = (distance, now);
        }
        string? why = null;
        if (SegmentDistance(at, legStart, Flat(aim)) > OffPathDistance)
        {
            why = "off path";
        }
        else if (now - bestAt >= StuckMilliseconds)
        {
            why = "stuck";
        }
        requested = why is not null;
        return new(aim, why);
    }

    private static Vector2 Flat(Vector3 v) => new(v.X, v.Z);

    private static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
    {
        var ab = b - a;
        var length = ab.LengthSquared();
        var t = length < 1e-6f ? 0 : Math.Clamp(Vector2.Dot(p - a, ab) / length, 0, 1);
        return Vector2.Distance(p, a + (t * ab));
    }
}
