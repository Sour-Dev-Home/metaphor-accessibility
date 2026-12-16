using System.Runtime.CompilerServices;

namespace Metaphor.Core.Navigation;

/// <summary>Each walkable cell's area (#652): the cells joined by links whose floors differ by no more than the climb,
/// the step <see cref="PathFinder.Path"/> takes, in either direction. Two cells in different areas have no path, so a
/// route skips their search. Worked out once per graph, in one pass over flat arrays: a walk over f_0150_001's
/// 522,035-cell area with a dictionary took about 1.7 s and 130 MB on the first press (NavAreasTimingTests).
/// Thread-safe.</summary>
public sealed class AreaLabels
{
    private static readonly ConditionalWeakTable<WalkGraph, Lazy<AreaLabels>> Cache = [];

    // Tile t's cells are labels[firstCell[t]..], row by row.
    private readonly int[] firstCell;
    private readonly int[] widths;
    private readonly int[] heights;
    private readonly int[] labels;

    private AreaLabels(WalkGraph graph)
    {
        var tiles = graph.File.Tiles;
        firstCell = new int[tiles.Count + 1];
        widths = new int[tiles.Count];
        heights = new int[tiles.Count];
        for (var t = 0; t < tiles.Count; t++)
        {
            (widths[t], heights[t]) = (tiles[t].Width, tiles[t].Height);
            firstCell[t + 1] = firstCell[t] + (widths[t] * heights[t]);
        }
        var parent = new int[firstCell[^1]];
        for (var i = 0; i < parent.Length; i++)
        {
            parent[i] = i;
        }
        for (var t = 0; t < tiles.Count; t++)
        {
            for (var y = 0; y < tiles[t].Height; y++)
            {
                for (var x = 0; x < tiles[t].Width; x++)
                {
                    var cell = new NavCell(t, x, y);
                    if (!graph.IsWalkable(cell))
                    {
                        parent[Index(cell)] = -1;
                        continue;
                    }
                    var floor = graph.Centre(cell).Y;
                    for (var side = 0; side < 4; side++)
                    {
                        if (graph.Neighbour(cell, side) is { } next &&
                            MathF.Abs(graph.Centre(next).Y - floor) <= graph.Climb)
                        {
                            Union(parent, Index(cell), Index(next));
                        }
                    }
                }
            }
        }
        // Areas numbered from 0 in cell order; -1 for a cell that isn't walkable.
        labels = new int[parent.Length];
        var number = new Dictionary<int, int>();
        for (var i = 0; i < parent.Length; i++)
        {
            if (parent[i] < 0)
            {
                labels[i] = -1;
                continue;
            }
            var root = Find(parent, i);
            if (!number.TryGetValue(root, out var area))
            {
                number[root] = area = number.Count;
            }
            labels[i] = area;
        }
        Count = number.Count;
    }

    /// <summary>How many areas the graph has.</summary>
    public int Count { get; }

    /// <summary><paramref name="graph"/>'s labels, worked out on the first call for that graph and kept with it; a call
    /// while another works them out waits for it.</summary>
    public static AreaLabels For(WalkGraph graph)
    {
        ArgumentNullException.ThrowIfNull(graph);
        return Cache.GetValue(graph, g => new Lazy<AreaLabels>(() => new AreaLabels(g))).Value;
    }

    /// <summary><paramref name="cell"/>'s area, or -1 when it isn't a walkable cell of the graph.</summary>
    public int Of(NavCell cell) =>
        cell.Tile >= 0 && cell.Tile < widths.Length && cell.X >= 0 && cell.X < widths[cell.Tile] && cell.Y >= 0 &&
        cell.Y < heights[cell.Tile]
            ? labels[Index(cell)]
            : -1;

    /// <summary>The cell of <paramref name="area"/> nearest <paramref name="target"/> across the ground, or null when the
    /// area has none; one pass over <paramref name="graph"/>'s cells, the graph these labels were worked out for.
    /// With <paramref name="withHeight"/>, how far it is above or below the target counts too (#2048).
    /// </summary>
    public NavCell? Nearest(WalkGraph graph, int area, System.Numerics.Vector3 target, bool withHeight = false)
    {
        ArgumentNullException.ThrowIfNull(graph);
        NavCell? best = null;
        var bestDistance = float.PositiveInfinity;
        for (var t = 0; t < widths.Length; t++)
        {
            for (var y = 0; y < heights[t]; y++)
            {
                for (var x = 0; x < widths[t]; x++)
                {
                    var cell = new NavCell(t, x, y);
                    if (labels[Index(cell)] != area)
                    {
                        continue;
                    }
                    var centre = graph.Centre(cell);
                    var distance = ((centre.X - target.X) * (centre.X - target.X)) + ((centre.Z - target.Z) * (centre.Z - target.Z)) +
                        (withHeight ? (centre.Y - target.Y) * (centre.Y - target.Y) : 0);
                    if (distance < bestDistance)
                    {
                        (best, bestDistance) = (cell, distance);
                    }
                }
            }
        }
        return best;
    }

    /// <summary>Of each area with ground on <paramref name="floor"/>, its cell there nearest <paramref name="target"/> across
    /// the ground, nearest first; one pass over <paramref name="graph"/>'s cells, as <see cref="Nearest"/>.</summary>
    public IReadOnlyList<NavCell> NearestOn(WalkGraph graph, FloorSpan floor, System.Numerics.Vector3 target)
    {
        ArgumentNullException.ThrowIfNull(graph);
        var best = new Dictionary<int, (NavCell Cell, float Distance)>();
        for (var t = 0; t < widths.Length; t++)
        {
            for (var y = 0; y < heights[t]; y++)
            {
                for (var x = 0; x < widths[t]; x++)
                {
                    var cell = new NavCell(t, x, y);
                    if (labels[Index(cell)] is not (>= 0 and var area) || graph.Centre(cell) is var centre && !floor.Holds(centre.Y))
                    {
                        continue;
                    }
                    var distance = ((centre.X - target.X) * (centre.X - target.X)) + ((centre.Z - target.Z) * (centre.Z - target.Z));
                    if (!best.TryGetValue(area, out var known) || distance < known.Distance)
                    {
                        best[area] = (cell, distance);
                    }
                }
            }
        }
        return [.. best.Values.OrderBy(found => found.Distance).Select(found => found.Cell)];
    }

    private int Index(NavCell cell) => firstCell[cell.Tile] + cell.X + (cell.Y * widths[cell.Tile]);

    private static int Find(int[] parent, int i)
    {
        while (parent[i] != i)
        {
            parent[i] = parent[parent[i]];
            i = parent[i];
        }
        return i;
    }

    private static void Union(int[] parent, int a, int b)
    {
        var (ra, rb) = (Find(parent, a), Find(parent, b));
        if (ra != rb)
        {
            parent[Math.Max(ra, rb)] = Math.Min(ra, rb);
        }
    }
}
