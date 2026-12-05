using System.Text.Json;

namespace Metaphor.TrailMap;

/// <summary>One line of the mod's Debug <c>trail.txt</c> (#652, #1586): its time, why it was written, its name and
/// details, and where the player was. A field the line lacks is null.</summary>
public sealed record TrailLine(
    long Ms, string Why, string? What, int? Map, string? Field, int? Row, string? Flag, string? DungeonFlags,
    double? X, double? Y, double? Z, IReadOnlyDictionary<string, string> Data)
{
    /// <summary>The lines of <paramref name="lines"/> that parse as trail lines; a broken one (a crash mid-write) is
    /// skipped.</summary>
    public static IReadOnlyList<TrailLine> Parse(IEnumerable<string> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        var parsed = new List<TrailLine>();
        foreach (var line in lines)
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }
            try
            {
                using var document = JsonDocument.Parse(line);
                if (From(document.RootElement) is { } trail)
                {
                    parsed.Add(trail);
                }
            }
            catch (JsonException)
            {
                // A line cut short by the game closing: skipped.
            }
        }
        return parsed;
    }

    private static TrailLine? From(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object || Text(root, "why") is not { } why)
        {
            return null;
        }
        var data = new Dictionary<string, string>(StringComparer.Ordinal);
        if (root.TryGetProperty("data", out var pairs) && pairs.ValueKind == JsonValueKind.Object)
        {
            foreach (var pair in pairs.EnumerateObject())
            {
                data[pair.Name] = pair.Value.ValueKind == JsonValueKind.String ? pair.Value.GetString()! : pair.Value.ToString();
            }
        }
        return new(
            Number(root, "ms") is { } ms ? (long)ms : 0, why, Text(root, "what"),
            Number(root, "map") is { } map ? (int)map : null, Text(root, "field"),
            Number(root, "row") is { } row ? (int)row : null, Text(root, "flag"), Text(root, "dungeonFlags"),
            Number(root, "x"), Number(root, "y"), Number(root, "z"), data);
    }

    private static string? Text(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static double? Number(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetDouble() : null;
}
