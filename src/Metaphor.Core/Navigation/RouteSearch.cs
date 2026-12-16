using System.Numerics;

namespace Metaphor.Core.Navigation;

/// <summary>The cells <see cref="NavRoutePlanner"/> tries as a route's goal and the search from a start to them.</summary>
internal static class RouteSearch
{
    // Starts with a goal in their area, the best goal's area first: a nearer area across a wall from the target may hold
    // only a fallback goal.
    internal static IEnumerable<NavCell> ByBestGoal(WalkGraph graph, List<NavCell> starts, List<NavCell> goals)
    {
        var areas = AreaLabels.For(graph);
        return starts.Select(start => (Start: start, Goal: goals.FindIndex(goal => areas.Of(goal) == areas.Of(start))))
            .Where(s => s.Goal >= 0).OrderBy(s => s.Goal).Select(s => s.Start);
    }

    // The first of goals with a path from start, as before (#918): the last tried and no path when none has one. A goal
    // in another area has none, so isn't searched (#652: twelve searches of 200,000 cells took four seconds a press at
    // f_0150_001's size). After a search that closed NavRoutePlanner.LongFailedSearch cells for nothing the rest, a few cells away, would
    // cost as much; one that ended short of it (a one-way link) leaves the next goal tried, as before.
    internal static (NavCell Start, NavCell Goal, IReadOnlyList<NavCell>? Path) Search(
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
            if (closed >= NavRoutePlanner.LongFailedSearch)
            {
                break;
            }
        }
        return (start, goals[^1], null);
    }

    // The cells to try as the route's goal, best first (#918, #919). The nearest cell at about the target's height comes
    // first, as before. A door or chest in a wall may snap to the wall's far side, so then the cells within
    // NavRoutePlanner.GoalRetryRadiusCells of the target on any side follow. A target whose height matches no floor (the guide takes the
    // player's own height for a point the game gives only across the ground) then takes the nearest cells at any height;
    // with floorKnown only when there is none at the target's height (#2048).
    internal static IEnumerable<NavCell> GoalCells(WalkGraph graph, Vector3 target, float vertical, bool floorKnown)
    {
        var seen = new HashSet<NavCell>();
        var first = graph.CellsNear(target, vertical, NavRoutePlanner.GoalRadiusCells).Take(1);
        foreach (var cell in first.Concat(graph.CellsNear(target, vertical, NavRoutePlanner.GoalRetryRadiusCells)))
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
        foreach (var cell in graph.CellsNear(target, float.PositiveInfinity, NavRoutePlanner.GoalRadiusCells))
        {
            if (seen.Add(cell))
            {
                yield return cell;
            }
        }
    }

    // How far above or below a position its cell's floor may be: the agent's height, or 200 units when the file gives
    // none [NEEDS VERIFICATION: by the log's cells].
    internal static float Vertical(NavMeshFile file) =>
        float.IsFinite(file.WalkableHeight) && file.WalkableHeight > 0 ? file.WalkableHeight : 200;
}
