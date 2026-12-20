using System.Numerics;
using Metaphor.Core.Navigation;

namespace Metaphor.FieldGeometry;

/// <summary>How far a ledge drops: <see cref="Step"/> up to 100 below the cells, <see cref="Fall"/> up to 300,
/// <see cref="High"/> beyond, <see cref="Open"/> when the triangle mesh has no floor below at all. The bands are ours,
/// for speech; the game has none.</summary>
public enum DropBand
{
    Step,
    Fall,
    High,
    Open,
}

/// <summary>A run of walkable cells whose edge drops away: the world-model area it bounds, its two ends on the edge,
/// how many cell sides it spans, the band of its deepest side (open only when no side has a floor below), the least and most drop under it (null when open), the way out over the edge (a unit
/// ground vector, x and z), and points along it at least <see cref="FieldEdges.PointSpacing"/> apart, the ends first, for
/// nearness: a run may turn corners, so the ends alone don't trace it.</summary>
public sealed record Ledge(int Area, Vector3 From, Vector3 To, int Cells, DropBand Band, float? Drop, float? MaxDrop,
    Vector2 Out, IReadOnlyList<Vector3> Points);

/// <summary>A run of cells that climbs: stairs (the <c>.NAV</c> cells' area 62) or a ramp (other cells as steep), its
/// world-model area, its low and high ends, its cell count, its rise, and the way up (a unit ground vector).</summary>
public sealed record Slope(string Kind, int Area, Vector3 Bottom, Vector3 Top, int Cells, float Rise, Vector2 Up);

/// <summary>A run of walkable cells of area 12, read as the <c>colmat_watersurface</c> material: its bounds and cell count
/// (docs/findings/field-area-ids-footstep-materials-static.md).</summary>
public sealed record WaterArea(int Area, Vector3 Min, Vector3 Max, int Cells);

/// <summary>A field's edges and heights (#2197): <see cref="Ledges"/>, <see cref="Slopes"/> and
/// <see cref="Water"/>, read from the <c>.NAV</c> cells and the triangle mesh before them
/// (docs/findings/field-edges-and-heights-static.md). On game build 548ddc95… (Steam build 18330018).</summary>
public sealed record FieldEdgesData(IReadOnlyList<Ledge> Ledges, IReadOnlyList<Slope> Slopes, IReadOnlyList<WaterArea> Water);

/// <summary>Finds a field's ledges, stairs, ramps and water from its walk graph and triangle mesh.</summary>
public static class FieldEdges
{
    /// <summary>The <c>.NAV</c> area id the stairs carry: a flag the navmesh builder sets over the material, read as stairs
    /// by its steepness (the finding's table; docs/findings/field-area-ids-footstep-materials-static.md).</summary>
    public const byte StairsArea = 62;

    /// <summary>The <c>.NAV</c> area id of water, <c>colmat_watersurface</c>, by the material lists' order
    /// (docs/findings/field-area-ids-footstep-materials-static.md).</summary>
    public const byte WaterAreaId = 12;

    /// <summary>The fewest cell sides a ledge spans, and the fewest cells in a slope or a water area: smaller runs are
    /// noise in the cells (ours).</summary>
    public const int MinCells = 3;

    /// <summary>How far apart a ledge's points are at least (ours: five cells of 20).</summary>
    public const float PointSpacing = 100;

    /// <summary>The least rise stairs have (ours: a few steps).</summary>
    public const float MinRise = 30;

    /// <summary>The least rise and cell count a ramp has (ours: smaller ones are bumps in open ground).</summary>
    public const float MinRampRise = 50;

    /// <summary>The fewest cells a ramp has.</summary>
    public const int MinRampCells = 10;

    /// <summary>The grade (rise over run, across four cells) from which a cell is a ramp's (ours: about 14°).</summary>
    public const float RampGrade = 0.25f;

    private static readonly int[] OffsetX = [-1, 0, 1, 0];
    private static readonly int[] OffsetZ = [0, 1, 0, -1];

    /// <summary>The field's edges: <paramref name="areaOf"/> gives a cell's world-model area (negative for none).</summary>
    public static FieldEdgesData Find(WalkGraph graph, NavSourceMesh source, Func<NavCell, int> areaOf)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(areaOf);
        var cells = Walkable(graph).ToList();
        return new(Ledges(graph, source, cells, areaOf), Slopes(graph, cells, areaOf), Water(graph, cells, areaOf));
    }

    /// <summary>What lies past cell side (<paramref name="centre"/>, out along <paramref name="way"/>): null when it
    /// isn't a drop (a wall, a floor near the cell's height or a step up), else the band and the drop to the highest
    /// floor below (null when there is none). The probes are the agent's radius plus a cell past the centre, past the
    /// cells' erosion, then twice that; a wall is a steep triangle across the line at half the agent's height. With no
    /// walkable floor below either probe, the highest surface of any slope under the first (a bank) is the floor.</summary>
    public static (DropBand Band, float? Drop)? Beyond(NavSourceMesh source, NavMeshFile file, Vector3 centre, Vector2 way)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(file);
        var reach = file.WalkableRadius + file.CellSize;
        var lift = new Vector3(0, file.WalkableHeight / 2, 0);
        var near = Probe(centre, way, reach);
        for (var step = 1; step <= 2; step++)
        {
            var probe = Probe(centre, way, reach * step);
            if (source.WallCrosses(centre + lift, probe + lift))
            {
                return null;
            }
            float? below = null;
            foreach (var floor in source.WalkableHeights(probe.X, probe.Z))
            {
                if (floor >= centre.Y - file.WalkableClimb)
                {
                    // A floor level with the cell, or above it within an agent's height: no drop here.
                    if (floor <= centre.Y + file.WalkableHeight)
                    {
                        return null;
                    }
                    continue;
                }
                below = below is { } b ? MathF.Max(b, floor) : floor;
            }
            if (below is { } highest)
            {
                return Band(centre.Y - highest);
            }
        }
        var bank = source.SurfaceHeights(near.X, near.Z).Where(h => h < centre.Y - file.WalkableClimb)
            .Select(h => (float?)h).Max();
        return bank is { } top ? Band(centre.Y - top) : (DropBand.Open, null);
    }

    private static (DropBand, float?) Band(float drop) =>
        (drop <= 100 ? DropBand.Step : drop <= 300 ? DropBand.Fall : DropBand.High, drop);

    private static Vector3 Probe(Vector3 centre, Vector2 way, float distance) =>
        new(centre.X + (way.X * distance), centre.Y, centre.Z + (way.Y * distance));

    private static IEnumerable<NavCell> Walkable(WalkGraph graph)
    {
        for (var t = 0; t < graph.File.Tiles.Count; t++)
        {
            var tile = graph.File.Tiles[t];
            for (var y = 0; y < tile.Height; y++)
            {
                for (var x = 0; x < tile.Width; x++)
                {
                    var cell = new NavCell(t, x, y);
                    if (graph.IsWalkable(cell))
                    {
                        yield return cell;
                    }
                }
            }
        }
    }

    private static List<Ledge> Ledges(WalkGraph graph, NavSourceMesh source, List<NavCell> cells, Func<NavCell, int> areaOf)
    {
        var sides = new Dictionary<(NavCell Cell, int Way), (DropBand Band, float? Drop)>();
        foreach (var cell in cells)
        {
            for (var way = 0; way < 4; way++)
            {
                if (graph.Neighbour(cell, way) is null &&
                    Beyond(source, graph.File, graph.Centre(cell), new(OffsetX[way], OffsetZ[way])) is { } drop)
                {
                    sides[(cell, way)] = drop;
                }
            }
        }
        // A run: sides facing the same way in a line of linked cells, or turning a corner of one cell, whatever their
        // drop (a run split by band would drop its pieces under MinCells); its band is its deepest side's.
        var runs = new DisjointSets<(NavCell, int)>(sides.Keys);
        foreach (var (cell, way) in sides.Keys)
        {
            foreach (var turn in (int[])[1, 3])
            {
                var along = (way + turn) % 4;
                if (graph.Neighbour(cell, along) is { } next && sides.ContainsKey((next, way)))
                {
                    runs.Join((cell, way), (next, way));
                }
                if (sides.ContainsKey((cell, along)))
                {
                    runs.Join((cell, way), (cell, along));
                }
            }
        }
        var ledges = new List<Ledge>();
        foreach (var run in runs.Groups().Where(g => g.Count >= MinCells))
        {
            var points = run.Select(s => Edge(graph, s.Item1, s.Item2)).ToList();
            var (from, to) = Ends(points);
            var drops = run.Select(s => sides[s].Drop).OfType<float>().ToList();
            var out_ = run.Aggregate(Vector2.Zero, (sum, s) => sum + new Vector2(OffsetX[s.Item2], OffsetZ[s.Item2]));
            ledges.Add(new(Mode(run.Select(s => areaOf(s.Item1))), from, to, run.Count,
                drops.Count > 0 ? Band(drops.Max()).Item1 : DropBand.Open,
                drops.Count > 0 ? drops.Min() : null, drops.Count > 0 ? drops.Max() : null, Unit(out_),
                Thin([from, to, .. points])));
        }
        return [.. ledges.OrderBy(l => l.Area).ThenBy(l => l.From.X).ThenBy(l => l.From.Z).ThenBy(l => l.From.Y)];
    }

    private static List<Slope> Slopes(WalkGraph graph, List<NavCell> cells, Func<NavCell, int> areaOf)
    {
        var stairs = cells.Where(c => Area(graph, c) == StairsArea).ToHashSet();
        var ramps = cells.Where(c => !stairs.Contains(c) && Area(graph, c) != WaterAreaId &&
            Grade(graph, c) >= RampGrade).ToHashSet();
        return [.. Runs(graph, stairs).Select(r => Slope("stairs", r))
            .Concat(Runs(graph, ramps).Select(r => Slope("ramp", r)))
            .OfType<Slope>()
            .OrderBy(s => s.Kind, StringComparer.Ordinal).ThenBy(s => s.Area).ThenBy(s => s.Bottom.X).ThenBy(s => s.Bottom.Z)];

        Slope? Slope(string kind, List<NavCell> run)
        {
            var ramp = kind == "ramp";
            if (run.Count < (ramp ? MinRampCells : MinCells))
            {
                return null;
            }
            var at = run.Select(graph.Centre).ToList();
            var (low, high) = (at.Min(p => p.Y), at.Max(p => p.Y));
            if (high - low < (ramp ? MinRampRise : MinRise))
            {
                return null;
            }
            // The ends: the middle of the cells within a tenth of the rise of the lowest and of the highest.
            var band = (high - low) / 10;
            var bottom = Mean(at.Where(p => p.Y <= low + band));
            var top = Mean(at.Where(p => p.Y >= high - band));
            return new(kind, Mode(run.Select(areaOf)), bottom, top, run.Count, high - low,
                Unit(new(top.X - bottom.X, top.Z - bottom.Z)));
        }
    }

    private static List<WaterArea> Water(WalkGraph graph, List<NavCell> cells, Func<NavCell, int> areaOf) =>
        [.. Runs(graph, cells.Where(c => Area(graph, c) == WaterAreaId).ToHashSet())
            .Where(r => r.Count >= MinCells)
            .Select(r =>
            {
                var at = r.Select(graph.Centre).ToList();
                return new WaterArea(Mode(r.Select(areaOf)), at.Aggregate(Vector3.Min), at.Aggregate(Vector3.Max), r.Count);
            })
            .OrderBy(w => w.Min.X).ThenBy(w => w.Min.Z)];

    // The steepest grade at the cell: the height difference across two linked cells each way, over that run.
    private static float Grade(WalkGraph graph, NavCell cell)
    {
        var steepest = 0f;
        for (var way = 0; way < 2; way++)
        {
            if (Walk(graph, cell, way, 2) is { } a && Walk(graph, cell, way + 2, 2) is { } b)
            {
                steepest = MathF.Max(steepest, MathF.Abs(graph.Centre(a).Y - graph.Centre(b).Y) / (4 * graph.File.CellSize));
            }
        }
        return steepest;
    }

    private static NavCell? Walk(WalkGraph graph, NavCell cell, int way, int steps)
    {
        NavCell? at = cell;
        for (var i = 0; i < steps && at is { } here; i++)
        {
            at = graph.Neighbour(here, way);
        }
        return at;
    }

    // The linked runs within the set, each in a stable order.
    private static IEnumerable<List<NavCell>> Runs(WalkGraph graph, HashSet<NavCell> set)
    {
        var sets = new DisjointSets<NavCell>(set);
        foreach (var cell in set)
        {
            foreach (var (_, next) in graph.Neighbours(cell))
            {
                if (set.Contains(next))
                {
                    sets.Join(cell, next);
                }
            }
        }
        return sets.Groups();
    }

    private static byte Area(WalkGraph graph, NavCell cell) => graph.File.Tiles[cell.Tile].Area(cell.X, cell.Y);

    // The middle of the cell's side that faces the way.
    private static Vector3 Edge(WalkGraph graph, NavCell cell, int way)
    {
        var centre = graph.Centre(cell);
        var half = graph.File.CellSize / 2;
        return new(centre.X + (OffsetX[way] * half), centre.Y, centre.Z + (OffsetZ[way] * half));
    }

    // Two points far apart: the farthest from the first, then the farthest from that.
    private static (Vector3, Vector3) Ends(List<Vector3> points)
    {
        var a = points.MaxBy(p => Vector3.DistanceSquared(p, points[0]));
        var b = points.MaxBy(p => Vector3.DistanceSquared(p, a));
        return Order(a, b);
    }

    // The ends in a fixed order (by x, then z), so the files don't change with the walk order.
    private static (Vector3, Vector3) Order(Vector3 a, Vector3 b) =>
        a.X < b.X || (a.X == b.X && (a.Z < b.Z || (a.Z == b.Z && a.Y <= b.Y))) ? (a, b) : (b, a);

    // The points in order, leaving out each within PointSpacing of one already kept.
    private static List<Vector3> Thin(IEnumerable<Vector3> points)
    {
        var kept = new List<Vector3>();
        foreach (var p in points)
        {
            if (kept.TrueForAll(k => Vector3.DistanceSquared(k, p) >= PointSpacing * PointSpacing))
            {
                kept.Add(p);
            }
        }
        return kept;
    }

    private static Vector3 Mean(IEnumerable<Vector3> points)
    {
        var (sum, count) = points.Aggregate((Vector3.Zero, 0), (s, p) => (s.Item1 + p, s.Item2 + 1));
        return sum / count;
    }

    private static Vector2 Unit(Vector2 v) => v.LengthSquared() > 1e-6f ? Vector2.Normalize(v) : Vector2.Zero;

    // The most common value; the least on a tie.
    private static int Mode(IEnumerable<int> values) =>
        values.GroupBy(v => v).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).First().Key;

    // Union-find over a fixed set of items; groups come out in the order of their first item.
    private sealed class DisjointSets<T>
        where T : notnull
    {
        private readonly Dictionary<T, T> parent = [];
        private readonly List<T> order;

        public DisjointSets(IEnumerable<T> items)
        {
            order = [.. items];
            foreach (var item in order)
            {
                parent[item] = item;
            }
        }

        public void Join(T a, T b)
        {
            var (ra, rb) = (Root(a), Root(b));
            if (!EqualityComparer<T>.Default.Equals(ra, rb))
            {
                parent[rb] = ra;
            }
        }

        public IEnumerable<List<T>> Groups()
        {
            var groups = new Dictionary<T, List<T>>();
            var roots = new List<T>();
            foreach (var item in order)
            {
                var root = Root(item);
                if (!groups.TryGetValue(root, out var list))
                {
                    groups[root] = list = [];
                    roots.Add(root);
                }
                list.Add(item);
            }
            return roots.Select(r => groups[r]);
        }

        private T Root(T item)
        {
            while (!EqualityComparer<T>.Default.Equals(parent[item], item))
            {
                parent[item] = parent[parent[item]];
                item = parent[item];
            }
            return item;
        }
    }
}
