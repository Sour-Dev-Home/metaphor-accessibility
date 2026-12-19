using System.Globalization;
using System.Numerics;
using System.Text.Json;

namespace Metaphor.Core.Navigation;

/// <summary>One run of stairs of a field's edges file (#2216): its <paramref name="Bottom"/> and <paramref name="Top"/>
/// (the middle of the cells within a tenth of the rise of each end) and <paramref name="Up"/>, the way up across the
/// ground (x, z). Positions only.</summary>
public sealed record StairsRun(Vector3 Bottom, Vector3 Top, Vector2 Up);

/// <summary>The stairs of the released fields (#2216), from <c>data/fields/edges/</c> (<c>tools/Metaphor.FieldGeometry
/// --edges</c>, docs/findings/field-edges-and-heights-static.md): the <c>slopes</c> of kind <c>stairs</c>, cells of
/// area 62 joined into runs of 3 cells or more that rise 30 or more. That area 62 is stairs in the game is
/// [NEEDS VERIFICATION by ear] (the finding reads it from how steep it is). Ramps are left out. The same embedded files
/// as <see cref="FieldLedges"/>; generated data of positions only. On game build 548ddc95… (Steam build 18330018).
/// </summary>
public static class FieldStairs
{
    private static readonly Lazy<IReadOnlyDictionary<string, IReadOnlyList<StairsRun>>> Shipped = new(Embedded);

    /// <summary>The stairs of file <c>f_AAAA_BBB</c>, or none for a field the data doesn't cover. Read on the first
    /// call.</summary>
    public static IReadOnlyList<StairsRun> For(int a, int b) =>
        Shipped.Value.TryGetValue(string.Create(CultureInfo.InvariantCulture, $"f_{a:D4}_{b:D3}"), out var stairs)
            ? stairs
            : [];

    /// <summary>The field named in <paramref name="json"/> (one <c>data/fields/edges/</c> file) and its stairs; a run
    /// missing its bottom, top or way up is left out.</summary>
    public static (string? Field, IReadOnlyList<StairsRun> Stairs) Parse(Stream json)
    {
        ArgumentNullException.ThrowIfNull(json);
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var field = root.TryGetProperty("field", out var name) && name.ValueKind == JsonValueKind.String
            ? name.GetString()
            : null;
        var stairs = new List<StairsRun>();
        if (!root.TryGetProperty("slopes", out var list) || list.ValueKind != JsonValueKind.Array)
        {
            return (field, stairs);
        }
        foreach (var slope in list.EnumerateArray())
        {
            if (slope.ValueKind == JsonValueKind.Object &&
                slope.TryGetProperty("kind", out var kind) && kind.ValueKind == JsonValueKind.String &&
                kind.GetString() == "stairs" &&
                Numbers(slope, "bottom", 3) is [var bx, var by, var bz] &&
                Numbers(slope, "top", 3) is [var tx, var ty, var tz] &&
                Numbers(slope, "up", 2) is [var ux, var uz])
            {
                stairs.Add(new(new(bx, by, bz), new(tx, ty, tz), new(ux, uz)));
            }
        }
        return (field, stairs);
    }

    private static Dictionary<string, IReadOnlyList<StairsRun>> Embedded()
    {
        var assembly = typeof(FieldStairs).Assembly;
        var fields = new Dictionary<string, IReadOnlyList<StairsRun>>(StringComparer.Ordinal);
        foreach (var resource in assembly.GetManifestResourceNames()
            .Where(n => n.StartsWith(FieldLedges.ResourcePrefix, StringComparison.Ordinal)).Order(StringComparer.Ordinal))
        {
            using var stream = assembly.GetManifestResourceStream(resource);
            if (stream is not null && Parse(stream) is { Field: { } field } read)
            {
                fields[field] = read.Stairs;
            }
        }
        return fields;
    }

    private static float[]? Numbers(JsonElement element, string name, int count) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Array &&
        value.GetArrayLength() == count &&
        value.EnumerateArray().All(n => n.ValueKind == JsonValueKind.Number && float.IsFinite(n.GetSingle()))
            ? [.. value.EnumerateArray().Select(n => n.GetSingle())]
            : null;
}
