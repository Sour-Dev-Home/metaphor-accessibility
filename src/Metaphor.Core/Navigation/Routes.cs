using System.Globalization;
using System.Numerics;

namespace Metaphor.Core.Navigation;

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

    // The detail's marker of a route that starts over ground the cells leave out (#2498).
    internal const string LeftOutMark = " left-out";

    private readonly Func<int, (int A, int B)?> fileFor;
    private readonly Func<int, int, Task<WalkGraph?>?> load;
    private readonly Func<int, int, FieldLinks?> links;
    private readonly Func<bool> gapBridges;
    private readonly Func<int, int, FieldLinks?> crossings;
    private readonly Func<int?, bool> usable;
    private readonly Func<int?, bool> ladders;
    private readonly Func<bool> moves;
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
    /// flag when omitted), and over the file's holes (<see cref="FieldLinks.Holes"/>, #1580). Its ladders
    /// (<see cref="FieldLinks.Ladders"/>, #2224) count as crossings too where <paramref name="ladders"/> allows them,
    /// given the flag that shuts each or null (none when omitted), and its moves within the map
    /// (<see cref="FieldLinks.Moves"/>, #2438) while <paramref name="moves"/> says so (off when omitted).</summary>
    public NavRoutePlanner(
        Func<int, (int A, int B)?> fileFor, Func<int, int, Task<WalkGraph?>?> load,
        Func<int, int, FieldLinks?>? links = null, Func<bool>? gapBridges = null,
        Func<int, int, FieldLinks?>? crossings = null, Func<int?, bool>? usable = null, Func<int?, bool>? ladders = null,
        Func<bool>? moves = null)
    {
        ArgumentNullException.ThrowIfNull(fileFor);
        ArgumentNullException.ThrowIfNull(load);
        this.fileFor = fileFor;
        this.load = load;
        this.links = links ?? ((_, _) => null);
        this.gapBridges = gapBridges ?? (() => false);
        this.crossings = crossings ?? ((_, _) => null);
        this.usable = usable ?? (flag => flag is null);
        this.ladders = ladders ?? (_ => false);
        this.moves = moves ?? (() => false);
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
    public RoutePlan Plan(int? mapId, Vector3 start, Vector3 target, Vector3? avoid, bool floorKnown, FloorSpan? floor) =>
        Plan(mapId, start, target, avoid, floorKnown, floor, spot: null);

    /// <summary>The most areas of the cells tried for one prompt box; each failed try searches a whole area.</summary>
    private const int MaxBoxTries = 3;

    // The route to the cell of box nearest target that one is found to (#2368): the player's own walkable area first,
    // then the others' nearest cells, which gaps or crossings may reach. Its end is the plan's Edge, so the beacon says
    // it is as near as the cells go. Null when none is reached.
    internal RoutePlan? PlanIntoBox(int mapId, Vector3 start, Vector3 target, Vector3? avoid, PromptBox box)
    {
        if (fileFor(mapId) is not { } named || load(named.A, named.B) is not { IsCompletedSuccessfully: true, Result: { } graph })
        {
            return null;
        }
        if (avoid is { } blockedSpot)
        {
            graph = graph.Avoiding(blockedSpot, AvoidRadius);
        }
        var areas = AreaLabels.For(graph);
        int? mine = graph.NearestCell(start, RouteSearch.Vertical(graph.File), StartRadiusCells) is { } first
            ? areas.Of(first)
            : null;
        // CellsNear looks no further than 32 cells from the target, whatever the box's size.
        var spots = graph.CellsNear(target with { Y = box.At.Y }, box.Rise, radiusCells: 32)
            .Where(cell => box.Holds(graph.Centre(cell)))
            .OrderBy(cell => Vector3.DistanceSquared(graph.Centre(cell), target with { Y = box.At.Y }))
            .DistinctBy(areas.Of)
            .OrderBy(cell => areas.Of(cell) != mine)
            .Take(MaxBoxTries);
        foreach (var spot in spots)
        {
            var at = graph.Centre(spot);
            var plan = Plan(mapId, start, at, avoid, floorKnown: true, floor: null, spot);
            if (plan.Outcome == RouteOutcome.Found)
            {
                return plan with { Edge = at, Detail = plan.Detail + " prompt-box" };
            }
        }
        return null;
    }

    // As the public Plan; with spot that cell is the only goal.
    private RoutePlan Plan(
        int? mapId, Vector3 start, Vector3 target, Vector3? avoid, bool floorKnown, FloorSpan? floor, NavCell? spot)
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
        var vertical = RouteSearch.Vertical(graph.File);
        var player = Text($"{file} player=({start.X:0.#},{start.Y:0.#},{start.Z:0.#})");
        var spots = crossings(a, b);
        List<ActionCrossing> open = spots is null ? []
            : [.. spots.Crossings.Concat(spots.Ladders).Where(c => usable(c.Flag) && (c.Kind != CrossingKind.Ladder || ladders(c.Shut))),
                .. moves() ? spots.Moves.Where(c => usable(c.Flag)) : []];
        var near = graph.NearestCell(start, vertical, StartRadiusCells);
        var crossed = near is null ? ActionCrossings.StartAt(graph, start, open, spots?.Holes ?? [], vertical) : null;
        // Over ground the cells leave out, by the edge that makes the whole walk shortest (#2498). Not round a spot to
        // avoid: it may stand on that ground, where no cell shows it.
        if (avoid is null && crossed is null && AcrossLeftOut(graph, start, target, vertical, floorKnown, spot, player) is { } overLeftOut)
        {
            return overLeftOut;
        }
        if ((near ?? crossed) is not { } first)
        {
            return RoutePlan.Failed(RouteOutcome.OffMesh, player + " cell=none");
        }
        var goals = (spot is { } only
            ? Enumerable.Repeat(only, 1)
            : RouteSearch.GoalCells(graph, target, vertical, floorKnown).Take(MaxGoalTries)).ToList();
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
            RouteCrossings.OnFloor(graph, read.Result, start, first, goals[0], target, wanted, open, spots!, vertical, avoid is not null, player) is { } onFloor)
        {
            return onFloor;
        }
        var (from, goal, path) = RouteSearch.Search(graph, first, goals, ref searched);
        // A start on an island the mesh left (#1580: the f_0150_001 cliff) tries the nearby cells of other areas. Not as
        // far when avoiding a spot: the cells left out round it would be jumped over, through the spot itself.
        var reach = avoid is null ? NavGaps.BridgeCells : StartRadiusCells;
        var others = path is null ? NavGaps.OtherStarts(graph, start, vertical, first, reach).ToList() : [];
        foreach (var other in RouteSearch.ByBestGoal(graph, others, goals))
        {
            if (RouteSearch.Search(graph, other, goals, ref searched) is { Path: not null } found)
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
            !(avoid is not null && read.Result is { } whole && RouteSearch.Search(whole, first, goals, ref searched).Path is not null);
        if (broken &&
            RouteCrossings.OverCrossings(
                graph, others.Prepend(first),
                [.. goals, .. spot is null ? ActionCrossings.BesideIsland(graph, goals[0], target, vertical) : []],
                open, [.. spots!.Gaps, .. spots.Holes], vertical, ref searched) is { } over &&
            (goals.Contains(over.Goal) || over.Legs.Any(leg => leg.By is not null)))
        {
            return RouteCrossings.Over(graph, over, first, target, edged || !goals.Contains(over.Goal), Text(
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
            // A kept edge goal with no path to it, as from a start island elsewhere, is looked for again.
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

    // The route from start on ground the cells leave out to the best goal (LeftOutGround.Path), its first corner the cell
    // the ground is left by, or null when it is on none or finds none.
    private static RoutePlan? AcrossLeftOut(
        WalkGraph graph, Vector3 start, Vector3 target, float vertical, bool floorKnown, NavCell? spot, string player)
    {
        if (LeftOutGround.Under(graph, start) != Footing.LeftOut)
        {
            return null;
        }
        var searched = 0;
        if ((spot ?? RouteSearch.GoalCells(graph, target, vertical, floorKnown).Select(cell => (NavCell?)cell).FirstOrDefault())
            is not { } goal || LeftOutGround.Path(graph, start, goal, ref searched) is not { } path)
        {
            return null;
        }
        List<Vector3> corners = [.. PathFinder.Corners(graph, path).Prepend(path[0]).Select(graph.Centre)];
        corners[^1] = target;
        return new(RouteOutcome.Found, corners, Text(
            $"{player} cell={Cell(graph, path[0])} goal={Cell(graph, goal)} goalY={graph.Centre(goal).Y:0.#} tried=1 searched={searched} path={path.Count} corners={corners.Count}{LeftOutMark}"));
    }

    // NavGaps.EdgeGoal, kept for the same graph, target and area of the player's. Kept into another area it leads to the
    // edge of the one left, though the new one may go nearer the target (#2482: Metaphor.FieldWalk's walk to flag 0x3c3d,
    // straight aim on, build 548ddc95: on map 189 the goal kept over a gap was 3,650 units from the marker, that of the
    // area come into 770, and the walk went past the first into a dead end). A start island (NavGaps.MaxStartIsland) is
    // no area the player came into: the goal kept stays, since OtherStarts leaves the island for it.
    private NavCell? EdgeGoal(WalkGraph graph, Vector3 target, Vector3 start, NavCell first)
    {
        var area = AreaLabels.For(graph).Of(first);
        if (edgeMemo is { } memo && memo.Graph == graph && memo.Target == target &&
            (memo.Area == area || NavGaps.Area(graph, first, NavGaps.MaxStartIsland) is not null))
        {
            return memo.Cell;
        }
        var cell = NavGaps.EdgeGoal(graph, target, start, first);
        if (cell is { } found)
        {
            edgeMemo = new(graph, target, area, found);
        }
        return cell;
    }

    private sealed record EdgeMemo(WalkGraph Graph, Vector3 Target, int Area, NavCell Cell);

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

    internal static string Cell(WalkGraph graph, NavCell cell)
    {
        var (column, row) = graph.GridCell(cell);
        return Text($"{cell.Tile}:{column},{row}");
    }

    internal static string Text(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
