using System.Numerics;

namespace Metaphor.FieldGeometry;

/// <summary>A placed collision triangle in world units, the model it came from and its mesh's tags.</summary>
public readonly record struct ColTriangle(Vector3 A, Vector3 B, Vector3 C, string Model, int Group, int Tag);

/// <summary>The nearest steep triangle to a floor point: its distance across the ground and the triangle.</summary>
public readonly record struct ColHit(float Distance, ColTriangle Triangle);

/// <summary>A field's placed collision triangles, bucketed across the ground so a floor point only meets those near
/// it. "Steep" is steeper than <see cref="SlopeDegrees"/>, the walkable slope (docs/findings/field-col-meshes-static.md).
/// A steep triangle is in a walker's way when some of it lies between a climb and an agent's height above the floor.
/// </summary>
public sealed class CollisionGround
{
    /// <summary>The steepest walkable slope, the released fields' <c>.NAV</c> slope (data/fields/maps).</summary>
    public const float SlopeDegrees = 40;

    private const float Bucket = 200;

    private readonly Dictionary<(int, int), List<ColTriangle>> steep = [];
    private readonly Dictionary<(int, int), List<ColTriangle>> all = [];
    private readonly float reach;

    /// <summary>The triangles, answering for points up to <paramref name="reach"/> away across the ground.</summary>
    public CollisionGround(IEnumerable<ColTriangle> triangles, float reach)
    {
        ArgumentNullException.ThrowIfNull(triangles);
        this.reach = reach;
        var flat = MathF.Cos(SlopeDegrees * (MathF.PI / 180));
        foreach (var t in triangles)
        {
            var normal = Vector3.Cross(t.B - t.A, t.C - t.A);
            var length = normal.Length();
            if (!float.IsFinite(length) || length <= 0)
            {
                continue;
            }
            var isSteep = MathF.Abs(normal.Y) / length < flat;
            var minX = MathF.Min(t.A.X, MathF.Min(t.B.X, t.C.X)) - reach;
            var maxX = MathF.Max(t.A.X, MathF.Max(t.B.X, t.C.X)) + reach;
            var minZ = MathF.Min(t.A.Z, MathF.Min(t.B.Z, t.C.Z)) - reach;
            var maxZ = MathF.Max(t.A.Z, MathF.Max(t.B.Z, t.C.Z)) + reach;
            // A triangle wider than any field would fill memory: not one of the game's.
            if (maxX - minX > 200_000 || maxZ - minZ > 200_000)
            {
                continue;
            }
            for (var x = Key(minX); x <= Key(maxX); x++)
            {
                for (var z = Key(minZ); z <= Key(maxZ); z++)
                {
                    Add(all, (x, z), t);
                    if (isSteep)
                    {
                        Add(steep, (x, z), t);
                    }
                }
            }
        }
    }

    /// <summary>True when some triangle passes under or over <paramref name="floor"/>'s point within
    /// <paramref name="tolerance"/> of its height: the meshes hold that ground.</summary>
    public bool HoldsFloor(Vector3 floor, float tolerance)
    {
        if (!all.TryGetValue((Key(floor.X), Key(floor.Z)), out var near))
        {
            return false;
        }
        foreach (var t in near)
        {
            if (HeightAt(t, floor.X, floor.Z) is { } y && MathF.Abs(y - floor.Y) <= tolerance)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>The nearest steep triangle within the reach of <paramref name="floor"/> that has a part between
    /// <paramref name="climb"/> and <paramref name="height"/> above it, or null when none does.</summary>
    public ColHit? Nearest(Vector3 floor, float climb, float height)
    {
        if (!steep.TryGetValue((Key(floor.X), Key(floor.Z)), out var near))
        {
            return null;
        }
        var (low, high) = (floor.Y + climb, floor.Y + height);
        var point = new Vector2(floor.X, floor.Z);
        ColHit? best = null;
        Span<Vector3> first = stackalloc Vector3[8];
        Span<Vector3> second = stackalloc Vector3[8];
        foreach (var t in near)
        {
            if (MathF.Max(t.A.Y, MathF.Max(t.B.Y, t.C.Y)) <= low || MathF.Min(t.A.Y, MathF.Min(t.B.Y, t.C.Y)) >= high)
            {
                continue;
            }
            first[0] = t.A;
            first[1] = t.B;
            first[2] = t.C;
            var n = Clip(first[..3], second, low, 1);
            n = Clip(second[..n], first, high, -1);
            var distance = Distance(point, first[..n]);
            if (distance <= (best?.Distance ?? reach))
            {
                best = new(distance, t);
            }
        }
        return best;
    }

    private static void Add(Dictionary<(int, int), List<ColTriangle>> into, (int, int) key, ColTriangle t)
    {
        if (!into.TryGetValue(key, out var list))
        {
            into[key] = list = [];
        }
        list.Add(t);
    }

    private static int Key(float at) => (int)MathF.Floor(at / Bucket);

    // The part of the polygon on the side of the height the sign names (1 above, -1 below).
    private static int Clip(ReadOnlySpan<Vector3> polygon, Span<Vector3> into, float height, int sign)
    {
        var n = 0;
        for (var i = 0; i < polygon.Length; i++)
        {
            var from = polygon[i];
            var to = polygon[(i + 1) % polygon.Length];
            var a = (from.Y - height) * sign;
            var b = (to.Y - height) * sign;
            if (a >= 0)
            {
                into[n++] = from;
            }
            if ((a >= 0) != (b >= 0))
            {
                into[n++] = Vector3.Lerp(from, to, a / (a - b));
            }
        }
        return n;
    }

    // The distance across the ground to a flat-projected convex polygon; 0 inside it. A wall projects to a line.
    private static float Distance(Vector2 point, ReadOnlySpan<Vector3> polygon)
    {
        var best = float.PositiveInfinity;
        var (left, right) = (false, false);
        for (var i = 0; i < polygon.Length; i++)
        {
            var a = new Vector2(polygon[i].X, polygon[i].Z);
            var next = polygon[(i + 1) % polygon.Length];
            var edge = new Vector2(next.X, next.Z) - a;
            var to = point - a;
            var along = edge.LengthSquared() > 0 ? Math.Clamp(Vector2.Dot(to, edge) / edge.LengthSquared(), 0, 1) : 0;
            best = MathF.Min(best, Vector2.Distance(to, edge * along));
            var side = (edge.X * to.Y) - (edge.Y * to.X);
            left |= side > 1e-3f;
            right |= side < -1e-3f;
        }
        // Inside only when the point is on one side of every edge and the polygon has an area across the ground.
        return left != right && Area(polygon) > 1 ? 0 : best;
    }

    private static float Area(ReadOnlySpan<Vector3> polygon)
    {
        var twice = 0f;
        for (var i = 1; i + 1 < polygon.Length; i++)
        {
            var a = polygon[i] - polygon[0];
            var b = polygon[i + 1] - polygon[0];
            twice += (a.X * b.Z) - (a.Z * b.X);
        }
        return MathF.Abs(twice) / 2;
    }

    // The triangle's height over (x, z), or null when the point is outside it across the ground.
    private static float? HeightAt(ColTriangle t, float x, float z)
    {
        var area = ((t.B.Z - t.C.Z) * (t.A.X - t.C.X)) + ((t.C.X - t.B.X) * (t.A.Z - t.C.Z));
        if (MathF.Abs(area) < 1e-3f)
        {
            return null;
        }
        var u = (((t.B.Z - t.C.Z) * (x - t.C.X)) + ((t.C.X - t.B.X) * (z - t.C.Z))) / area;
        var v = (((t.C.Z - t.A.Z) * (x - t.C.X)) + ((t.A.X - t.C.X) * (z - t.C.Z))) / area;
        return u >= -1e-4f && v >= -1e-4f && u + v <= 1 + 1e-4f
            ? (u * t.A.Y) + (v * t.B.Y) + ((1 - u - v) * t.C.Y)
            : null;
    }
}
