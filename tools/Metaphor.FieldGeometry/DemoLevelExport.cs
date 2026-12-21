using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using Metaphor.Core.Navigation;
using Metaphor.Features.Field;
using static Metaphor.FieldGeometry.GeometryJson;

namespace Metaphor.FieldGeometry;

/// <summary>Something a demo level guides to: its id for the page, its kind, a plain name, and where it stands on the
/// real map.</summary>
public sealed record DemoLevelTarget(string Id, FieldKind Kind, string Name, Vector3 At);

/// <summary>How to trace one demo level from a real map (#2408).</summary>
/// <param name="File">The level's file name, under the demo's <c>levels/</c> folder.</param>
/// <param name="About">A plain description of the level; no game text.</param>
/// <param name="Map">The map id.</param>
/// <param name="Field">The map's field, <c>f_NNNN_NNN</c>.</param>
/// <param name="CellSize">The level's cell width, in game units: the real map's cells are coarsened to it.</param>
/// <param name="Coverage">The share of a coarse cell the real walkable cells must cover for it to be walkable: lower
/// keeps narrow walkways, higher drops clutter.</param>
/// <param name="Floors">The world model's areas kept, grouped by the demo floor each becomes; areas in one group join
/// where their cells touch.</param>
/// <param name="Start">Where the visitor starts on the real map.</param>
/// <param name="Heading">The way they face, in radians.</param>
/// <param name="Targets">What the level guides to.</param>
public sealed record DemoLevelSpec(
    string File, string About, int Map, string Field, float CellSize, float Coverage, IReadOnlyList<IReadOnlyList<int>> Floors,
    Vector3 Start, double Heading, IReadOnlyList<DemoLevelTarget> Targets);

/// <summary>Traces a demo level (the <c>tools/Metaphor.GuidanceDemo</c> level format) from a real map's walk graph and
/// its world model entry (#2408): the kept areas' cells coarsened to <see cref="DemoLevelSpec.CellSize"/> (a coarse cell
/// is walkable when at least <see cref="DemoLevelSpec.Coverage"/> of it is), the crossable gaps between areas of one
/// floor drawn in as walkable, each floor kept to its largest connected piece and flattened to its cells' median height,
/// and the agent climb raised past the rise between nearby floors; the ladders and jumps between kept areas, and the jump-off spots on them,
/// moved onto those floors; flags dropped, so everything is open. Positions only: no names or text from the game.</summary>
public static class DemoLevelExport
{
    /// <summary>How far, in coarse cells, a point is looked for on a floor it isn't on.</summary>
    private const int NearCells = 3;

    /// <summary>The level's JSON for <paramref name="spec"/>, from the map's walk graph, its cells' world-model areas
    /// (<paramref name="areaOf"/>, negative for none) and its world model entry (<paramref name="field"/>, an element of
    /// a <c>data/fields/maps/</c> file's <c>fields</c>). Throws <see cref="InvalidOperationException"/> when the level
    /// would be over the format's 255 cells, or a target or the start lands on no floor.</summary>
    public static string Build(DemoLevelSpec spec, WalkGraph graph, Func<NavCell, int> areaOf, JsonElement field)
    {
        ArgumentNullException.ThrowIfNull(spec);
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(areaOf);
        var floorOfArea = new Dictionary<int, int>();
        for (var i = 0; i < spec.Floors.Count; i++)
        {
            foreach (var area in spec.Floors[i])
            {
                floorOfArea[area] = i;
            }
        }
        var points = spec.Floors.Select(_ => new List<Vector3>()).ToList();
        foreach (var cell in Cells(graph))
        {
            if (floorOfArea.TryGetValue(areaOf(cell), out var floor))
            {
                points[floor].Add(graph.Centre(cell));
            }
        }
        if (points.Any(p => p.Count == 0))
        {
            throw new InvalidOperationException($"{spec.File}: a floor's areas have no cells");
        }
        var size = spec.CellSize;
        var all = points.SelectMany(p => p).ToList();
        var origin = new Vector2(
            (MathF.Floor(all.Min(p => p.X) / size) - 1) * size, (MathF.Floor(all.Min(p => p.Z) / size) - 1) * size);
        var width = (int)MathF.Floor((all.Max(p => p.X) - origin.X) / size) + 2;
        var depth = (int)MathF.Floor((all.Max(p => p.Z) - origin.Y) / size) + 2;
        if (width > 255 || depth > 255)
        {
            throw new InvalidOperationException($"{spec.File}: {width} by {depth} cells, over 255; use larger cells");
        }
        var fine = graph.File.CellSize * graph.File.CellSize;
        var gaps = Each(field, "gaps").Where(g => g.TryGetProperty("crossable", out var c) && c.ValueKind == JsonValueKind.True &&
                Area(g, "from") is { } from && Area(g, "to") is { } to && floorOfArea.TryGetValue(from, out var a) &&
                floorOfArea.TryGetValue(to, out var b) && a == b)
            .Select(g => (Floor: floorOfArea[Area(g, "from")!.Value], Start: Point(g, "start"), End: Point(g, "end")))
            .Where(g => g.Start is not null && g.End is not null)
            .Select(g => (g.Floor, Start: g.Start!.Value, End: g.End!.Value)).ToList();
        var grid = new Grid(origin, size, width, depth);
        var floors = points.Select((p, i) => Floor(p, grid, fine * (1 / spec.Coverage),
            gaps.Where(g => g.Floor == i).Select(g => (g.Start, g.End)))).ToList();
        var level = new Level(floors, origin, size, graph, areaOf, floorOfArea, Climb(floors, size));
        return Write(spec, level, field);
    }

    /// <summary>Every walkable cell of <paramref name="graph"/>.</summary>
    public static IEnumerable<NavCell> Cells(WalkGraph graph)
    {
        ArgumentNullException.ThrowIfNull(graph);
        for (var tile = 0; tile < graph.File.Tiles.Count; tile++)
        {
            var t = graph.File.Tiles[tile];
            for (var y = 0; y < t.Height; y++)
            {
                for (var x = 0; x < t.Width; x++)
                {
                    var cell = new NavCell(tile, x, y);
                    if (graph.IsWalkable(cell))
                    {
                        yield return cell;
                    }
                }
            }
        }
    }

    // A floor's walkable cells: those its real cells cover enough of (each real cell counts its area over the coverage
    // asked for, so a full share is the coarse cell's area), and the cells along each crossable gap between its areas.
    private static DemoFloor Floor(List<Vector3> points, Grid grid, float weight, IEnumerable<(Vector3 Start, Vector3 End)> gaps)
    {
        var (width, depth) = (grid.Width, grid.Depth);
        var covered = new float[width, depth];
        foreach (var p in points)
        {
            var (x, z) = grid.Cell(p);
            covered[x, z] += weight;
        }
        var cells = new bool[width, depth];
        for (var x = 0; x < width; x++)
        {
            for (var z = 0; z < depth; z++)
            {
                cells[x, z] = covered[x, z] >= grid.Size * grid.Size;
            }
        }
        foreach (var (start, end) in gaps)
        {
            // Sampled a quarter cell apart; where a step moves both ways (a diagonal past a cell's corner), the cell
            // beside it is drawn too, so the gap stays 4-connected.
            var steps = (int)MathF.Ceiling(Vector3.Distance(start, end) / (grid.Size / 4)) + 1;
            var last = grid.Cell(start);
            for (var i = 0; i <= steps; i++)
            {
                var (x, z) = grid.Cell(Vector3.Lerp(start, end, (float)i / steps));
                cells[x, z] = true;
                cells[x, last.Z] = true;
                last = (x, z);
            }
        }
        var heights = points.Select(p => p.Y).Order().ToList();
        return new(MathF.Round(heights[heights.Count / 2]), Largest(cells));
    }

    /// <summary>How many coarse cells across the mod's planner looks for missing stairs, plus one: 15
    /// (<c>NavGaps.BridgeCells</c>, internal to Metaphor.Core).</summary>
    private const int BridgeCells = 16;

    /// <summary>The level's agent climb when no two floors need more: the demo reader's own default.</summary>
    public const float DefaultClimb = 40;

    // The level's agent climb: at least the rise between any two floors within BridgeCells of each other across the
    // ground (a rise over BridgeCells cells is past where the planner looks). The mod's planner crosses a rise of more
    // than the climb and no steeper than 45° within 15 cells as missing stairs (#1580): on the real 20-unit cells that is
    // a step, but on coarse cells it would join a walkway to the channel below it, which the real map joins only by a
    // ladder. Floors join only by their crossings either way, and keep their real heights, so the beep's height is the
    // map's. The climb gates nothing else on a level of flat floors.
    private static float Climb(List<DemoFloor> floors, float size)
    {
        var climb = DefaultClimb;
        for (var i = 0; i < floors.Count; i++)
        {
            for (var j = i + 1; j < floors.Count; j++)
            {
                if (Near(floors[i].Cells, floors[j].Cells, BridgeCells))
                {
                    climb = MathF.Max(climb, MathF.Min(MathF.Abs(floors[i].Height - floors[j].Height), BridgeCells * size) + 1);
                }
            }
        }
        return climb;
    }

    // Whether a walkable cell of one is within the given cells (each way) of one of the other.
    private static bool Near(bool[,] one, bool[,] other, int cells)
    {
        var (width, depth) = (one.GetLength(0), one.GetLength(1));
        var near = new bool[width, depth];
        for (var x = 0; x < width; x++)
        {
            for (var z = 0; z < depth; z++)
            {
                if (other[x, z])
                {
                    for (var dx = Math.Max(0, x - cells); dx <= Math.Min(width - 1, x + cells); dx++)
                    {
                        for (var dz = Math.Max(0, z - cells); dz <= Math.Min(depth - 1, z + cells); dz++)
                        {
                            near[dx, dz] = true;
                        }
                    }
                }
            }
        }
        for (var x = 0; x < width; x++)
        {
            for (var z = 0; z < depth; z++)
            {
                if (one[x, z] && near[x, z])
                {
                    return true;
                }
            }
        }
        return false;
    }

    // The largest 4-connected piece of the walkable cells; the rest is dropped as clutter.
    private static bool[,] Largest(bool[,] cells)
    {
        var (width, depth) = (cells.GetLength(0), cells.GetLength(1));
        var piece = new int[width, depth];
        var sizes = new List<int> { 0 };
        for (var x = 0; x < width; x++)
        {
            for (var z = 0; z < depth; z++)
            {
                if (cells[x, z] && piece[x, z] == 0)
                {
                    sizes.Add(Fill(cells, piece, x, z, sizes.Count));
                }
            }
        }
        var largest = sizes.IndexOf(sizes.Max());
        var kept = new bool[width, depth];
        for (var x = 0; x < width; x++)
        {
            for (var z = 0; z < depth; z++)
            {
                kept[x, z] = largest > 0 && piece[x, z] == largest;
            }
        }
        return kept;
    }

    private static int Fill(bool[,] cells, int[,] piece, int x, int z, int id)
    {
        var count = 0;
        var queue = new Queue<(int X, int Z)>([(x, z)]);
        piece[x, z] = id;
        while (queue.TryDequeue(out var at))
        {
            count++;
            foreach (var (dx, dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                var (nx, nz) = (at.X + dx, at.Z + dz);
                if (nx >= 0 && nz >= 0 && nx < cells.GetLength(0) && nz < cells.GetLength(1) && cells[nx, nz] &&
                    piece[nx, nz] == 0)
                {
                    piece[nx, nz] = id;
                    queue.Enqueue((nx, nz));
                }
            }
        }
        return count;
    }

    private static string Write(DemoLevelSpec spec, Level level, JsonElement field)
    {
        var start = level.Place(spec.Start, null) ??
            throw new InvalidOperationException($"{spec.File}: the start is on no floor");
        var things = spec.Targets.Select(t => (t, At: level.Place(t.At, null) ??
            throw new InvalidOperationException($"{spec.File}: {t.Id} is on no floor"))).ToList();
        var text = new StringBuilder();
        text.Append("{\n  \"about\": ").Append(Str(spec.About))
            .Append(",\n  \"source\": ").Append(Str(DemoLevelsRun.Source))
            .Append(",\n  \"build\": ").Append(Str(GeometryJson.Build))
            .Append(",\n  \"map\": ").Append(Int(spec.Map))
            .Append(",\n  \"origin\": ").Append(Vec(new(level.Origin.X, 0, level.Origin.Y)))
            .Append(",\n  \"cellSize\": ").Append(Num(spec.CellSize))
            .Append(",\n  \"climb\": ").Append(Num(level.Climb))
            .Append(",\n  \"floors\": [");
        for (var i = 0; i < level.Floors.Count; i++)
        {
            text.Append(i == 0 ? "\n" : ",\n").Append("    {\n      \"height\": ").Append(Num(level.Floors[i].Height))
                .Append(",\n      \"rows\": [\n");
            text.Append(string.Join(",\n", Rows(level.Floors[i].Cells).Select(r => "        " + Str(r))));
            text.Append("\n      ]\n    }");
        }
        text.Append("\n  ],\n  \"world\": {\n    \"fields\": [\n      {\n        \"field\": ").Append(Str(spec.Field))
            .Append(",\n        \"maps\": [").Append(Int(spec.Map)).Append(']');
        Items(text, "doors", Doors(level, field));
        Items(text, "ladders", Ladders(level, field));
        Items(text, "crossings", Crossings(level, field).Concat(JumpOffs(level, field)).ToList());
        text.Append("\n      }\n    ]\n  },\n  \"things\": [");
        text.Append(string.Join(",", things.Select(t =>
            $"\n    {{\"id\": {Str(t.t.Id)}, \"kind\": {Str(t.t.Kind.ToString())}, \"name\": {Str(t.t.Name)}, " +
            $"\"at\": {Vec(t.At)}}}")));
        text.Append("\n  ],\n  \"start\": {\"at\": ").Append(Vec(start)).Append(", \"heading\": ")
            .Append(spec.Heading.ToString("0.####", CultureInfo.InvariantCulture)).Append("}\n}\n");
        return text.ToString();
    }

    private static void Items(StringBuilder text, string name, List<string> items) =>
        text.Append(",\n        ").Append(Str(name)).Append(": [")
            .Append(string.Join(",", items.Select(i => "\n          " + i)))
            .Append(items.Count == 0 ? "]" : "\n        ]");

    // Each row along +Z as a string, a character per cell along +X, with the walls after its last walkable cell left
    // off (the reader takes a short row as wall to the end) to keep the file small.
    private static IEnumerable<string> Rows(bool[,] cells)
    {
        for (var z = 0; z < cells.GetLength(1); z++)
        {
            var row = new StringBuilder();
            for (var x = 0; x < cells.GetLength(0); x++)
            {
                row.Append(cells[x, z] ? '.' : '#');
            }
            yield return row.ToString().TrimEnd('#');
        }
    }

    // The doors standing by a kept floor, unnamed beyond "Door".
    private static List<string> Doors(Level level, JsonElement field) =>
        [.. Each(field, "doors").Select(d => Point(d, "at") is { } at && level.Place(at, null) is { } on
            ? $"{{\"at\": {Vec(on)}, \"name\": \"Door\"}}" : null).OfType<string>()];

    // The ladders whose both ends are on kept floors, always open.
    private static List<string> Ladders(Level level, JsonElement field) =>
        [.. Each(field, "ladders").Select(l =>
            l.TryGetProperty("on", out var on) && on.ValueKind == JsonValueKind.True &&
            Point(l, "bottom") is { } bottom && Point(l, "top") is { } top &&
            level.Place(bottom, Area(l, "area")) is { } b && level.Place(top, Area(l, "topArea")) is { } t
                ? $"{{\"on\": true, \"flag\": null, \"until\": null, \"bottom\": {Vec(b)}, \"top\": {Vec(t)}}}"
                : null).OfType<string>()];

    // The jumps (kinds 1 to 3, and 6 with a landing area) from one kept floor to another, always open.
    private static List<string> Crossings(Level level, JsonElement field) =>
        [.. Each(field, "crossings").Select(c =>
            Number(c, "kind") is { } kind && (kind is >= 1 and <= 3 || (kind == 6 && Area(c, "landArea") is not null)) &&
            Area(c, "area") is { } area && Area(c, "landArea") is { } landArea &&
            Point(c, "at") is { } at && Point(c, "land") is { } land && Point(c, "size") is { } size &&
            level.Place(at, area) is { } from && level.Place(land, landArea) is { } to
                ? $"{{\"kind\": {Int(kind)}, \"flag\": null, \"at\": {Vec(from)}, \"land\": {Vec(to)}, " +
                  $"\"size\": {Vec(size)}, \"area\": {Int(area)}, \"landArea\": {Int(landArea)}}}"
                : null).OfType<string>()];

    // The kind 6 spots with no landing (jump-offs) by a kept floor, at its height. Each side is widened by WidenCells of a
    // cell (past half a cell's diagonal), so that it covers the centre of every coarse cell its real box touches, turned
    // or not: routes keep out of those cells.
    private static List<string> JumpOffs(Level level, JsonElement field) =>
        [.. Each(field, "crossings").Select(c =>
            Number(c, "kind") == 6 && Area(c, "landArea") is null && Point(c, "at") is { } at &&
            Point(c, "size") is { } size && level.FloorNear(at, Area(c, "area")) is { } floor
                ? $"{{\"kind\": 6, \"flag\": null, \"at\": {Vec(at with { Y = level.Floors[floor].Height })}, " +
                  $"\"size\": {Vec(size + new Vector3(2 * WidenCells * level.Size, 2 * WidenCells * level.Size, 0))}, " +
                  $"\"turn\": {Num(c.TryGetProperty("turn", out var turn) && turn.ValueKind == JsonValueKind.Number ? turn.GetSingle() : 0)}}}"
                : null).OfType<string>()];

    /// <summary>How far each side of a jump-off's box is widened, in cells: over half a cell's diagonal (0.71).</summary>
    public const float WidenCells = 0.75f;

    private static List<JsonElement> Each(JsonElement row, string name) =>
        row.TryGetProperty(name, out var list) && list.ValueKind == JsonValueKind.Array ? [.. list.EnumerateArray()] : [];

    private static int? Area(JsonElement row, string name) =>
        row.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetInt32() : null;

    private static int? Number(JsonElement row, string name) => Area(row, name);

    private static Vector3? Point(JsonElement row, string name) =>
        row.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Array && value.GetArrayLength() == 3
            ? new(value[0].GetSingle(), value[1].GetSingle(), value[2].GetSingle())
            : null;

    private sealed record DemoFloor(float Height, bool[,] Cells);

    // The coarse grid: its origin, cell size and cells each way.
    private sealed record Grid(Vector2 Origin, float Size, int Width, int Depth)
    {
        public (int X, int Z) Cell(Vector3 at) => (
            Math.Clamp((int)MathF.Floor((at.X - Origin.X) / Size), 0, Width - 1),
            Math.Clamp((int)MathF.Floor((at.Z - Origin.Y) / Size), 0, Depth - 1));
    }

    // The coarsened level, and where a real point goes on it.
    private sealed record Level(
        IReadOnlyList<DemoFloor> Floors, Vector2 Origin, float Size, WalkGraph Graph, Func<NavCell, int> AreaOf,
        IReadOnlyDictionary<int, int> FloorOfArea, float Climb)
    {
        // The floor a real point is on: its world-model area's, given or found from the nearest real cell; else, for a
        // point over no cell, the kept floor nearest its height with a walkable cell close across the ground.
        public int? FloorNear(Vector3 at, int? area)
        {
            area ??= Graph.NearestCell(at, 400, 25) is { } cell ? AreaOf(cell) : null;
            if (area is { } a)
            {
                return FloorOfArea.TryGetValue(a, out var floor) ? floor : null;
            }
            return Enumerable.Range(0, Floors.Count).Where(f => Nearest(f, at, NearCells) is not null)
                .OrderBy(f => MathF.Abs(Floors[f].Height - at.Y)).Cast<int?>().FirstOrDefault();
        }

        // The point on its floor: where it stands when that cell is walkable, else the nearest walkable cell's centre.
        public Vector3? Place(Vector3 at, int? area)
        {
            if (FloorNear(at, area) is not { } floor || Nearest(floor, at, int.MaxValue) is not { } cell)
            {
                return null;
            }
            var height = Floors[floor].Height;
            var (x, z) = CellOf(at);
            return cell == (x, z)
                ? new(MathF.Round(at.X), height, MathF.Round(at.Z))
                : new(Origin.X + ((cell.X + 0.5f) * Size), height, Origin.Y + ((cell.Z + 0.5f) * Size));
        }

        private (int X, int Z) CellOf(Vector3 at) =>
            ((int)MathF.Floor((at.X - Origin.X) / Size), (int)MathF.Floor((at.Z - Origin.Y) / Size));

        private (int X, int Z)? Nearest(int floor, Vector3 at, int within)
        {
            var cells = Floors[floor].Cells;
            var (gx, gz) = CellOf(at);
            (int X, int Z)? best = null;
            var bestDistance = long.MaxValue;
            for (var x = 0; x < cells.GetLength(0); x++)
            {
                for (var z = 0; z < cells.GetLength(1); z++)
                {
                    var distance = ((long)(x - gx) * (x - gx)) + ((long)(z - gz) * (z - gz));
                    if (cells[x, z] && distance < bestDistance && Math.Max(Math.Abs(x - gx), Math.Abs(z - gz)) <= within)
                    {
                        (best, bestDistance) = ((x, z), distance);
                    }
                }
            }
            return best;
        }
    }
}
