using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace Metaphor.ScriptTable;

/// <summary>Trims a scene card gpu-fleet exported (ADR 0027) to what the mod ships (#2493): the fields the mod reads,
/// with the schema and each entry's id so a description can be traced back; <c>room</c>, a scene's silent opening (#2495), only on a
/// summary. A pipeline field is dropped, and
/// <c>full</c> stays only where there is no <c>brief</c>. An entry of a type the mod doesn't play is left out. Text, times and importance pass unchanged.</summary>
public static class SceneCardImport
{
    /// <summary>The export schema this reads.</summary>
    public const string Schema = "scene-card-v2";

    private static readonly string[] CardFields = ["schema", "scene", "kind"];
    private static readonly string[] EntryFields = ["id", "type", "seq", "label", "occurrence", "at", "importance"];

    // What the mod plays, by the card's kind (ADR 0027); it would load any other type and never say it.
    private static readonly Dictionary<string, string[]> Played = new(StringComparer.Ordinal)
    {
        ["evt"] = ["orientation", "box"],
        ["movie"] = ["card", "cue", "recap"],
    };

    private static readonly JsonWriterOptions Format = new()
    {
        Indented = true,
        NewLine = "\n",
        // Apostrophes as written, so a correction reads as one in a diff. The file is never put in a web page.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>The trimmed card, ending in a newline; each entry left out, its id and type, goes to
    /// <paramref name="leftOut"/>. Throws a <see cref="FormatException"/>, naming the field but
    /// never its text, when <paramref name="json"/> isn't a card of <paramref name="folderScene"/>, or an entry
    /// lacks what the mod needs to play it.</summary>
    public static string Trim(string json, string folderScene, Action<string> leftOut)
    {
        ArgumentNullException.ThrowIfNull(json);
        ArgumentNullException.ThrowIfNull(leftOut);
        using var document = Parse(json);
        var root = document.RootElement;
        Require(root.ValueKind == JsonValueKind.Object, "it isn't a JSON object");
        Require(Text(root, "schema") == Schema, $"its schema isn't {Schema}");
        Require(Text(root, "scene") == folderScene, "its scene isn't its folder's name");
        Require(Played.TryGetValue(Text(root, "kind") ?? "", out var played), "its kind isn't evt or movie");
        Require(root.TryGetProperty("entries", out var entries) && entries.ValueKind == JsonValueKind.Array &&
            entries.GetArrayLength() > 0, "it has no entries");

        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer, Format))
        {
            writer.WriteStartObject();
            Copy(root, CardFields, writer);
            writer.WriteStartArray("entries");
            var number = 0;
            var kept = 0;
            foreach (var entry in entries.EnumerateArray())
            {
                number++;
                Require(entry.ValueKind == JsonValueKind.Object, $"entry {number} isn't an object");
                Require(Text(entry, "id") is not null, $"entry {number} has no id");
                var type = Text(entry, "type");
                Require(type is not null, $"entry {number} has no type");
                if (!played!.Contains(type))
                {
                    leftOut($"{Text(entry, "id")} ({type})");
                    continue;
                }
                kept++;
                Require(type != "box" || Text(entry, "label") is not null, $"entry {number} is a box with no label");
                Require(type != "cue" || (entry.TryGetProperty("at", out var at) && at.ValueKind == JsonValueKind.Number &&
                    at.GetDouble() >= 0), $"entry {number} is a cue with no time");
                var text = Text(entry, "brief") is not null ? "brief" : "full";
                Require(Text(entry, text) is not null, $"entry {number} has no brief or full text");
                writer.WriteStartObject();
                Copy(entry, type == "orientation" ? [.. EntryFields, "room", text] : [.. EntryFields, text], writer);
                writer.WriteEndObject();
            }
            Require(kept > 0, "it has no entry the mod plays");
            writer.WriteEndArray();
            writer.WriteEndObject();
        }
        return Encoding.UTF8.GetString(buffer.ToArray()) + "\n";
    }

    private static JsonDocument Parse(string json)
    {
        try
        {
            return JsonDocument.Parse(json);
        }
        catch (JsonException)
        {
            // The parser's own message can quote the file.
            throw new FormatException("it isn't JSON");
        }
    }

    // A number is copied as it is written, so 112.033 never becomes another double's text.
    private static void Copy(JsonElement from, IEnumerable<string> names, Utf8JsonWriter writer)
    {
        foreach (var name in names)
        {
            if (from.TryGetProperty(name, out var value) && value.ValueKind != JsonValueKind.Null)
            {
                writer.WritePropertyName(name);
                value.WriteTo(writer);
            }
        }
    }

    private static void Require(bool holds, string problem)
    {
        if (!holds)
        {
            throw new FormatException(problem);
        }
    }

    private static string? Text(JsonElement item, string name) =>
        item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String &&
        !string.IsNullOrWhiteSpace(value.GetString()) ? value.GetString() : null;
}
