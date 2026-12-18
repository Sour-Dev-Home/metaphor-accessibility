using System.Globalization;
using System.Text.Json;

namespace Metaphor.Features.Field;

/// <summary>The doors and exits the player has gone through (#2169), for the area overview: kept per install, per map
/// id, in <see cref="FileName"/> in the mod's config folder beside the map bookmarks, each as the door's ground position
/// only (numbers, nothing personal). The mod can't tell one save from another (no read of the save slot exists), so a
/// new game starts with the doors of the last one visited. The file is
/// <c>{"maps": {"&lt;map id&gt;": [{"x": 0, "z": 0}]}}</c>; a file of any other shape is left unread, kept as
/// <c>visited-exits.json.bad</c> on the first save, and the store starts empty. Safe to call from any thread.</summary>
public sealed class VisitedExits
{
    /// <summary>The file's name in the config folder.</summary>
    public const string FileName = "visited-exits.json";

    /// <summary>The most doors one map keeps, far above the 8 doors the dungeon of capture session 6 held
    /// (docs/raw-sources/field-nearby-session6-2026-11-17.md).</summary>
    public const int MaxPerMap = 200;

    /// <summary>The largest file read, in bytes.</summary>
    public const int MaxSize = 512 * 1024;

    /// <summary>How near, in game units, a door must stand to a kept spot to be that door: the door destinations'
    /// match (<see cref="DoorDestinationsGate.Within"/>), as a door never moves.</summary>
    public const float Within = DoorDestinationsGate.Within;

    private const string What = "visited exits";

    private readonly Lock gate = new();
    private readonly Dictionary<int, List<(float X, float Z)>> maps = [];
    private readonly Action<string> save;
    private Func<Task> saved = () => Task.CompletedTask;

    /// <summary>A store holding what <paramref name="text"/> holds (none when null) that hands its whole file to
    /// <paramref name="save"/> after each change; <paramref name="problem"/> hears why a file was left unread.</summary>
    public VisitedExits(string? text, Action<string> save, Action<string>? problem = null)
    {
        ArgumentNullException.ThrowIfNull(save);
        this.save = save;
        if (text is not null && !Read(text))
        {
            maps.Clear();
            LeftUnread = true;
            problem?.Invoke(What + ": the file isn't a visited exits file, so it was left unread");
        }
    }

    /// <summary>The store in <paramref name="folder"/>'s <see cref="FileName"/>, read once now and written off the
    /// caller's thread after each change; with no folder, a store kept for this session only.</summary>
    public static VisitedExits Load(string? folder, Action<string> problem)
    {
        ArgumentNullException.ThrowIfNull(problem);
        if (folder is null)
        {
            return new VisitedExits(null, _ => { });
        }
        var path = Path.Combine(folder, FileName);
        var (text, unreadable) = ConfigFile.Read(path, MaxSize, What, problem);
        VisitedExits? store = null;
        var writer = ConfigFile.Writer(path, What, () => unreadable || store!.LeftUnread, problem);
        store = new VisitedExits(text, writer.Save, problem) { saved = writer.WhenIdle };
        return store;
    }

    /// <summary>True when the file this store was made from existed but couldn't be read.</summary>
    public bool LeftUnread { get; private set; }

    /// <summary>A task that completes once every save made so far has reached the disk.</summary>
    public Task WhenSaved() => saved();

    /// <summary>Whether the door at (<paramref name="x"/>, <paramref name="z"/>) on map <paramref name="map"/> has been
    /// gone through.</summary>
    public bool Visited(int map, float x, float z)
    {
        lock (gate)
        {
            return maps.TryGetValue(map, out var spots) && spots.Any(spot => Near(spot, x, z));
        }
    }

    /// <summary>Keeps the door at (<paramref name="x"/>, <paramref name="z"/>) on map <paramref name="map"/> as gone
    /// through and saves the file; false when it already was, or the map holds <see cref="MaxPerMap"/>.</summary>
    public bool Mark(int map, float x, float z)
    {
        string json;
        lock (gate)
        {
            if (!maps.TryGetValue(map, out var spots))
            {
                spots = [];
                maps[map] = spots;
            }
            if (spots.Count >= MaxPerMap || spots.Any(spot => Near(spot, x, z)))
            {
                return false;
            }
            spots.Add((x, z));
            json = Json();
        }
        save(json);
        return true;
    }

    private static bool Near((float X, float Z) spot, float x, float z) =>
        Math.Abs(spot.X - x) <= Within && Math.Abs(spot.Z - z) <= Within;

    private string Json()
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject();
            writer.WriteStartObject("maps");
            foreach (var (map, spots) in maps.Where(pair => pair.Value.Count > 0).OrderBy(pair => pair.Key))
            {
                writer.WriteStartArray(map.ToString(CultureInfo.InvariantCulture));
                foreach (var (x, z) in spots)
                {
                    writer.WriteStartObject();
                    writer.WriteNumber("x", x);
                    writer.WriteNumber("z", z);
                    writer.WriteEndObject();
                }
                writer.WriteEndArray();
            }
            writer.WriteEndObject();
            writer.WriteEndObject();
        }
        return System.Text.Encoding.UTF8.GetString(stream.ToArray());
    }

    // The file's spots into maps: false when it isn't of the shape above.
    private bool Read(string text)
    {
        if (text.Length > MaxSize)
        {
            return false;
        }
        try
        {
            using var document = JsonDocument.Parse(text);
            if (document.RootElement.ValueKind != JsonValueKind.Object ||
                !document.RootElement.TryGetProperty("maps", out var all) || all.ValueKind != JsonValueKind.Object)
            {
                return false;
            }
            foreach (var entry in all.EnumerateObject())
            {
                if (!int.TryParse(entry.Name, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var map) ||
                    entry.Value.ValueKind != JsonValueKind.Array)
                {
                    return false;
                }
                var spots = new List<(float X, float Z)>();
                foreach (var item in entry.Value.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.Object || !Number(item, "x", out var x) ||
                        !Number(item, "z", out var z) || spots.Count >= MaxPerMap)
                    {
                        return false;
                    }
                    spots.Add(((float)x, (float)z));
                }
                maps[map] = spots;
            }
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static bool Number(JsonElement item, string name, out double value)
    {
        value = 0;
        return item.TryGetProperty(name, out var field) && field.ValueKind == JsonValueKind.Number &&
            field.TryGetDouble(out value) && double.IsFinite(value);
    }
}
