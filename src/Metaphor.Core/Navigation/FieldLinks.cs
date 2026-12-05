using System.Globalization;
using System.Numerics;
using System.Text.Json;

namespace Metaphor.Core.Navigation;

/// <summary>A crossable gap between two walkable areas of a field's <c>.NAV</c> cells: a stair or ramp that the file's
/// triangle mesh holds and its cells leave out. <see cref="Start"/> and <see cref="End"/> are the two cells' centres on
/// either side, in the game's units; it is walked both ways.</summary>
public readonly record struct NavLink(Vector3 Start, Vector3 End);

/// <summary>The decoded links of one field's mesh (#652): its crossable gaps, from
/// <c>data/fields/chapter1-geometry.json</c> (#1624, game build 548ddc95, Steam build 18330018;
/// docs/findings/field-geometry-chapter1-static.md). A gap counts when the mesh has a walkable surface along it and no
/// wall (<c>"crossable": true</c>). A gap whose ends land on no walkable cell of the loaded <c>.NAV</c> is left out;
/// whether another game build moves the ends onto other cells isn't checked [NEEDS VERIFICATION on a new build].
/// </summary>
public sealed class FieldLinks
{
    /// <summary>The embedded copy of the chapter 1 data.</summary>
    public const string ResourceName = "Metaphor.Core.chapter1-geometry.json";

    private static readonly Lazy<IReadOnlyDictionary<string, FieldLinks>> Shipped = new(() =>
    {
        using var stream = typeof(FieldLinks).Assembly.GetManifestResourceStream(ResourceName);
        return stream is null ? new Dictionary<string, FieldLinks>() : Parse(stream);
    });

    private FieldLinks(IReadOnlyList<NavLink> gaps) => Gaps = gaps;

    /// <summary>The crossable gaps.</summary>
    public IReadOnlyList<NavLink> Gaps { get; }

    /// <summary>The shipped links of file <c>f_AAAA_BBB</c>, or null for a field the data doesn't cover (its routes use
    /// the cells alone). The data is read on the first call.</summary>
    public static FieldLinks? For(int a, int b) =>
        Shipped.Value.TryGetValue(Name(a, b), out var links) ? links : null;

    /// <summary>Each field of a geometry file (as <c>data/fields/</c>), by its file name (<c>f_0150_002</c>). A gap
    /// whose ends aren't three finite numbers each is left out.</summary>
    public static IReadOnlyDictionary<string, FieldLinks> Parse(Stream json)
    {
        ArgumentNullException.ThrowIfNull(json);
        using var document = JsonDocument.Parse(json);
        var fields = new Dictionary<string, FieldLinks>(StringComparer.Ordinal);
        if (!document.RootElement.TryGetProperty("fields", out var list) || list.ValueKind != JsonValueKind.Array)
        {
            return fields;
        }
        foreach (var field in list.EnumerateArray())
        {
            if (field.ValueKind != JsonValueKind.Object ||
                !field.TryGetProperty("field", out var name) || name.ValueKind != JsonValueKind.String)
            {
                continue;
            }
            var gaps = new List<NavLink>();
            if (field.TryGetProperty("gaps", out var rows) && rows.ValueKind == JsonValueKind.Array)
            {
                foreach (var gap in rows.EnumerateArray())
                {
                    if (gap.ValueKind == JsonValueKind.Object &&
                        gap.TryGetProperty("crossable", out var crossable) && crossable.ValueKind == JsonValueKind.True &&
                        Point(gap, "start") is { } start && Point(gap, "end") is { } end)
                    {
                        gaps.Add(new(start, end));
                    }
                }
            }
            fields[name.GetString()!] = new(gaps);
        }
        return fields;
    }

    private static string Name(int a, int b) => string.Create(CultureInfo.InvariantCulture, $"f_{a:D4}_{b:D3}");

    private static Vector3? Point(JsonElement row, string property)
    {
        if (!row.TryGetProperty(property, out var value) || value.ValueKind != JsonValueKind.Array ||
            value.GetArrayLength() != 3)
        {
            return null;
        }
        var xyz = new float[3];
        for (var i = 0; i < 3; i++)
        {
            if (value[i].ValueKind != JsonValueKind.Number || !value[i].TryGetSingle(out xyz[i]) ||
                !float.IsFinite(xyz[i]))
            {
                return null;
            }
        }
        return new(xyz[0], xyz[1], xyz[2]);
    }
}
