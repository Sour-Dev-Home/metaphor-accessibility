using System.Globalization;
using System.Numerics;
using System.Text.Json;

namespace Metaphor.FieldGeometry;

/// <summary>The guidance report's edge check (#2197): an objective marker or waypoint so near a drop deeper than a step
/// (<see cref="DropBand.Fall"/>, <see cref="DropBand.High"/> or <see cref="DropBand.Open"/>) that a walk to it may
/// go over, from the field's file in <c>data/fields/edges</c>.</summary>
internal static class GuidanceEdges
{
    /// <summary>How near the guidance point must be: the agent's radius plus <see cref="FieldEdges.PointSpacing"/>,
    /// since every cell side of a ledge lies within that spacing of one of its points.</summary>
    public static float Reach(float radius) => radius + FieldEdges.PointSpacing;

    /// <summary>The lines for one field: each marker whose areas hold the ledge's, and each waypoint with a height
    /// within <see cref="FieldGeometryBuilder.AreaVertical"/> of the ledge, within <see cref="Reach"/> of a ledge's
    /// point across the ground; the nearest ledge each.</summary>
    public static IEnumerable<string> Lines(string? edgesJson, IEnumerable<FieldMarker> markers,
        IEnumerable<(int Row, float X, float? Y, float Z)> waypoints)
    {
        if (edgesJson is null)
        {
            yield break;
        }
        float radius;
        using (var document = JsonDocument.Parse(edgesJson))
        {
            var nav = document.RootElement.GetProperty("nav");
            if (nav.ValueKind != JsonValueKind.Object)
            {
                yield break;
            }
            radius = nav.GetProperty("radius").GetSingle();
        }
        var ledges = FieldEdgesRun.Ledges(edgesJson).Where(l => l.Band != DropBand.Step).ToList();
        var reach = Reach(radius);
        foreach (var m in markers)
        {
            if (Nearest(ledges.Where(l => l.Area is { } a && m.Areas.Contains(a)), m.X, null, m.Z, reach) is { } near)
            {
                yield return Inv($"kind {m.Kind} #{m.Index} at ({m.X:0}, {m.Z:0}): {Describe(near)}");
            }
        }
        foreach (var w in waypoints)
        {
            if (w.Y is { } y && Nearest(ledges, w.X, y, w.Z, reach) is { } near)
            {
                yield return Inv($"row {w.Row} at ({w.X:0}, {y:0}, {w.Z:0}): {Describe(near)}");
            }
        }
    }

    private static (LedgeMark Ledge, float Distance)? Nearest(IEnumerable<LedgeMark> ledges, float x, float? y, float z,
        float reach) =>
        ledges.SelectMany(l => l.Points.Where(p => y is not { } h || MathF.Abs(p.Y - h) <= FieldGeometryBuilder.AreaVertical)
                .Select(p => (Ledge: l, Distance: Vector2.Distance(new(p.X, p.Z), new(x, z)))))
            .Where(n => n.Distance <= reach)
            .OrderBy(n => n.Distance)
            .Select(n => ((LedgeMark, float)?)n)
            .FirstOrDefault();

    private static string Describe((LedgeMark Ledge, float Distance) near) =>
        Inv($"{near.Distance:0} from a ledge, {FieldEdgesRun.Band(near.Ledge.Band)}") +
        (near.Ledge.Drop is { } d ? Inv($" drop of {d:0}") : " drop with no floor below") +
        (near.Ledge.Area is { } a ? Inv($", area {a}") : "");

    private static string Inv(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
