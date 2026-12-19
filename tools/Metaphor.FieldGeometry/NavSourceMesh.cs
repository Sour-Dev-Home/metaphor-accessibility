using System.Buffers.Binary;
using System.Numerics;

namespace Metaphor.FieldGeometry;

/// <summary>The triangle mesh in a version-3 <c>.NAV</c> file between the 0xb0-byte header and the first tile: a vertex
/// count, that many world-space (x, y, z) floats, an index count, that many <c>u32</c> indices (three per triangle), then
/// two <c>u32</c> counts that are 0 in every chapter 1 file read. That it is the geometry the cells were built from is
/// [NEEDS VERIFICATION]; its triangles lie where the cells and the player do
/// (docs/findings/field-geometry-chapter1-static.md). On game build 548ddc95… (Steam build 18330018).</summary>
public sealed class NavSourceMesh
{
    /// <summary>The largest vertex or index count read.</summary>
    public const int MaxCount = 4 * 1024 * 1024;

    private const int HeaderSize = 0xb0;
    private const int AtlusVersion = 3;
    private const int SlopeAt = 0x70;
    private const float Bucket = 200;
    private const float MaxSpan = 100_000;
    // Beyond this a bucket key could saturate at int.MaxValue and its loop never end.
    private const float MaxCoordinate = 1e8f;

    private readonly Vector3[] vertices;
    private readonly int[] indices;
    private readonly Dictionary<(int, int), List<int>> buckets = [];

    private NavSourceMesh(Vector3[] vertices, int[] indices, int tailA, int tailB, float maxSlope)
    {
        this.vertices = vertices;
        this.indices = indices;
        TailA = tailA;
        TailB = tailB;
        MaxSlope = maxSlope;
        for (var t = 0; t < TriangleCount; t++)
        {
            var (a, b, c) = Triangle(t);
            var high = Vector3.Max(a, Vector3.Max(b, c));
            var low = Vector3.Min(a, Vector3.Min(b, c));
            var span = high - low;
            if (!float.IsFinite(span.X + span.Y + span.Z) || span.X > MaxSpan || span.Z > MaxSpan ||
                MathF.Max(MathF.Abs(low.X), MathF.Abs(high.X)) > MaxCoordinate ||
                MathF.Max(MathF.Abs(low.Z), MathF.Abs(high.Z)) > MaxCoordinate)
            {
                // Not a surface anyone stands on, and a bucket loop over it would never end.
                continue;
            }
            for (var x = Key(Math.Min(a.X, Math.Min(b.X, c.X))); x <= Key(Math.Max(a.X, Math.Max(b.X, c.X))); x++)
            {
                for (var z = Key(Math.Min(a.Z, Math.Min(b.Z, c.Z))); z <= Key(Math.Max(a.Z, Math.Max(b.Z, c.Z))); z++)
                {
                    if (!buckets.TryGetValue((x, z), out var list))
                    {
                        buckets[(x, z)] = list = [];
                    }
                    list.Add(t);
                }
            }
        }
    }

    /// <summary>How many vertices the mesh has.</summary>
    public int VertexCount => vertices.Length;

    /// <summary>How many triangles the mesh has.</summary>
    public int TriangleCount => indices.Length / 3;

    /// <summary>The first and second <c>u32</c> after the indices (0 and 0 in chapter 1's files; what they count is
    /// [NEEDS VERIFICATION]).</summary>
    public int TailA { get; }

    /// <inheritdoc cref="TailA"/>
    public int TailB { get; }

    /// <summary>The agent's steepest walkable slope in degrees, from the header's agent settings at <c>+0x70</c>.</summary>
    public float MaxSlope { get; }

    /// <summary>The mesh in a <c>.NAV</c> file's bytes, or null when the file isn't version 3, or the counts don't fit
    /// the bytes, aren't a whole number of triangles, or index past the vertices. Never throws.</summary>
    public static NavSourceMesh? Parse(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < HeaderSize + 8 || !bytes.StartsWith("TEST"u8) || Int(bytes, 4) != AtlusVersion)
        {
            return null;
        }
        var vertexCount = Int(bytes, HeaderSize);
        var at = HeaderSize + 4;
        if (vertexCount is < 0 or > MaxCount || (long)vertexCount * 12 > bytes.Length - at - 4)
        {
            return null;
        }
        var vertices = new Vector3[vertexCount];
        for (var i = 0; i < vertexCount; i++, at += 12)
        {
            vertices[i] = new(Float(bytes, at), Float(bytes, at + 4), Float(bytes, at + 8));
        }
        var indexCount = Int(bytes, at);
        at += 4;
        if (indexCount is < 0 or > MaxCount || indexCount % 3 != 0 || (long)indexCount * 4 > bytes.Length - at - 8)
        {
            return null;
        }
        var indices = new int[indexCount];
        for (var i = 0; i < indexCount; i++, at += 4)
        {
            indices[i] = Int(bytes, at);
            if (indices[i] < 0 || indices[i] >= vertexCount)
            {
                return null;
            }
        }
        var slope = Float(bytes, SlopeAt);
        return new(vertices, indices, Int(bytes, at), Int(bytes, at + 4),
            float.IsFinite(slope) && slope > 0 && slope < 90 ? slope : 45);
    }

    /// <summary>Triangle <paramref name="t"/>'s three corners.</summary>
    public (Vector3 A, Vector3 B, Vector3 C) Triangle(int t) =>
        (vertices[indices[t * 3]], vertices[indices[(t * 3) + 1]], vertices[indices[(t * 3) + 2]]);

    /// <summary>The height of every triangle over the ground point (<paramref name="x"/>, <paramref name="z"/>) no
    /// steeper than <see cref="MaxSlope"/>: the surfaces an agent could stand on there.</summary>
    public IEnumerable<float> WalkableHeights(float x, float z) => Heights(x, z, MaxSlope);

    /// <summary>The height of every triangle over the ground point (<paramref name="x"/>, <paramref name="z"/>), steep
    /// or not: walls and banks too (#2197).</summary>
    public IEnumerable<float> SurfaceHeights(float x, float z) => Heights(x, z, 90);

    private IEnumerable<float> Heights(float x, float z, float maxSlope)
    {
        if (!buckets.TryGetValue((Key(x), Key(z)), out var list))
        {
            yield break;
        }
        var cosMax = MathF.Cos(maxSlope * MathF.PI / 180);
        foreach (var t in list)
        {
            var (a, b, c) = Triangle(t);
            var normal = Vector3.Cross(b - a, c - a);
            var length = normal.Length();
            if (length <= 0 || MathF.Abs(normal.Y) / length < cosMax)
            {
                continue;
            }
            if (HeightAt(a, b, c, x, z) is { } height)
            {
                yield return height;
            }
        }
    }

    /// <summary>Whether a triangle steeper than <see cref="MaxSlope"/> (a wall, a cliff face) crosses the straight
    /// segment from <paramref name="from"/> to <paramref name="to"/>.</summary>
    public bool WallCrosses(Vector3 from, Vector3 to)
    {
        var cosMax = MathF.Cos(MaxSlope * MathF.PI / 180);
        var seen = new HashSet<int>();
        var steps = Math.Max(1, (int)MathF.Ceiling(Vector2.Distance(new(from.X, from.Z), new(to.X, to.Z)) / (Bucket / 4)));
        for (var i = 0; i <= steps; i++)
        {
            var at = Vector3.Lerp(from, to, i / (float)steps);
            if (!buckets.TryGetValue((Key(at.X), Key(at.Z)), out var list))
            {
                continue;
            }
            foreach (var t in list)
            {
                if (!seen.Add(t))
                {
                    continue;
                }
                var (a, b, c) = Triangle(t);
                var normal = Vector3.Cross(b - a, c - a);
                var length = normal.Length();
                if (length > 0 && MathF.Abs(normal.Y) / length < cosMax && Crosses(from, to, a, b, c))
                {
                    return true;
                }
            }
        }
        return false;
    }

    // Möller-Trumbore, for the segment from p to q (not a ray): whether it meets the triangle.
    private static bool Crosses(Vector3 p, Vector3 q, Vector3 a, Vector3 b, Vector3 c)
    {
        var dir = q - p;
        var e1 = b - a;
        var e2 = c - a;
        var h = Vector3.Cross(dir, e2);
        var det = Vector3.Dot(e1, h);
        if (MathF.Abs(det) < 1e-6f)
        {
            return false;
        }
        var s = p - a;
        var u = Vector3.Dot(s, h) / det;
        if (u is < 0 or > 1)
        {
            return false;
        }
        var qv = Vector3.Cross(s, e1);
        var v = Vector3.Dot(dir, qv) / det;
        if (v < 0 || u + v > 1)
        {
            return false;
        }
        var t = Vector3.Dot(e2, qv) / det;
        return t is >= 0 and <= 1;
    }

    // The triangle's height over (x, z) by barycentric weights in the ground plane, or null when the point is outside it.
    private static float? HeightAt(Vector3 a, Vector3 b, Vector3 c, float x, float z)
    {
        var det = ((b.Z - c.Z) * (a.X - c.X)) + ((c.X - b.X) * (a.Z - c.Z));
        if (MathF.Abs(det) < 1e-6f)
        {
            return null;
        }
        var u = (((b.Z - c.Z) * (x - c.X)) + ((c.X - b.X) * (z - c.Z))) / det;
        var v = (((c.Z - a.Z) * (x - c.X)) + ((a.X - c.X) * (z - c.Z))) / det;
        var w = 1 - u - v;
        const float Slack = -1e-4f;
        return u >= Slack && v >= Slack && w >= Slack ? (u * a.Y) + (v * b.Y) + (w * c.Y) : null;
    }

    private static int Key(float value) => (int)MathF.Floor(value / Bucket);

    private static int Int(ReadOnlySpan<byte> bytes, int at) => BinaryPrimitives.ReadInt32LittleEndian(bytes[at..]);

    private static float Float(ReadOnlySpan<byte> bytes, int at) => BinaryPrimitives.ReadSingleLittleEndian(bytes[at..]);
}
