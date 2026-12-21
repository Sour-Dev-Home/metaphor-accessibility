using System.Text.Json;

namespace Metaphor.WalkView;

/// <summary>Something drawn on a map: <paramref name="Layer"/> says which list it is from (<c>thing</c>, <c>marker</c>,
/// <c>arrival</c>, <c>way</c>, <c>object</c>, <c>mechanism</c>), <paramref name="Kind"/> what it is, and
/// <paramref name="Name"/> what to call it (null when it has none). <paramref name="ToX"/> and <paramref name="ToZ"/> are
/// where it leads or lands.</summary>
public sealed record Mark(string Layer, string Kind, string? Name, float X, float Z, float? ToX = null, float? ToZ = null);

/// <summary>What <c>data/fields</c> places on each map (#2401): the maps' markers, arrivals, ways on, objects, and
/// <c>mechanisms.json</c>'s lifts, jumps, drops, locks and switches, by map id. The files' formats are those of
/// <c>tools/Metaphor.FieldGeometry</c> (docs/findings/world-model-static.md, dungeon-mechanisms-static.md, game build
/// 548ddc95); a field with several maps puts its marks on each.</summary>
public sealed class MapOverlay
{
    // The object kinds worth a mark: the others (enemies, props) crowd the page.
    private static readonly HashSet<string> ObjectKinds = ["npc", "examine", "chest", "gather", "gimmick", "trigger"];

    private readonly Dictionary<int, List<Mark>> byMap = [];

    /// <summary>An overlay with nothing on it.</summary>
    public static MapOverlay Empty { get; } = new();

    /// <summary>The marks on map <paramref name="map"/>.</summary>
    public IReadOnlyList<Mark> On(int map) => byMap.TryGetValue(map, out var marks) ? marks : [];

    /// <summary>Reads <paramref name="folder"/> (<c>data/fields</c>): its <c>maps/f_*.json</c> and
    /// <c>mechanisms.json</c>; either may be missing.</summary>
    public static MapOverlay Load(string folder)
    {
        ArgumentNullException.ThrowIfNull(folder);
        var overlay = new MapOverlay();
        foreach (var file in Directory.Exists(Path.Combine(folder, "maps")) ? Directory.GetFiles(Path.Combine(folder, "maps"), "f_*.json") : [])
        {
            overlay.Read(file, Maps);
        }
        overlay.Read(Path.Combine(folder, "mechanisms.json"), Mechanisms);
        return overlay;
    }

    private static void Maps(JsonElement field, Action<Mark> add)
    {
        foreach (var marker in Items(field, "markers"))
        {
            add(new("marker", $"kind {Int(marker, "kind")}", $"marker {Int(marker, "index")}", Num(marker, "x"), Num(marker, "z")));
        }
        foreach (var arrival in Items(field, "arrivals"))
        {
            var (x, z) = At(arrival, "at");
            add(new("arrival", "arrival", $"arrival {Int(arrival, "index")}", x, z));
        }
        foreach (var kind in new[] { "volumes", "doors" })
        {
            foreach (var way in Items(field, kind))
            {
                var (x, z) = At(way, "at");
                var to = way.TryGetProperty("to", out var target) && target.ValueKind == JsonValueKind.Object ? target : (JsonElement?)null;
                var (toX, toZ) = to is { } t ? At(t, "at") : (float.NaN, float.NaN);
                if (kind == "doors" || to is not null)
                {
                    add(new("way", kind == "doors" ? "door" : "way on", Str(way, "name"), x, z,
                        float.IsNaN(toX) ? null : toX, float.IsNaN(toZ) ? null : toZ));
                }
            }
        }
        foreach (var item in Items(field, "objects").Where(item => ObjectKinds.Contains(Str(item, "kind") ?? "")))
        {
            var (x, z) = At(item, "at");
            add(new("object", Str(item, "kind") ?? "object", Str(item, "name"), x, z));
        }
    }

    private static void Mechanisms(JsonElement field, Action<Mark> add)
    {
        foreach (var mechanism in Items(field, "mechanisms"))
        {
            var (x, z) = At(mechanism, "at");
            var (toX, toZ) = At(mechanism, "land");
            add(new("mechanism", Str(mechanism, "kind") ?? "mechanism", Str(mechanism, "name"), x, z,
                float.IsNaN(toX) ? null : toX, float.IsNaN(toZ) ? null : toZ));
        }
    }

    // Reads a file of "fields" and hands each field's marks to the mapper, on each of its maps.
    private void Read(string file, Action<JsonElement, Action<Mark>> mapper)
    {
        if (!File.Exists(file))
        {
            return;
        }
        using var json = JsonDocument.Parse(File.ReadAllText(file));
        foreach (var field in Items(json.RootElement, "fields"))
        {
            var maps = Items(field, "maps").Where(map => map.ValueKind == JsonValueKind.Number).Select(map => map.GetInt32()).ToList();
            mapper(field, mark => Add(maps, mark));
        }
    }

    // Puts a mark that has a place on each of the maps.
    private void Add(List<int> maps, Mark mark)
    {
        if (float.IsNaN(mark.X) || float.IsNaN(mark.Z))
        {
            return;
        }
        foreach (var map in maps)
        {
            if (!byMap.TryGetValue(map, out var marks))
            {
                byMap[map] = marks = [];
            }
            marks.Add(mark);
        }
    }

    private static List<JsonElement> Items(JsonElement parent, string name) =>
        parent.ValueKind == JsonValueKind.Object && parent.TryGetProperty(name, out var list) && list.ValueKind == JsonValueKind.Array
            ? [.. list.EnumerateArray()] : [];

    private static string? Str(JsonElement item, string name) =>
        item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static float Num(JsonElement item, string name) =>
        item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetSingle() : float.NaN;

    private static int Int(JsonElement item, string name) => (int)Num(item, name);

    // A position's ground coordinates: the first and third of [x, y, z]; NaN when there is none.
    private static (float X, float Z) At(JsonElement item, string name) =>
        item.TryGetProperty(name, out var at) && at.ValueKind == JsonValueKind.Array && at.GetArrayLength() == 3
            ? (at[0].GetSingle(), at[2].GetSingle()) : (float.NaN, float.NaN);
}
