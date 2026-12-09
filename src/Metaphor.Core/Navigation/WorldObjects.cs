using System.Numerics;
using System.Text.Json;

namespace Metaphor.Core.Navigation;

/// <summary>A placed object of the world model (#1869): its kind (<c>npc</c>, <c>enemy</c>, <c>chest</c>,
/// <c>gather</c>, <c>examine</c>, <c>trigger</c> or <c>unknown</c>), its layout name and where it stands.</summary>
public readonly record struct WorldObject(string Kind, string Name, Vector3 At);

/// <summary>A released field's placed objects, from the world model's format 2 files that <see cref="FieldLinks"/>
/// embeds (<c>data/fields/maps/</c>, game build 548ddc95, Steam build 18330018;
/// docs/findings/world-model-objects-static.md). Read on the first call, apart from <see cref="FieldLinks"/>, so a
/// player's run that never asks reads none of it.</summary>
public sealed class WorldObjects
{
    private static readonly Lazy<IReadOnlyList<WorldObjects>> Shipped = new(() =>
    {
        var assembly = typeof(WorldObjects).Assembly;
        var fields = new List<WorldObjects>();
        foreach (var resource in assembly.GetManifestResourceNames()
            .Where(n => n.StartsWith(FieldLinks.ResourcePrefix, StringComparison.Ordinal)).Order(StringComparer.Ordinal))
        {
            using var stream = assembly.GetManifestResourceStream(resource);
            if (stream is not null)
            {
                fields.AddRange(Parse(stream));
            }
        }
        return fields;
    });

    private WorldObjects(string field, IReadOnlyList<int> maps, IReadOnlyList<WorldObject> objects)
    {
        Field = field;
        Maps = maps;
        Objects = objects;
    }

    /// <summary>The field's file name, <c>f_0150_002</c>.</summary>
    public string Field { get; }

    /// <summary>The map ids that load the field.</summary>
    public IReadOnlyList<int> Maps { get; }

    /// <summary>Its placed objects; an entry without a kind, a name or three finite numbers is left out.</summary>
    public IReadOnlyList<WorldObject> Objects { get; }

    /// <summary>The shipped objects of the field map <paramref name="map"/> loads, or null for a map no released field
    /// covers.</summary>
    public static WorldObjects? ForMap(int map) => Shipped.Value.FirstOrDefault(f => f.Maps.Contains(map));

    /// <summary>Each field of a world model file.</summary>
    public static IReadOnlyList<WorldObjects> Parse(Stream json)
    {
        ArgumentNullException.ThrowIfNull(json);
        using var document = JsonDocument.Parse(json);
        var fields = new List<WorldObjects>();
        if (!document.RootElement.TryGetProperty("fields", out var list) || list.ValueKind != JsonValueKind.Array)
        {
            return fields;
        }
        foreach (var field in list.EnumerateArray())
        {
            if (field.ValueKind != JsonValueKind.Object || Text(field, "field") is not { } name)
            {
                continue;
            }
            var maps = field.TryGetProperty("maps", out var m) && m.ValueKind == JsonValueKind.Array
                ? m.EnumerateArray().Where(v => v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out _))
                    .Select(v => v.GetInt32()).ToList()
                : [];
            var objects = new List<WorldObject>();
            if (field.TryGetProperty("objects", out var rows) && rows.ValueKind == JsonValueKind.Array)
            {
                foreach (var row in rows.EnumerateArray())
                {
                    if (row.ValueKind == JsonValueKind.Object && Text(row, "kind") is { } kind &&
                        Text(row, "name") is { } objectName && At(row) is { } at)
                    {
                        objects.Add(new(kind, objectName, at));
                    }
                }
            }
            fields.Add(new(name, maps, objects));
        }
        return fields;
    }

    private static string? Text(JsonElement row, string property) =>
        row.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static Vector3? At(JsonElement row)
    {
        if (!row.TryGetProperty("at", out var at) || at.ValueKind != JsonValueKind.Array || at.GetArrayLength() != 3 ||
            at.EnumerateArray().Any(v => v.ValueKind != JsonValueKind.Number))
        {
            return null;
        }
        var v = new Vector3(at[0].GetSingle(), at[1].GetSingle(), at[2].GetSingle());
        return float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z) ? v : null;
    }
}
