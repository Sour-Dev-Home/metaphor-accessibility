using System.Globalization;
using System.Numerics;
using System.Text.Json;

namespace Metaphor.Core.Navigation;

/// <summary>A placed prop's footprint on the ground (#2189): a rectangle across x and z, centred on
/// <paramref name="Centre"/> (x, z), <paramref name="Half"/> its half sizes along its own axes, turned
/// <paramref name="Yaw"/> degrees about +y, standing on a floor at height <paramref name="Base"/>. A turn takes a local
/// (x, z) to (x cos + z sin, −x sin + z cos), as <see cref="Matrix4x4.CreateRotationY(float)"/> does; that the game turns
/// its layouts the same way is [NEEDS VERIFICATION] (docs/findings/prop-footprints-from-dcl-boxes-static.md).
/// <paramref name="Vertical"/> is how far above or below <paramref name="Base"/> a cell's floor may be and still be
/// covered: <see cref="PropFootprints.FloorReach"/> for a prop, a volume's own half height for a jump spot (#2394).</summary>
public readonly record struct GroundBox(
    Vector2 Centre, Vector2 Half, float Yaw, float Base, float Vertical = PropFootprints.FloorReach)
{
    /// <summary>True when the ground point (<paramref name="x"/>, <paramref name="z"/>) is inside the box grown by
    /// <paramref name="margin"/> on every side, its corners rounded, as an agent of that radius touching it would be.
    /// </summary>
    public bool Covers(float x, float z, float margin)
    {
        var (sin, cos) = MathF.SinCos(Yaw * (MathF.PI / 180));
        var dx = x - Centre.X;
        var dz = z - Centre.Y;
        var outX = MathF.Max(MathF.Abs((dx * cos) - (dz * sin)) - Half.X, 0);
        var outZ = MathF.Max(MathF.Abs((dx * sin) + (dz * cos)) - Half.Y, 0);
        return (outX * outX) + (outZ * outZ) <= margin * margin;
    }

    /// <summary>The farthest the grown box reaches from its centre across the ground.</summary>
    public float Reach(float margin) => Half.Length() + margin;
}

/// <summary>The solid props of the released fields the <c>.NAV</c> cells don't leave out (#2189), from
/// <c>data/fields/footprints/</c> (<c>tools/Metaphor.FieldGeometry --footprints</c>), and the walk graph with them
/// blocked. Generated data of ids, sizes and positions only. On game build 548ddc95… (Steam build 18330018).</summary>
public static class PropFootprints
{
    /// <summary>What the embedded files' names start with: one per released field that has any props.</summary>
    public const string ResourcePrefix = "Metaphor.Core.footprints.";

    /// <summary>How far above or below a prop's base a cell's floor may be and still be blocked by it: the files'
    /// walkable height (150), our choice, so a prop on one floor leaves the floor under or over it open.</summary>
    public const float FloorReach = 150;

    private static readonly Lazy<IReadOnlyDictionary<string, IReadOnlyList<GroundBox>>> Shipped = new(Embedded);

    /// <summary>The solid props' boxes of file <c>f_AAAA_BBB</c>, or none for a field the data doesn't cover. Read on
    /// the first call.</summary>
    public static IReadOnlyList<GroundBox> For(int a, int b) =>
        Shipped.Value.TryGetValue(string.Create(CultureInfo.InvariantCulture, $"f_{a:D4}_{b:D3}"), out var boxes)
            ? boxes
            : [];

    /// <summary>The field named in <paramref name="json"/> (one <c>data/fields/footprints/</c> file) and the boxes of
    /// its props marked solid; a prop not solid, or a box missing a number, is left out.</summary>
    public static (string? Field, IReadOnlyList<GroundBox> Boxes) Parse(Stream json)
    {
        ArgumentNullException.ThrowIfNull(json);
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var field = root.TryGetProperty("field", out var name) && name.ValueKind == JsonValueKind.String
            ? name.GetString()
            : null;
        var boxes = new List<GroundBox>();
        if (!root.TryGetProperty("props", out var props) || props.ValueKind != JsonValueKind.Array)
        {
            return (field, boxes);
        }
        foreach (var prop in props.EnumerateArray())
        {
            if (prop.ValueKind != JsonValueKind.Object ||
                !prop.TryGetProperty("solid", out var solid) || solid.ValueKind != JsonValueKind.True ||
                Number(prop, "y") is not { } floor ||
                !prop.TryGetProperty("boxes", out var list) || list.ValueKind != JsonValueKind.Array)
            {
                continue;
            }
            foreach (var box in list.EnumerateArray())
            {
                if (Pair(box, "at") is { } at && Pair(box, "half") is { } half && Number(box, "yaw") is { } yaw)
                {
                    boxes.Add(new(at, half, yaw, floor));
                }
            }
        }
        return (field, boxes);
    }

    /// <summary><paramref name="graph"/> with every cell whose centre <paramref name="boxes"/> cover, grown by
    /// <paramref name="margin"/> (the agent's radius), not walkable, when its floor is within the box's <see cref="GroundBox.Vertical"/>
    /// of the box's base; <paramref name="graph"/> itself when there are no boxes. The file's cells keep their
    /// meaning: only cells are taken away.</summary>
    public static WalkGraph Blocking(WalkGraph graph, IReadOnlyList<GroundBox> boxes, float margin)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(boxes);
        if (boxes.Count == 0)
        {
            return graph;
        }
        // Each box's covered columns and rows, worked out once, so a walkable test is one lookup.
        var file = graph.File;
        var covered = new Dictionary<(int, int), List<(float Base, float Vertical)>>();
        foreach (var box in boxes)
        {
            var reach = box.Reach(margin);
            var first = Grid(box.Centre - new Vector2(reach), file);
            var last = Grid(box.Centre + new Vector2(reach), file);
            for (var column = first.Column; column <= last.Column; column++)
            {
                for (var row = first.Row; row <= last.Row; row++)
                {
                    var x = file.Origin.X + ((column + 0.5f) * file.CellSize);
                    var z = file.Origin.Z + ((row + 0.5f) * file.CellSize);
                    if (box.Covers(x, z, margin))
                    {
                        if (!covered.TryGetValue((column, row), out var bases))
                        {
                            covered[(column, row)] = bases = [];
                        }
                        bases.Add((box.Base, box.Vertical));
                    }
                }
            }
        }
        return graph.Without(cell => covered.TryGetValue(graph.GridCell(cell), out var bases) &&
            bases.Exists(near => MathF.Abs(graph.Centre(cell).Y - near.Base) <= near.Vertical));
    }

    private static (int Column, int Row) Grid(Vector2 point, NavMeshFile file) => (
        (int)MathF.Floor((point.X - file.Origin.X) / file.CellSize),
        (int)MathF.Floor((point.Y - file.Origin.Z) / file.CellSize));

    private static Dictionary<string, IReadOnlyList<GroundBox>> Embedded()
    {
        var assembly = typeof(PropFootprints).Assembly;
        var fields = new Dictionary<string, IReadOnlyList<GroundBox>>(StringComparer.Ordinal);
        foreach (var resource in assembly.GetManifestResourceNames()
            .Where(n => n.StartsWith(ResourcePrefix, StringComparison.Ordinal)).Order(StringComparer.Ordinal))
        {
            using var stream = assembly.GetManifestResourceStream(resource);
            if (stream is not null && Parse(stream) is { Field: { } field } read)
            {
                fields[field] = read.Boxes;
            }
        }
        return fields;
    }

    private static float? Number(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number &&
        float.IsFinite(value.GetSingle())
            ? value.GetSingle()
            : null;

    private static Vector2? Pair(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Array &&
        value.GetArrayLength() == 2 && value[0].ValueKind == JsonValueKind.Number &&
        value[1].ValueKind == JsonValueKind.Number &&
        float.IsFinite(value[0].GetSingle()) && float.IsFinite(value[1].GetSingle())
            ? new Vector2(value[0].GetSingle(), value[1].GetSingle())
            : null;
}
