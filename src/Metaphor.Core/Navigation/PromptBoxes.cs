using System.Numerics;
using System.Text.Json;

namespace Metaphor.Core.Navigation;

/// <summary>The trigger box where a thing's prompt comes up (#2368): a kind-2 volume of the world model
/// (docs/findings/field-prompt-volumes-are-kind-2-rows.md, game build 548ddc95). Its middle, its half sides across the
/// ground before the turn, how far above or below the middle it reaches, and its turn. That the game offers the action
/// from anywhere in the box is [NEEDS VERIFICATION by ear].</summary>
public sealed record PromptBox(Vector3 At, float HalfX, float HalfZ, float Rise, double TurnDegrees = 0)
{
    /// <summary>Whether <paramref name="point"/> is in the box across the ground, at any height.</summary>
    public bool Holds(Vector3 point)
    {
        var (sin, cos) = Math.SinCos(TurnDegrees * Math.PI / 180);
        var (dx, dz) = (point.X - At.X, point.Z - At.Z);
        return Math.Abs((dx * cos) - (dz * sin)) <= HalfX && Math.Abs((dx * sin) + (dz * cos)) <= HalfZ;
    }
}

/// <summary>The released fields' prompt boxes, from the world model files <see cref="FieldLinks"/> embeds
/// (<c>data/fields/maps/</c>, game build 548ddc95). Read on the first call.</summary>
public static class PromptBoxes
{
    // The least a box reaches up and down, as the virtual walk takes it (tools/Metaphor.FieldWalk, OneFloor): the
    // mod's own choice [NEEDS VERIFICATION].
    private const float LeastRise = 300;

    private static readonly Lazy<IReadOnlyDictionary<int, IReadOnlyList<PromptBox>>> Shipped = new(() =>
    {
        var assembly = typeof(PromptBoxes).Assembly;
        var all = new Dictionary<int, IReadOnlyList<PromptBox>>();
        foreach (var resource in assembly.GetManifestResourceNames()
            .Where(n => n.StartsWith(FieldLinks.ResourcePrefix, StringComparison.Ordinal)).Order(StringComparer.Ordinal))
        {
            using var stream = assembly.GetManifestResourceStream(resource);
            if (stream is not null)
            {
                foreach (var (map, boxes) in Parse(stream))
                {
                    all[map] = boxes;
                }
            }
        }
        return all;
    });

    /// <summary>The prompt boxes of the field map <paramref name="map"/> loads; none for a map no released field covers.
    /// </summary>
    public static IReadOnlyList<PromptBox> ForMap(int map) => Shipped.Value.GetValueOrDefault(map, []);

    /// <summary>A world model file's prompt boxes by map id; a volume without three numbers each for its place and size
    /// is left out.</summary>
    public static IReadOnlyDictionary<int, IReadOnlyList<PromptBox>> Parse(Stream json)
    {
        ArgumentNullException.ThrowIfNull(json);
        using var document = JsonDocument.Parse(json);
        var all = new Dictionary<int, IReadOnlyList<PromptBox>>();
        foreach (var field in Rows(document.RootElement, "fields"))
        {
            List<PromptBox> boxes = [];
            foreach (var row in Rows(field, "volumes"))
            {
                if (Number(row, "kind") is 2 && Point(row, "at") is { } at && Point(row, "size") is { } size)
                {
                    boxes.Add(new(at, size.X / 2, size.Y / 2, Math.Max(size.Z, LeastRise), Number(row, "turn") ?? 0));
                }
            }
            foreach (var map in Rows(field, "maps"))
            {
                if (map.ValueKind == JsonValueKind.Number && map.TryGetInt32(out var id))
                {
                    all[id] = boxes;
                }
            }
        }
        return all;
    }

    private static IEnumerable<JsonElement> Rows(JsonElement owner, string name) =>
        owner.ValueKind == JsonValueKind.Object && owner.TryGetProperty(name, out var list) &&
        list.ValueKind == JsonValueKind.Array ? list.EnumerateArray() : Enumerable.Empty<JsonElement>();

    private static double? Number(JsonElement row, string name) =>
        row.ValueKind == JsonValueKind.Object && row.TryGetProperty(name, out var value) &&
        value.ValueKind == JsonValueKind.Number ? value.GetDouble() : null;

    private static Vector3? Point(JsonElement row, string name)
    {
        var parts = Rows(row, name).Where(p => p.ValueKind == JsonValueKind.Number).Select(p => p.GetSingle())
            .Where(float.IsFinite).ToList();
        return parts.Count == 3 ? new Vector3(parts[0], parts[1], parts[2]) : null;
    }
}
