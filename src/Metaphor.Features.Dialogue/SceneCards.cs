using System.Text.Json;

namespace Metaphor.Features.Dialogue;

/// <summary>Whether a scene plays in the engine or as a 2D movie.</summary>
public enum SceneKind
{
    /// <summary>An in-engine scene (<c>"evt"</c>): a summary, then box descriptions.</summary>
    Event,

    /// <summary>A 2D movie (<c>"movie"</c>): a card before it and a recap after.</summary>
    Movie,
}

/// <summary>One description of a scene card: its type (<c>orientation</c>, <c>box</c>, <c>card</c>, <c>recap</c>, or
/// another the mod doesn't play yet), its text as stored (tags and all), and, for a box, the label of the line it is
/// anchored to and which showing of that label (1 for the first). A movie's <c>cue</c> has <see cref="At"/>, its time
/// in seconds from the movie's start (#1018), and may be a <see cref="Detail"/>, read only on the details key (#2489).
/// <see cref="Id"/> is the card's own id for the entry, null when it has none; <see cref="Room"/>, on a summary, is how
/// many seconds of the scene's opening have no voice (#2495), null when the card doesn't say.</summary>
public sealed record SceneEntry(
    string Type, string Text, string? Label = null, int Occurrence = 1, double? At = null, bool Detail = false,
    string? Id = null, double? Room = null);

/// <summary>A scene's descriptions (#1563, ADR 0027), in play order.</summary>
public sealed record SceneCard(string Scene, SceneKind Kind, IReadOnlyList<SceneEntry> Entries)
{
    /// <summary>The scene summary, said once at the scene's start; null when none.</summary>
    public SceneEntry? Orientation => First("orientation");

    /// <summary>A movie's card, said before it plays; null when none.</summary>
    public SceneEntry? Card => First("card");

    /// <summary>A movie's recap, read on the details key after it; null when none.</summary>
    public SceneEntry? Recap => First("recap");

    /// <summary>A movie's cues (#1018): its <c>cue</c> entries that have a time, earliest first; none for an in-engine
    /// scene.</summary>
    public IReadOnlyList<SceneEntry> Cues =>
        Kind == SceneKind.Movie
            ? [.. Entries.Where(entry => entry.Type == "cue" && entry.At is not null).OrderBy(entry => entry.At)]
            : [];

    /// <summary>The box description that starts at the <paramref name="occurrence"/>th showing of the line labelled
    /// <paramref name="label"/>, or null.</summary>
    public SceneEntry? Box(string label, int occurrence) =>
        Entries.FirstOrDefault(entry => entry.Type == "box" && entry.Occurrence == occurrence &&
            string.Equals(entry.Label, SceneCards.Plain(label), StringComparison.Ordinal));

    private SceneEntry? First(string type) => Entries.FirstOrDefault(entry => entry.Type == type);
}

/// <summary>Reads the scene cards gpu-fleet exports (<c>scene-card.json</c>, schema <c>scene-card-v2</c>), one per
/// scene, from <c>data/scene-cards/&lt;scene&gt;/scene-card.json</c> under the mod's folder: the layout gpu-fleet
/// writes, so a scene's folder copies over as it is. Only the fields the mod plays are read, and a missing one is
/// tolerated: a card without <c>scene</c> takes its folder's name, without <c>kind</c> is in-engine unless it has a
/// <c>card</c> entry, and an entry without text is left out; <c>seq</c> orders the entries, file order when absent. A
/// <c>cue</c> entry's <c>at</c> is its time in the movie, in seconds (#1018); a cue without one is never played.
/// Its <c>importance</c> is <c>detail</c> for a cue that doesn't pause the movie; anything else, or none, counts as
/// <c>essential</c> (#2489), so an older card loses nothing. An entry's <c>id</c> names it in a flag (#2494), and a
/// summary's <c>room</c> is its scene's silent opening in seconds (#2495).
/// A file that isn't JSON is left out and said to <c>problem</c>. The shape is in ADR 0027.</summary>
public static class SceneCards
{
    /// <summary>Each scene's file name in its folder.</summary>
    public const string FileName = "scene-card.json";

    /// <summary>Every card under <paramref name="folder"/>, by scene; none when the folder is missing.</summary>
    public static IReadOnlyDictionary<string, SceneCard> Load(string folder, Action<string> problem)
    {
        return new SceneCardFiles(folder, problem).Cards;
    }

    /// <summary>The card in <paramref name="json"/>, named <paramref name="folderScene"/> when it names no scene; null
    /// when it isn't an object. Throws a <see cref="JsonException"/> when it isn't JSON.</summary>
    public static SceneCard? Parse(string json, string folderScene)
    {
        ArgumentNullException.ThrowIfNull(json);
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            return null;
        }
        var scene = Text(root, "scene") ?? folderScene;
        var entries = new List<(int Seq, int Order, SceneEntry Entry)>();
        if (root.TryGetProperty("entries", out var list) && list.ValueKind == JsonValueKind.Array)
        {
            var order = 0;
            foreach (var item in list.EnumerateArray())
            {
                order++;
                if (item.ValueKind == JsonValueKind.Object && Entry(item) is { } entry)
                {
                    var seq = item.TryGetProperty("seq", out var s) && s.TryGetInt32(out var n) ? n : int.MaxValue;
                    entries.Add((seq, order, entry));
                }
            }
        }
        var sorted = entries.OrderBy(e => e.Seq).ThenBy(e => e.Order).Select(e => e.Entry).ToList();
        var kind = Text(root, "kind") switch
        {
            "movie" => SceneKind.Movie,
            "evt" => SceneKind.Event,
            _ => sorted.Any(entry => entry.Type == "card") ? SceneKind.Movie : SceneKind.Event,
        };
        return new SceneCard(scene, kind, sorted);
    }

    /// <summary>A line label as the cards hold it, without the leading <c>@</c> a message file writes.</summary>
    public static string Plain(string label)
    {
        ArgumentNullException.ThrowIfNull(label);
        return label.TrimStart('@');
    }

    // The brief text is said; the full one only when there is no brief.
    private static SceneEntry? Entry(JsonElement item)
    {
        var type = Text(item, "type");
        var text = Text(item, "brief") ?? Text(item, "full");
        if (type is null || text is null)
        {
            return null;
        }
        var label = Text(item, "label") is { } l ? Plain(l) : null;
        var occurrence = item.TryGetProperty("occurrence", out var o) && o.TryGetInt32(out var n) && n > 0 ? n : 1;
        return new SceneEntry(type, text, label, occurrence, Seconds(item, "at"), Text(item, "importance") == "detail", Text(item, "id"),
            Seconds(item, "room"));
    }

    // A cue's time (#1018) or a summary's room: a finite, non-negative number of seconds; anything else is none.
    private static double? Seconds(JsonElement item, string name) =>
        item.TryGetProperty(name, out var at) && at.ValueKind == JsonValueKind.Number && at.TryGetDouble(out var s) &&
        double.IsFinite(s) && s >= 0
            ? s
            : null;

    private static string? Text(JsonElement item, string name) =>
        item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String &&
        !string.IsNullOrWhiteSpace(value.GetString())
            ? value.GetString()
            : null;
}
