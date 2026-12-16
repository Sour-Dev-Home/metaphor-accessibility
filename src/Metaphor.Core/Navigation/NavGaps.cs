using System.Numerics;

namespace Metaphor.Core.Navigation;

/// <summary>Ways round the gaps in a map's <c>.NAV</c> cells that left the beacon with no route (#1580, by ear
/// 2026-12-04 on game build 548ddc95; docs/findings/navmesh-gaps-island-stairs-edge-static.md):
/// <list type="bullet">
/// <item>On the f_0150_001 cliff the player's cell was a one-cell island, the main area two cells away: every goal
/// failed from it (<see cref="OtherStarts"/>). On f_0150_004, 2026-12-05, it was an 8-cell one 8 cells from the road.
/// </item>
/// <item>On the f_0150_002 fort the stairs to the door aren't in the cells at all: the lower yard's edge and the upper
/// floor are 12 cells (240 units) apart across the ground and 117 units apart in height, with no cell between
/// (<see cref="Bridge"/>).</item>
/// <item>On f_0150_004 the objective's point lies 1280 units past the map's west edge, beyond any goal radius
/// (<see cref="EdgeGoal"/>).</item>
/// </list>
/// Each is tried only after the plain search has failed, and only off the game's thread.</summary>
internal static class NavGaps
{
    /// <summary>The most cells a start's area may have for it to count as an island the player isn't really on (the
    /// cliff's was one).</summary>
    public const int MaxStartIsland = 8;

    /// <summary>The widest gap a bridge crosses, in cells: the fort's stairs are 12 [NEEDS VERIFICATION by ear on other
    /// stairs].</summary>
    public const int BridgeCells = 15;

    /// <summary>The most cells of the player's area that a bridge is looked for from; past this, no bridge is tried.
    /// </summary>
    public const int MaxBridgeArea = 50_000;

    /// <summary>The edge cells nearest the target that a bridge is looked for from.</summary>
    public const int BridgeEdges = 200;

    /// <summary>The most bridges tried.</summary>
    public const int MaxBridgeTries = 4;

    /// <summary>When <paramref name="first"/> is on an island of at most <see cref="MaxStartIsland"/> cells, the
    /// walkable cell nearest <paramref name="start"/> of each other area within <paramref name="reach"/> cells, nearest
    /// first; else none. A start on a real area never jumps a wall.</summary>
    public static IEnumerable<NavCell> OtherStarts(
        WalkGraph graph, Vector3 start, float vertical, NavCell first, int reach)
    {
        if (Area(graph, first, MaxStartIsland) is not { } island)
        {
            yield break;
        }
        var areas = AreaLabels.For(graph);
        var seen = new HashSet<int> { areas.Of(first) };
        foreach (var cell in graph.CellsNear(start, vertical, reach))
        {
            if (!island.Contains(cell) && seen.Add(areas.Of(cell)))
            {
                yield return cell;
            }
        }
    }

    /// <summary>For a target past the mesh's edge: the first cell found walking back from <paramref name="target"/>
    /// toward <paramref name="player"/>, in steps of <see cref="NavRoutePlanner.GoalRadiusCells"/>, that isn't on a
    /// closed area of at most <see cref="MaxBridgeArea"/> cells without <paramref name="first"/> (f_0150_004's nearest
    /// cells to its marker are such an island, 31348 cells). The cell of the player's own area nearest the target is
    /// taken instead when it is nearer than that (#1871: on f_0001_002 the line to the inn's marker ran over roofs to a
    /// wall beside the player, 8,000 units short, where the street round the wall comes within 1,300: the virtual walk
    /// of row 9 on game build 548ddc95). Not from a start island (<see cref="MaxStartIsland"/> cells or fewer), which
    /// <see cref="OtherStarts"/> leaves. Null when there is none.</summary>
    public static NavCell? EdgeGoal(WalkGraph graph, Vector3 target, Vector3 player, NavCell first)
    {
        var onLine = EdgeGoalOnLine(graph, target, player, first);
        var areas = AreaLabels.For(graph);
        if (Area(graph, first, MaxStartIsland) is null &&
            areas.Of(first) is var own and >= 0 && areas.Nearest(graph, own, target) is { } nearest &&
            (onLine is not { } line || Ground(graph.Centre(nearest), target) < Ground(graph.Centre(line), target)))
        {
            return nearest;
        }
        return onLine;
    }

    /// <summary>The path over the area of <paramref name="first"/> to its cell nearest <paramref name="target"/> across
    /// the ground, for a target in an area no route reaches (#2021: f_0151_005's cells break for about 700 units, where
    /// pointing straight led into a wall far short of the break). The nearest cell may lie on a floor below or above
    /// the target; the straight line it stands in for has the same fault. Null from a start island, where the player isn't
    /// really standing, and when the player is within <see cref="NavRoutePlanner.StartRadiusCells"/> cells of it
    /// already. With <paramref name="floorKnown"/> the target's height is its floor's, and the cell nearest it in height
    /// as well as across the ground is taken: under map 159's marker that is the floor below it, not the one below
    /// that (#2048).</summary>
    public static IReadOnlyList<NavCell>? Lead(WalkGraph graph, NavCell first, Vector3 target, bool floorKnown = false)
    {
        var areas = AreaLabels.For(graph);
        return Area(graph, first, MaxStartIsland) is null &&
            areas.Nearest(graph, areas.Of(first), target, floorKnown) is { } end &&
            PathFinder.Path(graph, first, end) is { } path && path.Count > NavRoutePlanner.StartRadiusCells
            ? path
            : null;
    }

    /// <summary>The cells to head for instead of <paramref name="edge"/> when that isn't on the target's
    /// <paramref name="floor"/> (#2102: map 167's marker, past the upper floor's edge, took the lower floor's under it):
    /// each area's cell there nearest <paramref name="target"/>, nearest first, at most
    /// <see cref="ActionCrossings.IslandCells"/> further from it across the ground than the edge and not on an island
    /// (<see cref="MaxStartIsland"/> cells or fewer). None when the edge is on the floor.</summary>
    public static IEnumerable<NavCell> OnFloor(WalkGraph graph, NavCell edge, Vector3 target, FloorSpan floor)
    {
        var at = graph.Centre(edge);
        var within = Ground(at, target) + (ActionCrossings.IslandCells * graph.File.CellSize);
        return floor.Holds(at.Y) ? [] : AreaLabels.For(graph).NearestOn(graph, floor, target)
            .TakeWhile(cell => Ground(graph.Centre(cell), target) <= within)
            .Where(cell => Area(graph, cell, MaxStartIsland) is null);
    }

    // The first cell walking back from the target toward the player that isn't on a small closed area without first.
    private static NavCell? EdgeGoalOnLine(WalkGraph graph, Vector3 target, Vector3 player, NavCell first)
    {
        var length = Ground(target, player);
        var step = NavRoutePlanner.GoalRadiusCells * graph.File.CellSize;
        if (!(step > 0))
        {
            return null;
        }
        var islands = new List<HashSet<NavCell>>();
        for (var along = 0f; along < length; along += step)
        {
            var at = Vector3.Lerp(target, player, along / length);
            foreach (var cell in graph.CellsNear(at, float.PositiveInfinity, NavRoutePlanner.GoalRadiusCells))
            {
                if (islands.Exists(island => island.Contains(cell)))
                {
                    break;
                }
                if (Area(graph, cell, MaxBridgeArea) is not { } area || area.Contains(first))
                {
                    return cell;
                }
                islands.Add(area);
                break;
            }
        }
        return null;
    }

    /// <summary>A route from <paramref name="first"/> to <paramref name="goal"/> that crosses one gap the cells leave
    /// where the floor rises or falls: from an edge cell of the player's area to a cell of another at most
    /// <see cref="BridgeCells"/> across, more than <paramref name="climb"/> above or below it and no steeper than 45°
    /// (stairs or a slope too steep for the mesh, not a wall: flat gaps are left alone, as walls are). The paths to and
    /// from the gap, or null when none is found.</summary>
    public static (IReadOnlyList<NavCell> Lead, IReadOnlyList<NavCell> Onward)? Bridge(
        WalkGraph graph, NavCell first, NavCell goal, Vector3 target, float climb)
    {
        if (Area(graph, first, MaxBridgeArea) is not { } area)
        {
            return null;
        }
        foreach (var (from, to) in Pairs(graph, area, target, climb))
        {
            if (PathFinder.Path(graph, to, goal) is { } rest && PathFinder.Path(graph, first, from) is { } lead)
            {
                return (lead, rest);
            }
        }
        return null;
    }

    // The gaps out of area a bridge may cross, as Bridge says: for each of its BridgeEdges edge cells nearest toward, the
    // first cell of another area across from it, rising more than climb and no steeper than 45°; the narrowest
    // MaxBridgeTries, as (the area's edge cell, the cell across).
    private static IEnumerable<(NavCell Edge, NavCell Across)> Pairs(
        WalkGraph graph, HashSet<NavCell> area, Vector3 toward, float climb)
    {
        var edges = area.Where(cell => graph.Neighbours(cell).Count() < 4)
            .OrderBy(cell => Ground(graph.Centre(cell), toward))
            .Take(BridgeEdges);
        var pairs = new List<(NavCell Edge, NavCell Across, float Width)>();
        foreach (var edge in edges)
        {
            var at = graph.Centre(edge);
            foreach (var cell in graph.CellsNear(at, BridgeCells * graph.File.CellSize, BridgeCells))
            {
                var there = graph.Centre(cell);
                var across = Ground(there, at);
                var rise = MathF.Abs(there.Y - at.Y);
                if (!area.Contains(cell) && rise > climb && rise <= across)
                {
                    pairs.Add((edge, cell, across));
                    break;
                }
            }
        }
        return pairs.OrderBy(pair => pair.Width).Take(MaxBridgeTries).Select(pair => (pair.Edge, pair.Across));
    }

    /// <summary>The gaps into <paramref name="goal"/>'s area that <see cref="Bridge"/> would cross, seen from the goal's
    /// side (#1580: f_0151_003's kind-5 point beside a 355-cell ledge that only area 1 reaches, by a drop of 72): each an
    /// outside cell and the goal area's edge cell across from it, with the rest of the way from that edge cell to the
    /// goal. The goal area's edges nearest <paramref name="toward"/> come first, the narrowest gaps of those tried; at
    /// most <see cref="MaxBridgeTries"/>, none when the goal's area is past <see cref="MaxBridgeArea"/> cells.</summary>
    public static IEnumerable<(NavCell Outside, IReadOnlyList<NavCell> Onward)> Into(
        WalkGraph graph, NavCell goal, Vector3 toward, float climb)
    {
        if (Area(graph, goal, MaxBridgeArea) is not { } area)
        {
            yield break;
        }
        foreach (var (edge, outside) in Pairs(graph, area, toward, climb))
        {
            if (PathFinder.Path(graph, edge, goal) is { } onward)
            {
                yield return (outside, onward);
            }
        }
    }

    // Every cell linked to start, or null past limit.
    internal static HashSet<NavCell>? Area(WalkGraph graph, NavCell start, int limit)
    {
        var seen = new HashSet<NavCell> { start };
        var queue = new Queue<NavCell>();
        queue.Enqueue(start);
        while (queue.TryDequeue(out var cell))
        {
            foreach (var (_, next) in graph.Neighbours(cell))
            {
                if (seen.Add(next))
                {
                    if (seen.Count > limit)
                    {
                        return null;
                    }
                    queue.Enqueue(next);
                }
            }
        }
        return seen;
    }

    private static float Ground(Vector3 a, Vector3 b) => Vector2.Distance(new(a.X, a.Z), new(b.X, b.Z));
}
