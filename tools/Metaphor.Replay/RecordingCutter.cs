using System.Buffers;
using System.Reflection;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using Metaphor.Core.Recording;

namespace Metaphor.Replay;

/// <summary>Cuts a raw recording (#1872, ADR 0035) down to a committable fixture: numbers, ids and positions, and no
/// game text. Every string is kept only when it is an id (a label such as <c>MES_npc_000</c>, a hex hash,
/// or a path with no spaces such as <c>event/e100.msg</c>) and not under a text key such as <c>Speaker</c>, and dropped
/// otherwise, object keys included; a spoken line
/// keeps its word count; the settings text is dropped. An entry's name is kept: the recorder's callers name entries with
/// the mod's own constants (<c>BattleUnits.Hp</c>, <c>Shown</c>, <c>Pad</c>), never game text. A fixture is plain JSON
/// lines, the same entries as a recording.</summary>
public static partial class RecordingCutter
{
    /// <summary>A fixture's first line names it as cut.</summary>
    public const string Format = "metaphor-recording-cut";

    /// <summary>What a dropped string becomes.</summary>
    public const string Dropped = "?";

    // Keys whose values are text the game shows, such as a backlog row's speaker or a unit's name: an id-shaped string
    // under one (a typed name such as "Will_1") is dropped all the same.
    private static readonly HashSet<string> TextKeys = new(StringComparer.Ordinal)
    {
        "Speaker", "Text", "Name", "Names", "Raw", "Source", "Title", "Description", "Body", "Line", "Prompt", "Choices",
        "Options",
    };

    private static readonly JsonWriterOptions Writing = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    // The names of the mod's own types' members, which are a recorded value's keys and the reads header's values; a key
    // that is none of them, such as a map keyed by text, is dropped. Item1 to Item8 name a tuple's fields.
    private static readonly Lazy<HashSet<string>> MemberNames = new(() =>
    [
        .. AppDomain.CurrentDomain.GetAssemblies()
            .Where(assembly => assembly.GetName().Name?.StartsWith("Metaphor.", StringComparison.Ordinal) == true)
            .SelectMany(assembly => assembly.GetTypes())
            .SelectMany(type => type.GetMembers(BindingFlags.Public | BindingFlags.Instance))
            .Where(member => member.MemberType is MemberTypes.Property or MemberTypes.Field)
            .Select(member => member.Name),
        .. Enumerable.Range(1, 8).Select(i => "Item" + i),
        "words",
    ]);

    /// <summary>Whether <paramref name="text"/> is kept: an id, not text.</summary>
    public static bool IsId(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return text.Length is > 0 and <= 128 && (Label().IsMatch(text) || Hex().IsMatch(text) || Path().IsMatch(text));
    }

    /// <summary>The fixture cut from <paramref name="entries"/>, as JSON lines.</summary>
    public static string Cut(IEnumerable<RecordEntry> entries, int version = RecordingFile.Version)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var text = new StringBuilder();
        text.Append("{\"format\":\"").Append(Format).Append("\",\"version\":").Append(version).Append("}\n");
        foreach (var entry in entries)
        {
            var cut = entry.Kind switch
            {
                RecordKind.Settings => entry with { Args = Ids(entry.Args), Value = null },
                RecordKind.Spoken => entry with { Args = Ids(entry.Args), Value = Words(entry.Value) },
                // The headers hold builds and the names of the reads present: hashes and member names.
                RecordKind.Header => entry with { Args = Ids(entry.Args), Value = Ids(entry.Value, MemberNames.Value.Contains) },
                _ => entry with { Args = Ids(entry.Args), Value = Ids(entry.Value) },
            };
            text.Append(Line(cut)).Append('\n');
        }
        return text.ToString();
    }

    /// <summary>The entries of a cut fixture.</summary>
    public static IReadOnlyList<RecordEntry> Read(TextReader text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var first = text.ReadLine() ?? throw new InvalidDataException("an empty fixture");
        using (var head = JsonDocument.Parse(first))
        {
            if (!head.RootElement.TryGetProperty("format", out var format) || format.GetString() != Format)
            {
                throw new InvalidDataException($"not a {Format}");
            }
        }
        var entries = new List<RecordEntry>();
        while (text.ReadLine() is { Length: > 0 } line)
        {
            using var document = JsonDocument.Parse(line);
            var root = document.RootElement;
            entries.Add(new RecordEntry(
                root.GetProperty("ms").GetInt64(), Enum.Parse<RecordKind>(root.GetProperty("k").GetString() ?? ""),
                root.GetProperty("n").GetString() ?? "",
                root.TryGetProperty("a", out var args) ? args.GetRawText() : null,
                root.TryGetProperty("v", out var value) ? value.GetRawText() : null));
        }
        return entries;
    }

    private static string? Words(string? json)
    {
        if (json is null)
        {
            return null;
        }
        using var document = JsonDocument.Parse(json);
        // A line already cut keeps its count, so cutting a fixture again changes nothing.
        return document.RootElement.ValueKind == JsonValueKind.String
            ? "{\"words\":" + (document.RootElement.GetString() ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries).Length + "}"
            : Ids(json);
    }

    private static string? Ids(string? json, Func<string, bool>? alsoKept = null)
    {
        if (json is null)
        {
            return null;
        }
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer, Writing))
        {
            var reader = new Utf8JsonReader(Encoding.UTF8.GetBytes(json));
            // The depth of a text key whose value is being read: every string under it is dropped, id-shaped or not.
            int? textUnder = null;
            while (reader.Read())
            {
                switch (reader.TokenType)
                {
                    case JsonTokenType.StartObject:
                        writer.WriteStartObject();
                        break;
                    case JsonTokenType.EndObject:
                        if (textUnder is { } inside && reader.CurrentDepth < inside)
                        {
                            textUnder = null;
                        }
                        writer.WriteEndObject();
                        break;
                    case JsonTokenType.StartArray:
                        writer.WriteStartArray();
                        break;
                    case JsonTokenType.EndArray:
                        writer.WriteEndArray();
                        break;
                    case JsonTokenType.PropertyName:
                        var key = reader.GetString() ?? "";
                        if (textUnder is { } depth && reader.CurrentDepth <= depth)
                        {
                            textUnder = null;
                        }
                        // A key under a text key is dropped too: a map keyed by names ({"Names":{"Will_1":3}}).
                        var keyKept = textUnder is null && (IsKeyId(key) || MemberNames.Value.Contains(key));
                        if (textUnder is null && TextKeys.Contains(key))
                        {
                            textUnder = reader.CurrentDepth;
                        }
                        writer.WritePropertyName(keyKept ? key : Dropped);
                        break;
                    case JsonTokenType.String:
                        var text = reader.GetString() ?? "";
                        var kept = textUnder is null && (IsId(text) || alsoKept?.Invoke(text) == true);
                        writer.WriteStringValue(kept ? text : Dropped);
                        break;
                    case JsonTokenType.Number:
                        writer.WriteRawValue(reader.ValueSpan, skipInputValidation: true);
                        break;
                    case JsonTokenType.True or JsonTokenType.False:
                        writer.WriteBooleanValue(reader.TokenType == JsonTokenType.True);
                        break;
                    case JsonTokenType.Null:
                        writer.WriteNullValue();
                        break;
                    default:
                        break;
                }
            }
        }
        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    private static string Line(RecordEntry entry)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer, Writing))
        {
            writer.WriteStartObject();
            writer.WriteNumber("ms", entry.Milliseconds);
            writer.WriteString("k", entry.Kind.ToString());
            writer.WriteString("n", entry.Name);
            if (entry.Args is { } args)
            {
                writer.WritePropertyName("a");
                writer.WriteRawValue(args);
            }
            if (entry.Value is { } value)
            {
                writer.WritePropertyName("v");
                writer.WriteRawValue(value);
            }
            writer.WriteEndObject();
        }
        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    // MES_npc_NEWS_000, BTL_SKILL: a letter, then letters, digits and underscores with at least one underscore, which a
    // word of text doesn't have, nor does base64 (a short byte array's JSON).
    [GeneratedRegex(@"^[A-Za-z][A-Za-z0-9]*(_[A-Za-z0-9]+)+$")]
    private static partial Regex Label();

    // A hash or address: hex digits after 0x, or exactly 16, 32, 40 or 64 hex digits (a 64-bit id, MD5, SHA-1, SHA-256),
    // so neither a word such as "faded" nor a name with digits such as "Ace1" or "Cafe2024" is one.
    [GeneratedRegex(@"^(0x[0-9a-fA-F]+|[0-9a-fA-F]{16}|[0-9a-fA-F]{32}|[0-9a-fA-F]{40}|[0-9a-fA-F]{64})$")]
    private static partial Regex Hex();

    // An object key that is an id and could not be a typed name: a game label (an upper-case prefix such as MES_ or BTL_,
    // so "Will_1" is not one), a hash or a path.
    [GeneratedRegex(@"^[A-Z][A-Z0-9]+_[A-Za-z0-9_]+$")]
    private static partial Regex KeyLabel();

    private static bool IsKeyId(string key) =>
        key.Length is > 0 and <= 128 && (KeyLabel().IsMatch(key) || Hex().IsMatch(key) || Path().IsMatch(key));

    // event/e100.msg, EN/BTL_X.bmd: a path with a folder and an extension, no spaces.
    [GeneratedRegex(@"^[A-Za-z0-9_\-]+(/[A-Za-z0-9_\-]+)+\.[A-Za-z0-9]{1,5}$")]
    private static partial Regex Path();
}
