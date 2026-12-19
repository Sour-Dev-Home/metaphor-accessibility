using System.Buffers.Binary;
using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using Metaphor.Core.Navigation;

namespace Metaphor.FieldGeometry;

/// <summary>One box shape of a placed model's <c>.DCL</c> collision file: its half sizes, turn and centre in the model's
/// own space (docs/findings/prop-footprints-from-dcl-boxes-static.md).</summary>
public readonly record struct DclBox(Vector3 Half, Quaternion Turn, Vector3 Centre);

/// <summary>A prop's footprint record: the <c>.obj</c> record's id, name and raw type, its base height, and its boxes
/// across the ground; none when its model has no box (not solid).</summary>
public sealed record PropFootprint(int Id, string Name, int Raw, float Y, IReadOnlyList<GroundBox> Boxes);

/// <summary>The <c>--footprints</c> stage (#2189): for every world-model field with <c>.obj</c> records the model
/// calls props, each one's collision boxes from its model's <c>.DCL</c> file, placed by the record's position, turn and
/// scale, written to <c>data/fields/footprints/&lt;field&gt;.json</c> for <see cref="PropFootprints"/>. Reads the
/// world model's files and the archive; writes ids, sizes and positions only. On game build 548ddc95… (Steam build
/// 18330018).</summary>
public static class PropFootprintsRun
{
    /// <summary>Where the files go, from the repository root.</summary>
    public const string Folder = "data/fields/footprints";

    /// <summary>The files' format.</summary>
    public const int Format = 1;

    /// <summary>The usage line.</summary>
    public const string Usage = "usage: field-geometry --footprints <cpk> [--out-dir <folder>], from the repository root";

    private const string Source = "tools/Metaphor.FieldGeometry --footprints, docs/findings/prop-footprints-from-dcl-boxes-static.md";
    private const int DclVersion = 210;
    private const int ShapesAt = 0xc;
    private const int ShapeSize = 0xcc;
    private const int BoxKind = 1;

    // The files' walkable height, an agent's: a box starting higher than this above the record is overhead (ours).
    private const float Overhead = 150;

    /// <summary>The archive path of the <c>.DCL</c> file of model <paramref name="raw"/> (a <c>.obj</c> record's
    /// <c>+0x68</c>): its low 16 bits are the folder number and its high 16 the model number, so <c>0x02ea0004</c> is
    /// <c>o_0004_746_00.DCL</c>.</summary>
    public static string DclPath(int raw) => string.Create(CultureInfo.InvariantCulture,
        $"COMMON/model/field/collision/o_{raw & 0xffff:D4}_{(raw >>> 16) & 0xffff:D3}_00.DCL");

    /// <summary>The box shapes in <paramref name="bytes"/>, or null when they aren't a version-210 <c>.DCL</c>: the
    /// version, a zero, the shape count, then <c>0xcc</c>-byte shapes from <c>0xc</c>, each a group, a kind (1 a box), the
    /// half sizes at <c>+0x10</c>, a quaternion (x, y, z, w) at <c>+0x20</c>, the centre at <c>+0x30</c> and a name at
    /// <c>+0x40</c>. A shape of another kind, or with a turn that isn't a unit quaternion or sizes that aren't positive, is
    /// left out.</summary>
    public static IReadOnlyList<DclBox>? ParseDcl(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < ShapesAt || BinaryPrimitives.ReadInt32LittleEndian(bytes) != DclVersion)
        {
            return null;
        }
        var count = BinaryPrimitives.ReadUInt32LittleEndian(bytes[8..]);
        if (count > (uint)(bytes.Length - ShapesAt) / ShapeSize)
        {
            return null;
        }
        var boxes = new List<DclBox>();
        for (var i = 0; i < (int)count; i++)
        {
            var shape = bytes.Slice(ShapesAt + (i * ShapeSize), ShapeSize);
            var half = Vector(shape, 0x10);
            var turn = new Quaternion(Vector(shape, 0x20), BinaryPrimitives.ReadSingleLittleEndian(shape[0x2c..]));
            var centre = Vector(shape, 0x30);
            if (BinaryPrimitives.ReadInt32LittleEndian(shape[4..]) == BoxKind && half is { X: > 0, Y: > 0, Z: > 0 } &&
                float.IsFinite(half.X + half.Y + half.Z) && float.IsFinite(centre.X + centre.Y + centre.Z) &&
                MathF.Abs(turn.LengthSquared() - 1) < 1e-3f)
            {
                boxes.Add(new(half, turn, centre));
            }
        }
        return boxes;
    }

    /// <summary>The ground boxes of <paramref name="boxes"/> placed by <paramref name="record"/>: each box's centre and
    /// half sizes scaled by the record's scale, turned by its y rotation (degrees) plus the box's own turn about y, and
    /// moved to its position. A record or box tilted about x or z gets none, as its footprint isn't a rectangle, and so does
    /// a box whose bottom is more than 150 above the record (an agent's height), which stands over the floor.</summary>
    public static IReadOnlyList<GroundBox> Place(LayoutRecord record, IReadOnlyList<DclBox> boxes)
    {
        ArgumentNullException.ThrowIfNull(boxes);
        if (!Level(record.Rotation.X) || !Level(record.Rotation.Z))
        {
            return [];
        }
        var placed = new List<GroundBox>();
        var (sin, cos) = MathF.SinCos(record.Rotation.Y * (MathF.PI / 180));
        foreach (var box in boxes)
        {
            // A box whose bottom is above an agent's head (a beam, a sign) blocks no floor.
            if (MathF.Abs(box.Turn.X) > 1e-3f || MathF.Abs(box.Turn.Z) > 1e-3f ||
                (box.Centre.Y - box.Half.Y) * MathF.Abs(record.Scale.Y) > Overhead)
            {
                continue;
            }
            var ownYaw = 2 * MathF.Atan2(box.Turn.Y, box.Turn.W) * (180 / MathF.PI);
            var x = box.Centre.X * record.Scale.X;
            var z = box.Centre.Z * record.Scale.Z;
            // As Matrix4x4.CreateRotationY: local (x, z) goes to (x cos + z sin, −x sin + z cos).
            var at = new Vector2(record.Position.X + (x * cos) + (z * sin), record.Position.Z - (x * sin) + (z * cos));
            placed.Add(new(at, new(box.Half.X * MathF.Abs(record.Scale.X), box.Half.Z * MathF.Abs(record.Scale.Z)),
                Normal(record.Rotation.Y + ownYaw), record.Position.Y));
        }
        // A model's two shape groups often hold the same box (o_0004_746_00.DCL): one is enough.
        return [.. placed.Distinct()];
    }

    /// <summary>One field's file: the format, build and source, the field, and its props in record order.</summary>
    public static string Write(string field, IReadOnlyList<PropFootprint> props)
    {
        ArgumentNullException.ThrowIfNull(props);
        var text = new StringBuilder();
        text.Append("{\n  \"format\": ").Append(GeometryJson.Int(Format)).Append(",\n  \"build\": ")
            .Append(GeometryJson.Str(GeometryJson.Build)).Append(",\n  \"source\": ").Append(GeometryJson.Str(Source))
            .Append(",\n  \"field\": ").Append(GeometryJson.Str(field)).Append(",\n  \"props\": [");
        for (var i = 0; i < props.Count; i++)
        {
            var p = props[i];
            text.Append(i == 0 ? "\n" : ",\n").Append("    {\"id\": ").Append(GeometryJson.Int(p.Id))
                .Append(", \"name\": ").Append(GeometryJson.Str(p.Name)).Append(", \"raw\": ")
                .Append(GeometryJson.Str(PlacedObjects.RawType(p.Raw))).Append(", \"solid\": ")
                .Append(p.Boxes.Count > 0 ? "true" : "false").Append(", \"y\": ").Append(GeometryJson.Num(p.Y))
                .Append(", \"boxes\": [")
                .Append(string.Join(", ", p.Boxes.Select(b =>
                    $"{{\"at\": [{GeometryJson.Num(b.Centre.X)}, {GeometryJson.Num(b.Centre.Y)}], \"half\": [" +
                    $"{GeometryJson.Num(b.Half.X)}, {GeometryJson.Num(b.Half.Y)}], \"yaw\": {GeometryJson.Num(b.Yaw)}}}")))
                .Append("]}");
        }
        text.Append(props.Count == 0 ? "]\n}\n" : "\n  ]\n}\n");
        return text.ToString();
    }

    /// <summary>The props of field <c>f_&lt;a&gt;_&lt;b&gt;</c>: its <c>.obj</c> records whose ids
    /// <paramref name="props"/> holds, each with the boxes of its model's <c>.DCL</c> file as <paramref name="read"/>
    /// gives it (none when it's missing); null when the field has no <c>.obj</c> file.</summary>
    public static IReadOnlyList<PropFootprint>? Field(int a, int b, Func<string, byte[]?> read, IReadOnlySet<int> props)
    {
        ArgumentNullException.ThrowIfNull(read);
        ArgumentNullException.ThrowIfNull(props);
        if (read(InteractablesBuilder.ObjectPath(a, b)) is not { } bytes || LayoutRecords.Parse(bytes, "OBJ") is not { } records)
        {
            return null;
        }
        return [.. records.Where(r => props.Contains(r.Id)).Select(r => new PropFootprint(r.Id, r.Name, r.Raw,
            r.Position.Y, read(DclPath(r.Raw)) is { } dcl && ParseDcl(dcl) is { } boxes ? Place(r, boxes) : []))];
    }

    /// <summary>Writes every world-model field's file that has props; 0 done, 1 the world model's index is missing.
    /// </summary>
    public static int Run(Func<string, byte[]?> read, string root, string outDir, TextWriter output, TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(read);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);
        var maps = Path.Combine(root, WorldModel.Folder);
        if (!File.Exists(Path.Combine(maps, WorldModel.IndexName)))
        {
            error.WriteLine($"no {WorldModel.Folder}/{WorldModel.IndexName} under {root}");
            return 1;
        }
        var target = Path.Combine(root, outDir);
        Directory.CreateDirectory(target);
        var (fields, solid, total) = (0, 0, 0);
        foreach (var path in Directory.EnumerateFiles(maps, "f_*.json").Order(StringComparer.Ordinal))
        {
            var name = Path.GetFileNameWithoutExtension(path);
            if (FieldNumbers(name) is not { } numbers ||
                Field(numbers.A, numbers.B, read, PropIds(File.ReadAllText(path))) is not { Count: > 0 } props)
            {
                continue;
            }
            File.WriteAllText(Path.Combine(target, name + ".json"), Write(name, props), new UTF8Encoding(false));
            (fields, solid, total) = (fields + 1, solid + props.Count(p => p.Boxes.Count > 0), total + props.Count);
            output.WriteLine($"{name}: {props.Count} props, {props.Count(p => p.Boxes.Count > 0)} solid");
        }
        output.WriteLine($"{fields} fields, {total} props, {solid} solid, to {outDir}");
        return 0;
    }

    /// <summary>The ids of the objects a world-model file lists as props from <c>.obj</c>.</summary>
    public static IReadOnlySet<int> PropIds(string worldModelJson)
    {
        using var document = JsonDocument.Parse(worldModelJson);
        var ids = new HashSet<int>();
        if (!document.RootElement.TryGetProperty("fields", out var fields) || fields.ValueKind != JsonValueKind.Array)
        {
            return ids;
        }
        foreach (var field in fields.EnumerateArray())
        {
            if (!field.TryGetProperty("objects", out var objects) || objects.ValueKind != JsonValueKind.Array)
            {
                continue;
            }
            foreach (var o in objects.EnumerateArray())
            {
                if (o.TryGetProperty("kind", out var kind) && kind.ValueEquals(PlacedObjects.Prop) &&
                    o.TryGetProperty("source", out var source) && source.ValueEquals(".obj") &&
                    o.TryGetProperty("id", out var id) && id.TryGetInt32(out var number))
                {
                    ids.Add(number);
                }
            }
        }
        return ids;
    }

    private static (int A, int B)? FieldNumbers(string name) =>
        name.Length == 10 && name.StartsWith("f_", StringComparison.Ordinal) && name[6] == '_' &&
        int.TryParse(name.AsSpan(2, 4), NumberStyles.None, CultureInfo.InvariantCulture, out var a) &&
        int.TryParse(name.AsSpan(7, 3), NumberStyles.None, CultureInfo.InvariantCulture, out var b)
            ? (a, b)
            : null;

    private static bool Level(float degrees) => MathF.Abs(Normal(degrees)) < 0.5f;

    // Degrees in (−180, 180].
    private static float Normal(float degrees)
    {
        var turned = degrees % 360;
        return turned > 180 ? turned - 360 : turned <= -180 ? turned + 360 : turned;
    }

    private static Vector3 Vector(ReadOnlySpan<byte> bytes, int at) => new(
        BinaryPrimitives.ReadSingleLittleEndian(bytes[at..]), BinaryPrimitives.ReadSingleLittleEndian(bytes[(at + 4)..]),
        BinaryPrimitives.ReadSingleLittleEndian(bytes[(at + 8)..]));
}
