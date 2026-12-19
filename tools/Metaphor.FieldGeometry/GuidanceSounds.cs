using System.Text.Json;

namespace Metaphor.FieldGeometry;

/// <summary>The guidance report's sound-landmark check (#2260): which released fields have nothing in
/// <c>data/fields/ambient/ambient.json</c> (format 2, docs/findings/field-ambient-sounds-static.md) that a player could
/// steer by ear: no placed looping emitter, no crowd volume, and no ambience bed of a kind that names a source. Where
/// the emitters sound and whether a volume is where the chatter plays are [NEEDS VERIFICATION] (#2196), so a field
/// with any of them counts as having one. Reads only the repository's JSON; data from game build 548ddc95… (Steam
/// build 18330018).</summary>
public static class GuidanceSounds
{
    /// <summary>The bed kinds (<see cref="AmbienceBeds"/>) that name a source a player could tell the place by: a
    /// crowd, a bell, the sea, water, a waterway, a fire, a vehicle's engine, a volcano. Wind, rooms, halls, caves,
    /// ruins, dungeons, forest, desert and the like are a place's general air, the same in every direction.</summary>
    public static IReadOnlySet<string> SourceBeds { get; } = new HashSet<string>(
        ["crowd", "indoor-crowd", "bell", "sea", "water", "waterway", "fire", "vehicle", "volcano"], StringComparer.Ordinal);

    /// <summary>The detail of each released field without a sound landmark, by field, from <paramref name="ambientJson"/>
    /// and the released list <paramref name="released"/> (one field per line). Empty when either is null.</summary>
    public static IReadOnlyDictionary<string, string> Missing(string? ambientJson, string? released)
    {
        var missing = new Dictionary<string, string>(StringComparer.Ordinal);
        if (ambientJson is null || released is null)
        {
            return missing;
        }
        using var document = JsonDocument.Parse(ambientJson);
        var fields = document.RootElement.GetProperty("fields").EnumerateArray()
            .ToDictionary(f => f.GetProperty("field").GetString() ?? "", f => f.Clone(), StringComparer.Ordinal);
        foreach (var name in released.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!fields.TryGetValue(name, out var field))
            {
                missing[name] = "not in the ambient file";
                continue;
            }
            var loops = field.GetProperty("emitters").EnumerateArray()
                .Any(e => e.GetProperty("loops").GetBoolean() && e.GetProperty("at").ValueKind != JsonValueKind.Null);
            var crowds = field.GetProperty("crowds").GetArrayLength() > 0;
            var bed = field.TryGetProperty("bed", out var b) && b.ValueKind == JsonValueKind.Object
                ? b.GetProperty("cues").EnumerateArray().Select(c => c.GetProperty("kind").GetString() ?? "").Distinct().ToList()
                : null;
            if (!loops && !crowds && !(bed?.Any(SourceBeds.Contains) ?? false))
            {
                missing[name] = "no looping emitter, crowd volume or source bed; " +
                    (bed is null ? "no bed" : bed.Count == 0 ? "bed has no cues" : "bed " + string.Join(", ", bed));
            }
        }
        return missing;
    }
}
