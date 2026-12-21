using System.Globalization;
using System.Numerics;
using System.Text.Json;

namespace Metaphor.FieldGeometry;

/// <summary>The enemy spawns of one walkable area of a field (#2212; <paramref name="Area"/> null when the world model
/// gives a spawn none): the spawns a placement row has standing, those it has roaming and those no row fills, by name,
/// then the least and most sight radius and enemy level over all their rows. A spawn's rows are variants, so it may
/// both stand and roam.</summary>
public sealed record EnemyArea(string Field, IReadOnlyList<int> Maps, int? Chapter, int? Area, IReadOnlyList<string> Standing,
    IReadOnlyList<string> Roaming, IReadOnlyList<string> Unfilled, (int Min, int Max)? Sight, (int Min, int Max)? Levels);

/// <summary>The field enemies data (<c>data/fields/field-enemies.json</c>, #2193) as the guidance report uses it: where
/// enemies stand and roam, and which targets lie in a standing enemy's sight (#2212;
/// docs/findings/field-enemies-static.md). No walls are looked for between an enemy and a target.</summary>
public sealed class GuidanceEnemies
{
    // The kind whose rows with no anchor roam (field-enemies-static.md, "Who walks"; [NEEDS VERIFICATION]).
    private const int Roams = 10;

    // The most enemies one line names, those facing the target first, then the nearest.
    private const int Named = 3;

    private sealed record Variant(int? Radius, int Angle, bool Roaming, IReadOnlyList<int> Levels);

    private sealed record Spawn(string Name, Vector3 At, float Facing, IReadOnlyList<Variant> Variants);

    private readonly Dictionary<string, List<Spawn>> fields;

    private GuidanceEnemies(Dictionary<string, List<Spawn>> fields) => this.fields = fields;

    /// <summary>Every released field's enemy areas, by field then area; none with no enemy data.</summary>
    public static IReadOnlyList<EnemyArea> Areas(GuidanceInputs inputs)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        var enemies = Parse(inputs.FieldEnemies);
        var chapters = GuidanceReport.Chapters(inputs);
        var areas = new List<EnemyArea>();
        foreach (var (name, spawns) in enemies.fields.OrderBy(f => f.Key, StringComparer.Ordinal))
        {
            var field = inputs.Models.TryGetValue(name, out var model) ? GuidanceField.Parse(model) : null;
            var areaOf = (field?.Objects ?? []).Where(o => o.Kind == PlacedObjects.Enemy)
                .ToDictionary(o => o.Name, o => o.Area, StringComparer.Ordinal);
            int? chapter = chapters.TryGetValue(name, out var c) ? c : null;
            foreach (var group in spawns.GroupBy(s => areaOf.GetValueOrDefault(s.Name)).OrderBy(g => g.Key ?? int.MaxValue))
            {
                var variants = group.SelectMany(s => s.Variants).ToList();
                areas.Add(new(name, field?.Maps ?? [], chapter, group.Key,
                    [.. group.Where(s => s.Variants.Any(v => !v.Roaming)).Select(s => s.Name)],
                    [.. group.Where(s => s.Variants.Any(v => v.Roaming)).Select(s => s.Name)],
                    [.. group.Where(s => s.Variants.Count == 0).Select(s => s.Name)],
                    Range(variants.Where(v => v.Radius is not null).Select(v => v.Radius!.Value)),
                    Range(variants.SelectMany(v => v.Levels))));
            }
        }
        return areas;
    }

    /// <summary>The standing enemies of <paramref name="field"/> whose sight radius holds (<paramref name="x"/>,
    /// <paramref name="z"/>), as a report detail's end; null with none. With <paramref name="heights"/>, only enemies
    /// that stand between its <c>Low</c> and <c>High</c> count.</summary>
    internal string? Seeing(string field, float x, float z, (float Low, float High)? heights)
    {
        var seeing = new List<(string Name, float Distance, int Radius, bool Cone)>();
        foreach (var s in fields.GetValueOrDefault(field) ?? [])
        {
            if (heights is { } h && (s.At.Y < h.Low || s.At.Y > h.High))
            {
                continue;
            }
            var (dx, dz) = (x - s.At.X, z - s.At.Z);
            var distance = MathF.Sqrt((dx * dx) + (dz * dz));
            var reaching = s.Variants.Where(v => !v.Roaming && v.Radius >= distance).ToList();
            if (reaching.Count == 0)
            {
                continue;
            }
            // Forward is (sin, 0, cos) of the facing in degrees; the angle is the cone's full width.
            var (sin, cos) = MathF.SinCos(s.Facing * MathF.PI / 180);
            var off = distance == 0 ? 0 : MathF.Acos(Math.Clamp(((dx * sin) + (dz * cos)) / distance, -1, 1)) * 180 / MathF.PI;
            var facing = reaching.Where(v => off <= v.Angle / 2f).ToList();
            seeing.Add((s.Name, distance, (facing.Count > 0 ? facing : reaching).Max(v => v.Radius!.Value), facing.Count > 0));
        }
        if (seeing.Count == 0)
        {
            return null;
        }
        var named = seeing.OrderByDescending(e => e.Cone).ThenBy(e => e.Distance).ThenBy(e => e.Name, StringComparer.Ordinal)
            .Take(Named).Select(e => string.Create(CultureInfo.InvariantCulture,
                $"{e.Name} {e.Distance:0} of {e.Radius}, {(e.Cone ? "in" : "outside")} its cone"));
        return string.Create(CultureInfo.InvariantCulture, $"inside the sight radius of {seeing.Count} standing: ") +
            string.Join("; ", named) + (seeing.Count > Named ? string.Create(CultureInfo.InvariantCulture, $"; {seeing.Count - Named} more") : "");
    }

    /// <summary>The data from the file's JSON; empty with none.</summary>
    internal static GuidanceEnemies Parse(string? json)
    {
        var fields = new Dictionary<string, List<Spawn>>(StringComparer.Ordinal);
        if (json is null)
        {
            return new(fields);
        }
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        static int Int(JsonElement e, string name) => e.GetProperty(name).GetInt32();
        var sights = root.GetProperty("sight").EnumerateArray()
            .ToDictionary(s => Int(s, "ai"), s => (Radius: Int(s, "radius"), Angle: Int(s, "angle")));
        var levels = root.GetProperty("enemies").EnumerateArray().ToDictionary(e => Int(e, "id"), e => Int(e, "level"));
        var encounters = root.GetProperty("encounters").EnumerateArray().ToDictionary(e => Int(e, "id"),
            e => e.GetProperty("enemies").EnumerateArray().Select(i => i.GetInt32()).Where(levels.ContainsKey)
                .Select(i => levels[i]).ToList());
        Variant Row(JsonElement v)
        {
            var seen = sights.TryGetValue(Int(v, "ai"), out var sight);
            return new(seen ? sight.Radius : null, seen ? sight.Angle : 0, Int(v, "kind") == Roams && Int(v, "anchor") == -1,
                encounters.GetValueOrDefault(Int(v, "encounter")) ?? []);
        }
        foreach (var field in root.GetProperty("fields").EnumerateArray())
        {
            var spawns = field.GetProperty("spawns").EnumerateArray().Select(s =>
            {
                var at = s.GetProperty("at");
                return new Spawn(s.GetProperty("name").GetString() ?? "",
                    new(at[0].GetSingle(), at[1].GetSingle(), at[2].GetSingle()), s.GetProperty("facing").GetSingle(),
                    [.. s.GetProperty("variants").EnumerateArray().Select(Row)]);
            }).ToList();
            if (spawns.Count > 0)
            {
                fields[field.GetProperty("field").GetString() ?? ""] = spawns;
            }
        }
        return new(fields);
    }

    private static (int, int)? Range(IEnumerable<int> values)
    {
        var all = values.ToList();
        return all.Count == 0 ? null : (all.Min(), all.Max());
    }
}
