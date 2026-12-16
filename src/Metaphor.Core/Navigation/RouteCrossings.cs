using System.Numerics;

namespace Metaphor.Core.Navigation;

/// <summary>The routes <see cref="NavRoutePlanner"/> makes over action crossings and holes (#2054, #1580), and the plans
/// they end in.</summary>
internal static class RouteCrossings
{
    // The first of starts and goals that a chain of crossings and gaps joins, one try a pair of areas, with its legs.
    internal static (NavCell Start, NavCell Goal, IReadOnlyList<ActionCrossings.Leg> Legs)? OverCrossings(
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
    internal static RoutePlan? OnFloor(
        WalkGraph graph, WalkGraph whole, Vector3 start, NavCell first, NavCell edge, Vector3 target, FloorSpan floor,
        List<ActionCrossing> open, FieldLinks spots, float vertical, bool avoiding, string player)
    {
        var areas = AreaLabels.For(graph);
        // The player's own area first: another's cell may be a little nearer, over jumps that aren't needed.
        var goals = NavGaps.OnFloor(graph, edge, target, floor).Take(NavRoutePlanner.MaxGoalTries)
            .OrderByDescending(cell => areas.Of(cell) == areas.Of(first)).ToList();
        IReadOnlyList<NavLink> gaps = [.. spots.Gaps, .. spots.Holes];
        var searched = 0;
        var reach = avoiding ? NavRoutePlanner.StartRadiusCells : NavGaps.BridgeCells;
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
                return RoutePlan.Failed(RouteOutcome.NoPath, NavRoutePlanner.Text($"{player} cell={NavRoutePlanner.Cell(graph, first)} searched={searched} path=none floor"));
            }
        }
        return found is not { } over ? null : Over(graph, over, first, target, edged: true, NavRoutePlanner.Text(
            $"{player} cell={NavRoutePlanner.Cell(graph, over.Start)} goal={NavRoutePlanner.Cell(graph, over.Goal)} goalY={graph.Centre(over.Goal).Y:0.#} tried={goals.IndexOf(over.Goal) + 1} searched={searched} floor"));
    }

    private static int Spots(IReadOnlyList<ActionCrossings.Leg> legs) => legs.Count(leg => leg.By is not null);

    // The plan over OverCrossings' legs, ending at target.
    internal static RoutePlan Over(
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
            .Select(c => NavRoutePlanner.Text($"({c.At.X:0},{c.At.Z:0})->({c.Land.X:0},{c.Land.Z:0})"));
        return new(
            RouteOutcome.Found, points,
            NavRoutePlanner.Text($"{cells} path={over.Legs.Sum(leg => leg.Path.Count)} corners={points.Count}{ActionCrossings.Walked(graph, over.Legs)}{(taken.Count > 0 ? " crossings=" : "")}{string.Join(";", spots)}{(edged ? " edge" : "")}"),
            edged ? graph.Centre(over.Goal) : null)
        { Crossings = taken };
    }

    // The points of ActionCrossings' legs, and which are crossings: each crossing's own spot then its landing, a gap's two
    // sides as below, and the last point standing for the target.
    internal static (List<Vector3> Points, List<RouteCrossing> Crossings) Join(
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
}
