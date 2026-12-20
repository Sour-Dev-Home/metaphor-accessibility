using System.Text.Json;

namespace Metaphor.Features.Field;

/// <summary>The areas whose description the player has heard on arrival (#1037), so each is described once: kept per
/// install, by map id, in <see cref="FileName"/> in the mod's config folder beside the doors gone through (<see
/// cref="VisitedExits"/>), as numbers only. As there, the mod can't tell one save from another, so a new game starts
/// with the areas of the last one. The file is <c>{"maps": [7, 8]}</c>; a file of any other shape is left unread, kept
/// as <c>visited-areas.json.bad</c> on the first save, and the store starts empty. Safe to call from any
/// thread.</summary>
public sealed class VisitedAreas
{
    /// <summary>The file's name in the config folder.</summary>
    public const string FileName = "visited-areas.json";

    /// <summary>The most areas kept, far above the game's maps: the area descriptions name a few hundred.</summary>
    public const int MaxAreas = 5000;

    /// <summary>The largest file read, in bytes.</summary>
    public const int MaxSize = 256 * 1024;

    private const string What = "visited areas";

    private readonly Lock gate = new();
    private readonly HashSet<int> maps = [];
    private readonly Action<string> save;
    private Func<Task> saved = () => Task.CompletedTask;

    /// <summary>A store holding what <paramref name="text"/> holds (none when null) that hands its whole file to
    /// <paramref name="save"/> after each change; <paramref name="problem"/> hears why a file was left unread.</summary>
    public VisitedAreas(string? text, Action<string> save, Action<string>? problem = null)
    {
        ArgumentNullException.ThrowIfNull(save);
        this.save = save;
        if (text is not null && !Read(text))
        {
            maps.Clear();
            LeftUnread = true;
            problem?.Invoke(What + ": the file isn't a visited areas file, so it was left unread");
        }
    }

    /// <summary>The store in <paramref name="folder"/>'s <see cref="FileName"/>, read once now and written off the
    /// caller's thread after each change; with no folder, a store kept for this session only.</summary>
    public static VisitedAreas Load(string? folder, Action<string> problem)
    {
        ArgumentNullException.ThrowIfNull(problem);
        if (folder is null)
        {
            return new VisitedAreas(null, _ => { });
        }
        var path = Path.Combine(folder, FileName);
        var (text, unreadable) = ConfigFile.Read(path, MaxSize, What, problem);
        VisitedAreas? store = null;
        var writer = ConfigFile.Writer(path, What, () => unreadable || store!.LeftUnread, problem);
        store = new VisitedAreas(text, writer.Save, problem) { saved = writer.WhenIdle };
        return store;
    }

    /// <summary>True when the file this store was made from existed but couldn't be read.</summary>
    public bool LeftUnread { get; private set; }

    /// <summary>A task that completes once every save made so far has reached the disk.</summary>
    public Task WhenSaved() => saved();

    /// <summary>Whether the player has arrived in map <paramref name="map"/> before.</summary>
    public bool Visited(int map)
    {
        lock (gate)
        {
            return maps.Contains(map);
        }
    }

    /// <summary>Keeps map <paramref name="map"/> as visited and saves the file; false when it already was, or the store
    /// holds <see cref="MaxAreas"/>.</summary>
    public bool Mark(int map)
    {
        string json;
        lock (gate)
        {
            if (maps.Count >= MaxAreas || !maps.Add(map))
            {
                return false;
            }
            json = JsonSerializer.Serialize(new Dictionary<string, int[]> { ["maps"] = [.. maps.Order()] });
        }
        save(json);
        return true;
    }

    // The file's maps: false when it isn't of the shape above.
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
                !document.RootElement.TryGetProperty("maps", out var all) || all.ValueKind != JsonValueKind.Array)
            {
                return false;
            }
            foreach (var item in all.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Number || !item.TryGetInt32(out var map) || maps.Count >= MaxAreas)
                {
                    return false;
                }
                maps.Add(map);
            }
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
