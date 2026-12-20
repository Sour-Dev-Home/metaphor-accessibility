using System.Numerics;
using Metaphor.Core.Navigation;

namespace Metaphor.FieldWalk;

/// <summary><see cref="RealWalks.Reaches"/>'s answer, kept between asks (#2349): the cells a start cell's links join
/// are flooded once, over the same links <see cref="WalkGraph.IsReachable"/> searches, and every later ask from that
/// cell reads it. A flood is kept per start cell, not shared with the cells it holds: a link need not go both ways. The sweep's map reach asks from many places for many things, and each failed search walked
/// its whole area again. A map without a navmesh asks <see cref="RealWalks.Reaches"/>.</summary>
public sealed class FloodReach
{
    // How many flooded cells are kept before the floods are dropped: about a gigabyte at most, room for map 205's area
    // 0 (1,694,423 cells, data/fields/maps/f_0157_003.json) many times over.
    private const int MaxKeptCells = 20_000_000;

    private readonly Dictionary<(WalkGraph Graph, NavCell From), HashSet<NavCell>> floods = [];
    private int kept;

    /// <summary>Whether the ground joins (<paramref name="x"/>, <paramref name="y"/>, <paramref name="z"/>) to within
    /// 200 of (<paramref name="toX"/>, <paramref name="toY"/>, <paramref name="toZ"/>), as
    /// <see cref="RealWalks.Reaches"/>.</summary>
    public bool Reaches(WorldMap map, float x, float y, float z, float toX, float toY, float toZ)
    {
        ArgumentNullException.ThrowIfNull(map);
        if (map.Surface is not NavSurface { Graph: { } graph })
        {
            return RealWalks.Reaches(map, x, y, z, toX, toY, toZ);
        }
        if (graph.NearestCell(new Vector3(x, y, z), 200, 10) is not { } from)
        {
            return false;
        }
        var joined = Flood(graph, from);
        return graph.CellsNear(new Vector3(toX, toY, toZ), 200, 10).Take(8).Any(joined.Contains);
    }

    private HashSet<NavCell> Flood(WalkGraph graph, NavCell from)
    {
        if (floods.TryGetValue((graph, from), out var found))
        {
            return found;
        }
        var cells = new HashSet<NavCell>();
        if (graph.IsWalkable(from))
        {
            cells.Add(from);
            var queue = new Queue<NavCell>([from]);
            while (queue.TryDequeue(out var cell))
            {
                foreach (var (_, next) in graph.Neighbours(cell))
                {
                    if (cells.Add(next))
                    {
                        queue.Enqueue(next);
                    }
                }
            }
        }
        if (kept + cells.Count > MaxKeptCells)
        {
            floods.Clear();
            kept = 0;
        }
        floods[(graph, from)] = cells;
        kept += cells.Count;
        return cells;
    }
}
