using System.Numerics;

namespace Metaphor.Core.Navigation;

/// <summary>Routes between a map's walkable areas over its decoded crossable gaps (#652;
/// docs/findings/field-geometry-chapter1-static.md, "What guidance should use instead"). An area is a set of linked
/// cells; the f_0150_002 fort's lower yard and upper floor are two, joined only by stairs that the cells leave out. A*
/// over the gaps picks which to cross, with the straight distance across the ground between them as each step's cost;
/// <see cref="PathFinder.Path"/> then walks each area's leg, the areas being <see cref="AreaLabels"/>'.
/// Thread-safe.</summary>
internal static class NavAreas
{
    /// <summary>How far, in cells, a gap's end may lie from a walkable cell to count: the data's ends are cell centres.
    /// </summary>
    public const int SnapCells = 1;

    /// <summary>The legs of a route from <paramref name="start"/> to <paramref name="goal"/> through
    /// <paramref name="links"/>: each leg a cell path within one area, a gap crossed from each leg's last cell to the
    /// next one's first. One leg when both are in the same area; null when no chain of gaps joins their areas or a leg's
    /// search fails. <paramref name="searched"/> gains the cells the legs' searches closed.
    /// </summary>
    public static IReadOnlyList<IReadOnlyList<NavCell>>? Route(
        WalkGraph graph, NavCell start, NavCell goal, IReadOnlyList<NavLink> links, float vertical, ref int searched)
    {
        var labels = AreaLabels.For(graph);
        var ends = new List<(NavCell Cell, int Area)>();
        foreach (var link in links)
        {
            if (graph.NearestCell(link.Start, vertical, SnapCells) is { } a &&
                graph.NearestCell(link.End, vertical, SnapCells) is { } b)
            {
                // Ends 2i and 2i + 1 are one gap's two sides: i ^ 1 is the other side.
                ends.Add((a, labels.Of(a)));
                ends.Add((b, labels.Of(b)));
            }
        }
        var crossings = Chain(graph, start, labels.Of(start), goal, labels.Of(goal), ends);
        if (crossings is null)
        {
            return null;
        }
        var legs = new List<IReadOnlyList<NavCell>>();
        var from = start;
        foreach (var end in crossings)
        {
            var leg = PathFinder.Find(graph, from, ends[end].Cell, out var closed);
            searched += closed;
            if (leg is null)
            {
                return null;
            }
            legs.Add(leg);
            from = ends[end ^ 1].Cell;
        }
        var last = PathFinder.Find(graph, from, goal, out var lastClosed);
        searched += lastClosed;
        if (last is null)
        {
            return null;
        }
        legs.Add(last);
        return legs;
    }

    // A* over the gaps' ends: the ends entered, in order (each crossed to its other side), or null when none joins.
    private static List<int>? Chain(
        WalkGraph graph, NavCell start, int startArea, NavCell goal, int goalArea, List<(NavCell Cell, int Area)> ends)
    {
        // Node -1 is the start; node n >= 0 stands on ends[n], having crossed to it.
        const int Start = -1;
        var goalAt = graph.Centre(goal);
        var cost = new Dictionary<int, float> { [Start] = 0 };
        var parent = new Dictionary<int, int>();
        var open = new PriorityQueue<int, float>();
        open.Enqueue(Start, Ground(graph.Centre(start), goalAt));
        var closed = new HashSet<int>();
        while (open.TryDequeue(out var node, out _))
        {
            if (!closed.Add(node))
            {
                continue;
            }
            var (cell, area) = node == Start ? (start, startArea) : ends[node];
            if (area == goalArea)
            {
                var path = new List<int>();
                for (var at = node; at != Start; at = parent[at])
                {
                    // The node is the far side; the end entered is its other side.
                    path.Add(at ^ 1);
                }
                path.Reverse();
                return path;
            }
            var here = graph.Centre(cell);
            for (var entry = 0; entry < ends.Count; entry++)
            {
                if (ends[entry].Area != area || closed.Contains(entry ^ 1))
                {
                    continue;
                }
                var there = graph.Centre(ends[entry].Cell);
                var across = entry ^ 1;
                var far = graph.Centre(ends[across].Cell);
                var total = cost[node] + Ground(here, there) + Ground(there, far);
                if (!cost.TryGetValue(across, out var known) || total < known)
                {
                    cost[across] = total;
                    parent[across] = node;
                    open.Enqueue(across, total + Ground(far, goalAt));
                }
            }
        }
        return null;
    }
    private static float Ground(Vector3 a, Vector3 b) => Vector2.Distance(new(a.X, a.Z), new(b.X, b.Z));
}
