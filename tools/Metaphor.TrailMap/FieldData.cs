using System.Globalization;
using System.Text.Json;

namespace Metaphor.TrailMap;

/// <summary>One thing a field's static data places (#1619): its kind as the mod's <c>area</c> line names it
/// (<c>door</c>, <c>chest</c>, ...), its id when it has one and its spot when it has one.</summary>
public sealed record FieldThing(string Kind, string? Id, double[]? At);

/// <summary>What <c>data/fields/*.json</c> holds per map (#1619): the fields that use it and the things they place.
/// Each file is a <c>fields</c> list whose entries name their <c>maps</c>; a list of things is read by its name
/// (<see cref="Kinds"/>), each with an <c>id</c> and an <c>at</c> or <c>position</c> of three numbers when it has them.
/// Lists of other names (areas, gaps, volumes, arrivals) aren't things the mod reads as units, so they're left out.
/// </summary>
public sealed class FieldData
{
    /// <summary>The kind each list name holds, as the <c>area</c> line's keys.</summary>
    public static readonly IReadOnlyDictionary<string, string> Kinds = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["doors"] = "door",
        ["chests"] = "chest",
        ["items"] = "pickup",
        ["pickups"] = "pickup",
        ["objects"] = "examinable",
        ["examinables"] = "examinable",
        ["npcs"] = "person",
        ["people"] = "person",
        ["enemies"] = "enemy",
    };

    private readonly Dictionary<int, List<string>> fields = [];
    private readonly Dictionary<int, List<FieldThing>> things = [];
    private readonly Dictionary<int, HashSet<string>> listed = [];

    /// <summary>The maps any file names.</summary>
    public IReadOnlyCollection<int> Maps => fields.Keys;

    /// <summary>The fields that use <paramref name="map"/>.</summary>
    public IReadOnlyList<string> FieldsOf(int map) => fields.TryGetValue(map, out var names) ? names : [];

    /// <summary>The things of <paramref name="kind"/> placed on <paramref name="map"/>, or null when no file lists that
    /// kind for it.</summary>
    public IReadOnlyList<FieldThing>? Things(int map, string kind) =>
        listed.TryGetValue(map, out var kinds) && kinds.Contains(kind)
            ? [.. things[map].Where(thing => thing.Kind == kind)]
            : null;

    /// <summary>The data of every <c>*.json</c> in <paramref name="folder"/> and its subfolders (the world model's
    /// <c>maps/</c>, #1869); none when it doesn't exist.</summary>
    public static FieldData Load(string folder)
    {
        ArgumentNullException.ThrowIfNull(folder);
        var data = new FieldData();
        if (Directory.Exists(folder))
        {
            foreach (var file in Directory.EnumerateFiles(folder, "*.json", SearchOption.AllDirectories)
                .Order(StringComparer.Ordinal))
            {
                data.Add(File.ReadAllText(file));
            }
        }
        return data;
    }

    /// <summary>Adds one file's text.</summary>
    public void Add(string json)
    {
        using var document = JsonDocument.Parse(json);
        if (!document.RootElement.TryGetProperty("fields", out var entries) || entries.ValueKind != JsonValueKind.Array)
        {
            return;
        }
        foreach (var entry in entries.EnumerateArray())
        {
            if (!entry.TryGetProperty("maps", out var maps) || maps.ValueKind != JsonValueKind.Array)
            {
                continue;
            }
            var name = entry.TryGetProperty("field", out var field) && field.ValueKind == JsonValueKind.String
                ? field.GetString()! : "";
            foreach (var mapValue in maps.EnumerateArray())
            {
                if (mapValue.ValueKind == JsonValueKind.Number && mapValue.TryGetInt32(out var map))
                {
                    AddMap(map, name, entry);
                }
            }
        }
    }

    private void AddMap(int map, string name, JsonElement entry)
    {
        var names = Get(fields, map);
        if (name.Length > 0 && !names.Contains(name))
        {
            names.Add(name);
        }
        var placed = Get(things, map);
        if (!listed.TryGetValue(map, out var kinds))
        {
            listed[map] = kinds = new HashSet<string>(StringComparer.Ordinal);
        }
        foreach (var list in entry.EnumerateObject())
        {
            if (!Kinds.TryGetValue(list.Name, out var kind) || list.Value.ValueKind != JsonValueKind.Array)
            {
                continue;
            }
            kinds.Add(kind);
            foreach (var thing in list.Value.EnumerateArray())
            {
                placed.Add(new FieldThing(kind, Id(thing), Spot(thing, "at") ?? Spot(thing, "position")));
            }
        }
    }

    private static List<T> Get<T>(Dictionary<int, List<T>> by, int map)
    {
        if (!by.TryGetValue(map, out var list))
        {
            by[map] = list = [];
        }
        return list;
    }

    private static string? Id(JsonElement thing) =>
        thing.ValueKind == JsonValueKind.Object && thing.TryGetProperty("id", out var id)
            ? id.ValueKind switch
            {
                JsonValueKind.Number => id.GetRawText(),
                JsonValueKind.String => id.GetString(),
                _ => null,
            }
            : null;

    private static double[]? Spot(JsonElement thing, string name)
    {
        if (thing.ValueKind != JsonValueKind.Object || !thing.TryGetProperty(name, out var spot) ||
            spot.ValueKind != JsonValueKind.Array || spot.GetArrayLength() != 3 ||
            spot.EnumerateArray().Any(axis => axis.ValueKind != JsonValueKind.Number))
        {
            return null;
        }
        return [.. spot.EnumerateArray().Select(axis => axis.GetDouble())];
    }

    /// <summary>The cue ids in the first column of the BGM cue tool's <c>bgm-cues.csv</c> (PR #1628).</summary>
    public static IReadOnlySet<string> CueIds(IEnumerable<string> csv)
    {
        ArgumentNullException.ThrowIfNull(csv);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in csv)
        {
            var first = row.Split(',', 2)[0].Trim();
            if (int.TryParse(first, NumberStyles.Integer, CultureInfo.InvariantCulture, out var id))
            {
                ids.Add(id.ToString(CultureInfo.InvariantCulture));
            }
        }
        return ids;
    }
}
