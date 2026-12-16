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
/// position. On <see cref="RouteOutcome.NoPath"/>, the way over the player's own area to its cell nearest the target
/// (<see cref="NavGaps.Lead"/>), then the target, or empty with nowhere nearer to lead; otherwise empty.</param>
/// <param name="Detail">What was read, as numbers and file names, for the development log.</param>
/// <param name="Edge">For a target past the walkable cells' edge, the centre of the cell the route was planned to
/// (<see cref="NavGaps.EdgeGoal"/>), or on <see cref="RouteOutcome.NoPath"/> where the lead ends: as near as the cells
/// go. Null otherwise.</param>
public sealed record RoutePlan(RouteOutcome Outcome, IReadOnlyList<Vector3> Corners, string Detail, Vector3? Edge = null)
{
    /// <summary>The action crossings on the way (#2054), in order; none on most routes.</summary>
    public IReadOnlyList<RouteCrossing> Crossings { get; init; } = [];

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

    /// <summary>As <see cref="Plan(int?, Vector3, Vector3)"/>, going around <paramref name="avoid"/> (#1755: a spot the
    /// player is stuck at, an object the map's files miss). A planner that can't avoid a spot plans as before.</summary>
    RoutePlan Plan(int? mapId, Vector3 start, Vector3 target, Vector3? avoid) => Plan(mapId, start, target);

    /// <summary>As <see cref="Plan(int?, Vector3, Vector3, Vector3?)"/>; with <paramref name="floorKnown"/> the target's
    /// height is its floor's, so ground above or below it is no way there (#2048): with none on its floor reached, the plan is
    /// <see cref="RouteOutcome.NoPath"/>. A planner that can't tell plans as before.</summary>
    RoutePlan Plan(int? mapId, Vector3 start, Vector3 target, Vector3? avoid, bool floorKnown) =>
        Plan(mapId, start, target, avoid);

    /// <summary>As <see cref="Plan(int?, Vector3, Vector3, Vector3?, bool)"/>; <paramref name="floor"/> is the target's floor
    /// when only that is known, not its ground's height (#2102): a target past the cells' edge is then led to on that
    /// floor when the crossings reach it. A planner that can't tell plans as before.</summary>
    RoutePlan Plan(int? mapId, Vector3 start, Vector3 target, Vector3? avoid, bool floorKnown, FloorSpan? floor) =>
        Plan(mapId, start, target, avoid, floorKnown);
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

    /// <summary>How far, in game units across the ground, from the spot to avoid its cells are left out of a plan that
    /// avoids it (#1755): the mod's own choice, a little under one step of the nearby list (100 units); to tune by
    /// ear.</summary>
    public const float AvoidRadius = 90;

    /// <summary>How far from the target, in cells, other cells are tried as the goal when the nearest one has no path
    /// from the player (a door in a wall snapped to its far side, #918) [NEEDS VERIFICATION by ear].</summary>
    public const int GoalRetryRadiusCells = 5;

    /// <summary>The most goal cells tried for one route; each failed try searches the player's whole connected area.
    /// </summary>
    public const int MaxGoalTries = 12;

    /// <summary>How many cells a search that found no path must have closed for the other goals not to be tried (#652:
    /// twelve such searches took four seconds). It bounds only wasted work: a search that finds its path may close more
    /// (#2035).</summary>
    public const int LongFailedSearch = 200_000;

    private readonly Func<int, (int A, int B)?> fileFor;
    private readonly Func<int, int, Task<WalkGraph?>?> load;
    private readonly Func<int, int, FieldLinks?> links;
    private readonly Func<bool> gapBridges;
    private readonly Func<int, int, FieldLinks?> crossings;
    private readonly Func<int?, bool> usable;
    // The last goal found for a target past the mesh's edge: every replan toward it would walk back again (a second on
    // f_0150_004, #1580). Swapped whole, so a plan on another thread reads one or the other.
    private volatile EdgeMemo? edgeMemo;

    /// <summary>A planner that names a map's file with <paramref name="fileFor"/> and gets its graph from
    /// <paramref name="load"/> (as <see cref="NavMeshSource.Load"/>), never waiting on a read that hasn't finished.
    /// <paramref name="links"/> gives a file's decoded crossable gaps (as <see cref="FieldLinks.For"/>; none when
    /// omitted): a field with them routes between areas over those gaps first (#652); <see cref="NavGaps.Bridge"/>
    /// stays the last resort, and the only one for a field without them. While <paramref name="gapBridges"/> says so
    /// (off when omitted), a route the bridge can't make from the player's area tries one over the gaps to a bridge into
    /// the goal's area (#1580). <paramref name="crossings"/> gives a file's action crossings (as
    /// <see cref="FieldLinks.ForCrossings"/>; none when omitted): when all of that finds nothing, a route goes over those
    /// that <paramref name="usable"/> allows, given the story flag each waits for or null (#2054; every one without a
    /// flag when omitted), and over the file's holes (<see cref="FieldLinks.Holes"/>, #1580).</summary>
    public NavRoutePlanner(
        Func<int, (int A, int B)?> fileFor, Func<int, int, Task<WalkGraph?>?> load,
        Func<int, int, FieldLinks?>? links = null, Func<bool>? gapBridges = null,
        Func<int, int, FieldLinks?>? crossings = null, Func<int?, bool>? usable = null)
    {
        ArgumentNullException.ThrowIfNull(fileFor);
        ArgumentNullException.ThrowIfNull(load);
        this.fileFor = fileFor;
        this.load = load;
        this.links = links ?? ((_, _) => null);
        this.gapBridges = gapBridges ?? (() => false);
        this.crossings = crossings ?? ((_, _) => null);
        this.usable = usable ?? (flag => flag is null);
    }

    /// <inheritdoc/>
    public RoutePlan Plan(int? mapId, Vector3 start, Vector3 target) => Plan(mapId, start, target, null);

    /// <inheritdoc/>
    public RoutePlan Plan(int? mapId, Vector3 start, Vector3 target, Vector3? avoid) =>
        Plan(mapId, start, target, avoid, floorKnown: false);

    /// <inheritdoc/>
    public RoutePlan Plan(int? mapId, Vector3 start, Vector3 target, Vector3? avoid, bool floorKnown) =>
        Plan(mapId, start, target, avoid, floorKnown, floor: null);

    /// <inheritdoc/>
    public RoutePlan Plan(int? mapId, Vector3 start, Vector3 target, Vector3? avoid, bool floorKnown, FloorSpan? floor)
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
        if (avoid is { } blockedSpot)
        {
            graph = graph.Avoiding(blockedSpot, AvoidRadius);
            file += " avoiding";
        }
        var vertical = Vertical(graph.File);
        var player = Text($"{file} player=({start.X:0.#},{start.Y:0.#},{start.Z:0.#})");
        var spots = crossings(a, b);
        List<ActionCrossing> open = spots is null ? [] : [.. spots.Crossings.Where(c => usable(c.Flag))];
        if ((graph.NearestCell(start, vertical, StartRadiusCells) ?? ActionCrossings.StartAt(graph, start, open, spots?.Holes ?? [], vertical))
            is not { } first)
        {
            return RoutePlan.Failed(RouteOutcome.OffMesh, player + " cell=none");
        }
        var goals = GoalCells(graph, target, vertical, floorKnown).Take(MaxGoalTries).ToList();
        // A target past the mesh's edge (#1580: f_0150_004's marker, 1280 units out) takes a cell on the way to it.
        var edged = false;
        if (goals.Count == 0 && EdgeGoal(graph, target, start, first) is { } edge)
        {
            goals.Add(edge);
            edged = true;
        }
        if (goals.Count == 0)
        {
            return RoutePlan.Failed(RouteOutcome.OffMesh, Text($"{player} cell={Cell(graph, first)} goal=none"));
        }
        var searched = 0;
        // That cell may be on another floor than the target's (#2102: map 167's lower door, under the way on to 168).
        if (edged && open.Count > 0 && floor is { } wanted &&
            OnFloor(graph, read.Result, start, first, goals[0], target, wanted, open, spots!, vertical, avoid is not null, player) is { } onFloor)
        {
            return onFloor;
        }
        var (from, goal, path) = Search(graph, first, goals, ref searched);
        // A start on an island the mesh left (#1580: the f_0150_001 cliff) tries the nearby cells of other areas. Not as
        // far when avoiding a spot: the cells left out round it would be jumped over, through the spot itself.
        var reach = avoid is null ? NavGaps.BridgeCells : StartRadiusCells;
        var others = path is null ? NavGaps.OtherStarts(graph, start, vertical, first, reach).ToList() : [];
        foreach (var other in ByBestGoal(graph, others, goals))
        {
            if (Search(graph, other, goals, ref searched) is { Path: not null } found)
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
            // join the areas. The bridge below stays the last resort (finding's "What guidance should use instead"). One
            // try an area: another goal in it takes the same chain of gaps. A start on an island tries its others too.
            var areas = AreaLabels.For(graph);
            var tried = new HashSet<(NavCell Start, int Area)>();
            foreach (var (begin, candidate) in goals.SelectMany(_ => others.Prepend(first), (candidate, begin) => (begin, candidate)))
            {
                if (tried.Add((begin, areas.Of(candidate))) && NavAreas.Route(graph, begin, candidate, decoded, vertical, ref searched) is { } legs)
                {
                    (from, goal) = (begin, candidate);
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
        if (path is null && decoded is { Count: > 0 } && gapBridges())
        {
            // A bridge into the goal's area from an area only the decoded gaps reach (#1580: f_0151_003's kind-5 ledge,
            // which the bridge above crossed only from an arrival beside it; docs/findings/objective-route-check-chapter-1-static.md).
            foreach (var (outside, onward) in NavGaps.Into(graph, goals[0], start, graph.Climb))
            {
                if (NavAreas.Route(graph, first, outside, decoded, vertical, ref searched) is { } legs)
                {
                    (from, goal) = (first, goals[0]);
                    var across = Join(graph, legs);
                    across.Add(onward[0]);
                    across.AddRange(PathFinder.Corners(graph, onward));
                    cut = across;
                    var walked = legs.SelectMany(leg => leg).ToList();
                    walked.AddRange(onward);
                    path = walked;
                    bridged = Text($" gaps={string.Join(";", legs.Skip(1).Select(leg => Cell(graph, leg[0])))} bridge={Cell(graph, outside)}->{Cell(graph, onward[0])}");
                    break;
                }
            }
        }
        // Avoiding a spot can cut a walkable way in two (#1755): that is no break to cross.
        var broken = path is null && (open.Count > 0 || spots is { Holes.Count: > 0 }) &&
            !(avoid is not null && read.Result is { } whole && Search(whole, first, goals, ref searched).Path is not null);
        if (broken &&
            OverCrossings(
                graph, others.Prepend(first), [.. goals, .. ActionCrossings.BesideIsland(graph, goals[0], target, vertical)],
                open, [.. spots!.Gaps, .. spots.Holes], vertical, ref searched) is { } over &&
            (goals.Contains(over.Goal) || over.Legs.Any(leg => leg.By is not null)))
        {
            return Over(graph, over, first, target, edged || !goals.Contains(over.Goal), Text(
                $"{player} cell={Cell(graph, over.Start)} goal={Cell(graph, over.Goal)} goalY={graph.Centre(over.Goal).Y:0.#} tried={goals.IndexOf(over.Goal) + 1} searched={searched}"));
        }
        if (path is null)
        {
            // The best goal and the number of candidates (#1580: naming the last of twelve read as a goal snapped to
            // another floor).
            goal = goals[0];
        }
        var tries = path is null ? goals.Count : goals.IndexOf(goal) + 1;
        var cells = Text($"{player} cell={Cell(graph, from)} goal={Cell(graph, goal)} goalY={graph.Centre(goal).Y:0.#} tried={tries} searched={searched}");
        if (path is null)
        {
            // A kept edge goal that no longer has a path (the player moved to another area) is looked for again.
            edgeMemo = null;
            // Not round a spot to avoid (#1755): the cells left out there cut the way, not the files.
            if (avoid is null && NavGaps.Lead(graph, first, target, floorKnown) is { } lead)
            {
                // Not the whole way, but nearer than the straight line gets (#2021).
                return new(RouteOutcome.NoPath,
                    [.. PathFinder.Corners(graph, lead).Select(graph.Centre), target],
                    Text($"{cells} path=none lead={Cell(graph, lead[^1])} leadPath={lead.Count}"),
                    graph.Centre(lead[^1]));
            }
            return RoutePlan.Failed(RouteOutcome.NoPath, cells + " path=none");
        }
        // Off an island the way starts at the other area's cell: without it the beacon would aim across the hole between.
        var corners = (from == first ? cut : cut.Prepend(from)).Select(graph.Centre).ToList();
        if (corners.Count == 0)
        {
            corners.Add(target);
        }
        else
        {
            corners[^1] = target;
        }
        // An edge goal's cell is where the ground stops (#1871 row 9: the inn's door, its marker inside), so the beacon
        // can say the player is as near as the cells go; the route still aims on, as an exit past the edge needs.
        Vector3? edgeAt = edged ? graph.Centre(goal) : null;
        return new(RouteOutcome.Found, corners, Text($"{cells} path={path.Count} corners={corners.Count}{bridged}{(edged ? " edge" : "")}"), edgeAt);
    }

    // The first of starts and goals that a chain of crossings and gaps joins, one try a pair of areas, with its legs.
    private static (NavCell Start, NavCell Goal, IReadOnlyList<ActionCrossings.Leg> Legs)? OverCrossings(
        WalkGraph graph, IEnumerable<NavCell> starts, List<NavCell> goals, List<ActionCrossing> open, IReadOnlyList<NavLink> gaps,
        float vertical, ref int searched)
    {
        var areas = AreaLabels.For(graph);
        var tried = new HashSet<(NavCell Start, int Area)>();
        var begins = starts.ToList();
        foreach (var (begin, goal) in goals.SelectMany(_ => begins, (goal, begin) => (begin, goal)))
        {
            if (tried.Add((begin, areas.Of(goal))) &&
                ActionCrossings.Route(graph, begin, goal, open, gaps, vertical, ref searched) is { } legs)
            {
                return (begin, goal, legs);
            }
        }
        return null;
    }

    // The plan to the edge nearest target on its own floor, when edge isn't on it and the crossings lead there; null to plan
    // as without the floor. Around a spot (#1755), which can cut a walkable way, not over more crossings than on the whole
    // mesh: then there is no path, rather than one back to the wrong floor's edge, and the next plan is without the spot.
    private static RoutePlan? OnFloor(
        WalkGraph graph, WalkGraph whole, Vector3 start, NavCell first, NavCell edge, Vector3 target, FloorSpan floor,
        List<ActionCrossing> open, FieldLinks spots, float vertical, bool avoiding, string player)
    {
        var areas = AreaLabels.For(graph);
        // The player's own area first: another's cell may be a little nearer, over jumps that aren't needed.
        var goals = NavGaps.OnFloor(graph, edge, target, floor).Take(MaxGoalTries)
            .OrderByDescending(cell => areas.Of(cell) == areas.Of(first)).ToList();
        IReadOnlyList<NavLink> gaps = [.. spots.Gaps, .. spots.Holes];
        var searched = 0;
        var reach = avoiding ? StartRadiusCells : NavGaps.BridgeCells;
        var starts = NavGaps.OtherStarts(graph, start, vertical, first, reach).Prepend(first).ToList();
        var found = OverCrossings(graph, starts, goals, open, gaps, vertical, ref searched);
        if (avoiding)
        {
            if (OverCrossings(whole, starts, goals, open, gaps, vertical, ref searched) is not { } uncut)
            {
                return null;
            }
            if (found is not { } around || Spots(around.Legs) > Spots(uncut.Legs))
            {
                return RoutePlan.Failed(RouteOutcome.NoPath, Text($"{player} cell={Cell(graph, first)} searched={searched} path=none floor"));
            }
        }
        return found is not { } over ? null : Over(graph, over, first, target, edged: true, Text(
            $"{player} cell={Cell(graph, over.Start)} goal={Cell(graph, over.Goal)} goalY={graph.Centre(over.Goal).Y:0.#} tried={goals.IndexOf(over.Goal) + 1} searched={searched} floor"));
    }

    private static int Spots(IReadOnlyList<ActionCrossings.Leg> legs) => legs.Count(leg => leg.By is not null);

    // The plan over OverCrossings' legs, ending at target.
    private static RoutePlan Over(
        WalkGraph graph, (NavCell Start, NavCell Goal, IReadOnlyList<ActionCrossings.Leg> Legs) over, NavCell first,
        Vector3 target, bool edged, string cells)
    {
        var (points, taken) = Join(graph, over.Legs, over.Start == first);
        if (points.Count == 0)
        {
            points.Add(target);
        }
        points[^1] = target;
        var spots = taken.Select(c => (At: points[c.Corner], Land: points[c.Corner + 1]))
            .Select(c => Text($"({c.At.X:0},{c.At.Z:0})->({c.Land.X:0},{c.Land.Z:0})"));
        return new(
            RouteOutcome.Found, points,
            Text($"{cells} path={over.Legs.Sum(leg => leg.Path.Count)} corners={points.Count}{ActionCrossings.Walked(graph, over.Legs)}{(taken.Count > 0 ? " crossings=" : "")}{string.Join(";", spots)}{(edged ? " edge" : "")}"),
            edged ? graph.Centre(over.Goal) : null)
        { Crossings = taken };
    }

    // The points of ActionCrossings' legs, and which are crossings: each crossing's own spot then its landing, a gap's two
    // sides as below, and the last point standing for the target.
    private static (List<Vector3> Points, List<RouteCrossing> Crossings) Join(
        WalkGraph graph, IReadOnlyList<ActionCrossings.Leg> legs, bool fromPlayer)
    {
        var points = new List<Vector3>();
        var crossings = new List<RouteCrossing>();
        for (var i = 0; i < legs.Count; i++)
        {
            var (by, path) = legs[i];
            if (by is { } spot)
            {
                points.Add(spot.At);
                crossings.Add(new(points.Count - 1, spot.Reach, spot.Kind));
                points.Add(spot.Land);
            }
            else if (i > 0 || !fromPlayer)
            {
                points.Add(graph.Centre(path[0]));
            }
            points.AddRange(PathFinder.Corners(graph, path).Select(graph.Centre));
        }
        if (crossings.Count > 0 && crossings[^1].Corner == points.Count - 2)
        {
            // Nothing to walk after the last landing: the target is a point of its own.
            points.Add(default);
        }
        return (points, crossings);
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

    // Starts with a goal in their area, the best goal's area first: a nearer area across a wall from the target may hold
    // only a fallback goal.
    private static IEnumerable<NavCell> ByBestGoal(WalkGraph graph, List<NavCell> starts, List<NavCell> goals)
    {
        var areas = AreaLabels.For(graph);
        return starts.Select(start => (Start: start, Goal: goals.FindIndex(goal => areas.Of(goal) == areas.Of(start))))
            .Where(s => s.Goal >= 0).OrderBy(s => s.Goal).Select(s => s.Start);
    }

    // The first of goals with a path from start, as before (#918): the last tried and no path when none has one. A goal
    // in another area has none, so isn't searched (#652: twelve searches of 200,000 cells took four seconds a press at
    // f_0150_001's size). After a search that closed LongFailedSearch cells for nothing the rest, a few cells away, would
    // cost as much; one that ended short of it (a one-way link) leaves the next goal tried, as before.
    private static (NavCell Start, NavCell Goal, IReadOnlyList<NavCell>? Path) Search(
        WalkGraph graph, NavCell start, List<NavCell> goals, ref int searched)
    {
        var areas = AreaLabels.For(graph);
        var area = areas.Of(start);
        foreach (var goal in goals)
        {
            if (areas.Of(goal) != area)
            {
                continue;
            }
            var path = PathFinder.Find(graph, start, goal, out var closed);
            searched += closed;
            if (path is not null)
            {
                return (start, goal, path);
            }
            if (closed >= LongFailedSearch)
            {
                break;
            }
        }
        return (start, goals[^1], null);
    }

    // The cells to try as the route's goal, best first (#918, #919). The nearest cell at about the target's height comes
    // first, as before. A door or chest in a wall may snap to the wall's far side, so then the cells within
    // GoalRetryRadiusCells of the target on any side follow. A target whose height matches no floor (the guide takes the
    // player's own height for a point the game gives only across the ground) then takes the nearest cells at any height;
    // with floorKnown only when there is none at the target's height (#2048).
    private static IEnumerable<NavCell> GoalCells(WalkGraph graph, Vector3 target, float vertical, bool floorKnown)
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
        if (floorKnown && seen.Count > 0)
        {
            yield break;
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
