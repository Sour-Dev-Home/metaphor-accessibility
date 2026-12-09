using System.Numerics;
using Metaphor.Core.Navigation;

namespace Metaphor.FieldGeometry;

/// <summary>A walkable area: cells joined by the navmesh's own links. <paramref name="Id"/> counts from 0, largest
/// first.</summary>
public readonly record struct WalkArea(int Id, int Cells, Vector3 Min, Vector3 Max);

/// <summary>The closest crossing between two areas the navmesh doesn't join: from a cell of <paramref name="From"/> to
/// one of <paramref name="To"/>, the distance across the ground and the rise. <paramref name="Surface"/> is whether the
/// source mesh (<see cref="NavSourceMesh"/>) has a walkable surface the whole way, sampled each cell, within the agent's
/// climb of the straight line between the two floors; <paramref name="Wall"/> whether a source triangle too steep to
/// walk crosses that line raised by the climb (a wall rather than a step); both null when the file has no source mesh.
/// A gap with a surface and no wall is a crossing the cells leave out, such as stairs.</summary>
public readonly record struct AreaGap(int From, int To, Vector3 Start, Vector3 End, float Across, float Rise,
    bool? Surface, bool? Wall = null)
{
    /// <summary>True when the source mesh shows a way across: a surface the whole way and no wall.</summary>
    public bool Crossable => Surface == true && Wall == false;
}

/// <summary>A navmesh's walkable areas and the gaps between them (#1619 item 1). A gap is a place where two areas
/// come within <see cref="GapCells"/> cells across the ground with a rise an agent could climb at the file's slope:
/// where missing stairs, a ramp or a door step may be (docs/findings/field-geometry-chapter1-static.md).</summary>
public sealed class AreaGraph
{
    /// <summary>How far apart, in cells, two areas' cells may be for a gap: the f_0150_002 camp's gate is 21 and its
    /// door_0004 18 (#1580, docs/findings/camp-gate-route-gap-static.md); 15 missed both.</summary>
    public const int GapCells = 24;

    /// <summary>The fewest cells an area needs to be listed and to have gaps.</summary>
    public const int MinCells = 50;

    /// <summary>How far apart, in world units, two gaps between the same areas must be to both be kept.</summary>
    public const float GapSpacing = 600;

    /// <summary>The most gaps kept between one pair of areas.</summary>
    public const int MaxGapsPerPair = 4;

    private readonly WalkGraph graph;
    private readonly int[][] areaOf;

    private AreaGraph(WalkGraph graph, int[][] areaOf, IReadOnlyList<WalkArea> areas, int smallAreas, int smallCells)
    {
        this.graph = graph;
        this.areaOf = areaOf;
        Areas = areas;
        SmallAreas = smallAreas;
        SmallCells = smallCells;
    }

    /// <summary>Every area of at least <see cref="MinCells"/> cells, largest first.</summary>
    public IReadOnlyList<WalkArea> Areas { get; }

    /// <summary>How many smaller areas there are, and their cells all told.</summary>
    public int SmallAreas { get; }

    /// <inheritdoc cref="SmallAreas"/>
    public int SmallCells { get; }

    /// <summary>Labels every walkable cell of <paramref name="graph"/> with its area.</summary>
    public static AreaGraph Build(WalkGraph graph)
    {
        ArgumentNullException.ThrowIfNull(graph);
        var tiles = graph.File.Tiles;
        var label = new int[tiles.Count][];
        for (var t = 0; t < tiles.Count; t++)
        {
            label[t] = new int[tiles[t].Width * tiles[t].Height];
            Array.Fill(label[t], -1);
        }
        var found = new List<(int Cells, Vector3 Min, Vector3 Max, int Raw)>();
        var queue = new Queue<NavCell>();
        for (var t = 0; t < tiles.Count; t++)
        {
            for (var y = 0; y < tiles[t].Height; y++)
            {
                for (var x = 0; x < tiles[t].Width; x++)
                {
                    var start = new NavCell(t, x, y);
                    if (label[t][Index(tiles[t], x, y)] >= 0 || !graph.IsWalkable(start))
                    {
                        continue;
                    }
                    found.Add(Flood(graph, label, start, found.Count, queue));
                }
            }
        }
        // Renumber largest first; small areas become -2 - their raw number, so they stay apart but aren't listed.
        var order = found.OrderByDescending(a => a.Cells).ThenBy(a => a.Raw).ToList();
        var renumber = new int[found.Count];
        var areas = new List<WalkArea>();
        var small = 0;
        var smallCells = 0;
        foreach (var area in order)
        {
            if (area.Cells >= MinCells)
            {
                renumber[area.Raw] = areas.Count;
                areas.Add(new(areas.Count, area.Cells, area.Min, area.Max));
            }
            else
            {
                renumber[area.Raw] = -2 - area.Raw;
                small++;
                smallCells += area.Cells;
            }
        }
        foreach (var tile in label)
        {
            for (var i = 0; i < tile.Length; i++)
            {
                tile[i] = tile[i] >= 0 ? renumber[tile[i]] : tile[i];
            }
        }
        return new(graph, label, areas, small, smallCells);
    }

    /// <summary>The listed area of the cell nearest <paramref name="position"/> (within <paramref name="radiusCells"/>
    /// cells across and the agent's climb plus <paramref name="maxVertical"/> up or down), or null when that cell is in a
    /// small area or there is none.</summary>
    public int? AreaAt(Vector3 position, float maxVertical, int radiusCells) =>
        graph.NearestCell(position, maxVertical, radiusCells) is { } cell && AreaOf(cell) is var area and >= 0
            ? area
            : null;

    /// <summary>The area <paramref name="cell"/> is in: a listed area's id, or a negative number for a small area or a
    /// cell that isn't walkable.</summary>
    public int AreaOf(NavCell cell) =>
        graph.IsWalkable(cell) ? areaOf[cell.Tile][Index(graph.File.Tiles[cell.Tile], cell.X, cell.Y)] : -1;

    /// <summary>The gaps between listed areas, ordered by the pair and then by distance across.</summary>
    public IReadOnlyList<AreaGap> Gaps(NavSourceMesh? source)
    {
        var columns = new Dictionary<(int, int), List<NavCell>>();
        var tiles = graph.File.Tiles;
        for (var t = 0; t < tiles.Count; t++)
        {
            for (var y = 0; y < tiles[t].Height; y++)
            {
                for (var x = 0; x < tiles[t].Width; x++)
                {
                    var cell = new NavCell(t, x, y);
                    if (AreaOf(cell) >= 0)
                    {
                        var key = graph.GridCell(cell);
                        if (!columns.TryGetValue(key, out var list))
                        {
                            columns[key] = list = [];
                        }
                        list.Add(cell);
                    }
                }
            }
        }
        var slope = MathF.Tan((source?.MaxSlope ?? 45) * MathF.PI / 180);
        var kept = new Dictionary<(int, int), List<AreaGap>>();
        foreach (var (key, cells) in columns)
        {
            foreach (var cell in cells)
            {
                var from = AreaOf(cell);
                if (graph.Neighbours(cell).Count() == 4)
                {
                    continue;
                }
                var start = graph.Centre(cell);
                for (var dz = -GapCells; dz <= GapCells; dz++)
                {
                    for (var dx = -GapCells; dx <= GapCells; dx++)
                    {
                        if (!columns.TryGetValue((key.Item1 + dx, key.Item2 + dz), out var near))
                        {
                            continue;
                        }
                        foreach (var other in near)
                        {
                            var to = AreaOf(other);
                            if (to <= from)
                            {
                                continue;
                            }
                            var end = graph.Centre(other);
                            var across = Vector2.Distance(new(start.X, start.Z), new(end.X, end.Z));
                            var rise = end.Y - start.Y;
                            if (MathF.Abs(rise) <= graph.Climb + (across * slope))
                            {
                                Keep(kept, new(from, to, start, end, across, rise, null));
                            }
                        }
                    }
                }
            }
        }
        return [.. kept.OrderBy(p => p.Key.Item1).ThenBy(p => p.Key.Item2)
            .SelectMany(p => p.Value.OrderBy(g => g.Across))
            .Select(g => source is null ? g : g with
            {
                Surface = HasSurface(source, g, graph.Climb),
                Wall = source.WallCrosses(g.Start + new Vector3(0, graph.Climb, 0), g.End + new Vector3(0, graph.Climb, 0)),
            })];
    }

    // Whether the source mesh has a walkable surface at every cell-sized step between the gap's two cells, each within
    // the climb of the straight line between their floors.
    private bool HasSurface(NavSourceMesh source, AreaGap gap, float climb)
    {
        var steps = Math.Max(1, (int)MathF.Ceiling(gap.Across / graph.File.CellSize));
        for (var i = 0; i <= steps; i++)
        {
            var at = Vector3.Lerp(gap.Start, gap.End, i / (float)steps);
            if (!source.WalkableHeights(at.X, at.Z).Any(h => MathF.Abs(h - at.Y) <= climb))
            {
                return false;
            }
        }
        return true;
    }

    private static void Keep(Dictionary<(int, int), List<AreaGap>> kept, AreaGap gap)
    {
        if (!kept.TryGetValue((gap.From, gap.To), out var list))
        {
            kept[(gap.From, gap.To)] = list = [];
        }
        var mid = Middle(gap);
        for (var i = 0; i < list.Count; i++)
        {
            if (Vector2.Distance(Middle(list[i]), mid) < GapSpacing)
            {
                if (Shorter(gap, list[i]))
                {
                    list[i] = gap;
                }
                return;
            }
        }
        if (list.Count < MaxGapsPerPair)
        {
            list.Add(gap);
            return;
        }
        var longest = list.Select((g, i) => (g, i)).Aggregate((a, b) => Shorter(a.g, b.g) ? b : a);
        if (Shorter(gap, longest.g))
        {
            list[longest.i] = gap;
        }
    }

    private static bool Shorter(AreaGap a, AreaGap b) =>
        a.Across < b.Across || (a.Across == b.Across && MathF.Abs(a.Rise) < MathF.Abs(b.Rise));

    private static Vector2 Middle(AreaGap gap) => new((gap.Start.X + gap.End.X) / 2, (gap.Start.Z + gap.End.Z) / 2);

    private static (int Cells, Vector3 Min, Vector3 Max, int Raw) Flood(WalkGraph graph, int[][] label, NavCell start,
        int raw, Queue<NavCell> queue)
    {
        var tiles = graph.File.Tiles;
        label[start.Tile][Index(tiles[start.Tile], start.X, start.Y)] = raw;
        queue.Enqueue(start);
        var cells = 0;
        var min = new Vector3(float.MaxValue);
        var max = new Vector3(float.MinValue);
        while (queue.TryDequeue(out var cell))
        {
            cells++;
            var centre = graph.Centre(cell);
            min = Vector3.Min(min, centre);
            max = Vector3.Max(max, centre);
            foreach (var (_, next) in graph.Neighbours(cell))
            {
                ref var mark = ref label[next.Tile][Index(tiles[next.Tile], next.X, next.Y)];
                if (mark < 0)
                {
                    mark = raw;
                    queue.Enqueue(next);
                }
            }
        }
        return (cells, min, max, raw);
    }

    private static int Index(NavTile tile, int x, int y) => (y * tile.Width) + x;
}
