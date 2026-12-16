using System.Buffers;
using System.IO.Compression;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace Metaphor.Core.Recording;

/// <summary>A recording on disk (#1872, ADR 0035): gzip-compressed JSON lines, a format line first, then one entry a
/// line. A raw recording holds game text, so it keeps to the maintainer's local sessions folder; the checks refuse its
/// extension and names (<see cref="Extension"/>).</summary>
public static class RecordingFile
{
    /// <summary>A raw recording's extension; the checks block it.</summary>
    public const string Extension = ".mrec";

    /// <summary>The format's name, on its first line.</summary>
    public const string Format = "metaphor-recording";

    /// <summary>The format's version, on its first line.</summary>
    public const int Version = 1;

    private static readonly JsonWriterOptions Writing = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>The file name for the recording F8 mark <paramref name="mark"/> saves.</summary>
    public static string MarkName(int mark) =>
        string.Create(System.Globalization.CultureInfo.InvariantCulture, $"recording-mark-{mark}{Extension}");

    /// <summary>Writes <paramref name="entries"/> to <paramref name="stream"/>, compressed, every string in them
    /// passed through <paramref name="scrub"/> (the report log's scrubber, #204).</summary>
    public static void Write(Stream stream, IEnumerable<RecordEntry> entries, Func<string, string> scrub)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(scrub);
        scrub = Remembering(scrub);
        using var zip = new GZipStream(stream, CompressionLevel.Optimal, leaveOpen: true);
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer, Writing))
        {
            writer.WriteStartObject();
            writer.WriteString("format", Format);
            writer.WriteNumber("version", Version);
            writer.WriteEndObject();
        }
        Line(zip, buffer);
        foreach (var entry in entries)
        {
            buffer.ResetWrittenCount();
            using (var writer = new Utf8JsonWriter(buffer, Writing))
            {
                writer.WriteStartObject();
                writer.WriteNumber("ms", entry.Milliseconds);
                writer.WriteString("k", entry.Kind.ToString());
                writer.WriteString("n", scrub(entry.Name));
                if (entry.Args is { } args)
                {
                    writer.WritePropertyName("a");
                    Scrubbed(writer, args, scrub);
                }
                if (entry.Value is { } value)
                {
                    writer.WritePropertyName("v");
                    Scrubbed(writer, value, scrub);
                }
                writer.WriteEndObject();
            }
            Line(zip, buffer);
        }
    }

    /// <summary>The entries of a recording written by <see cref="Write"/>; throws <see cref="InvalidDataException"/>
    /// when it isn't one, or is of another version.</summary>
    public static IReadOnlyList<RecordEntry> Read(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        using var zip = new GZipStream(stream, CompressionMode.Decompress, leaveOpen: true);
        using var text = new StreamReader(zip, Encoding.UTF8);
        var first = text.ReadLine() ?? throw new InvalidDataException("an empty recording");
        using (var head = JsonDocument.Parse(first))
        {
            if (!head.RootElement.TryGetProperty("format", out var format) || format.GetString() != Format
                || !head.RootElement.TryGetProperty("version", out var version) || version.GetInt32() != Version)
            {
                throw new InvalidDataException($"not a {Format} of version {Version}");
            }
        }
        var entries = new List<RecordEntry>();
        while (text.ReadLine() is { } line)
        {
            using var document = JsonDocument.Parse(line);
            var root = document.RootElement;
            entries.Add(new RecordEntry(
                root.GetProperty("ms").GetInt64(),
                Enum.Parse<RecordKind>(root.GetProperty("k").GetString() ?? ""),
                root.GetProperty("n").GetString() ?? "",
                root.TryGetProperty("a", out var args) ? args.GetRawText() : null,
                root.TryGetProperty("v", out var value) ? value.GetRawText() : null));
        }
        return entries;
    }

    // A late-game recording is mostly the same property names and unit labels over and over (#2002: 90 MB of
    // field reads, scrubbed string by string, took 3 to 10 s). The scrubber is a pure function of its string for the
    // length of one write, so each short string is scrubbed once; long ones are rarely repeated and stay uncached.
    private static Func<string, string> Remembering(Func<string, string> scrub)
    {
        var seen = new Dictionary<string, string>(StringComparer.Ordinal);
        return text =>
        {
            if (text.Length > MaxRemembered)
            {
                return scrub(text);
            }
            if (!seen.TryGetValue(text, out var scrubbed))
            {
                scrubbed = scrub(text);
                if (seen.Count < MaxSeen)
                {
                    seen[text] = scrubbed;
                }
            }
            return scrubbed;
        };
    }

    private const int MaxRemembered = 256;
    private const int MaxSeen = 100_000;

    private static void Line(Stream zip, ArrayBufferWriter<byte> buffer)
    {
        zip.Write(buffer.WrittenSpan);
        zip.WriteByte((byte)'\n');
    }

    // Copies the JSON token by token, each string, property names included, passed through the scrubber.
    private static void Scrubbed(Utf8JsonWriter writer, string json, Func<string, string> scrub)
    {
        var reader = new Utf8JsonReader(Encoding.UTF8.GetBytes(json));
        while (reader.Read())
        {
            switch (reader.TokenType)
            {
                case JsonTokenType.StartObject:
                    writer.WriteStartObject();
                    break;
                case JsonTokenType.EndObject:
                    writer.WriteEndObject();
                    break;
                case JsonTokenType.StartArray:
                    writer.WriteStartArray();
                    break;
                case JsonTokenType.EndArray:
                    writer.WriteEndArray();
                    break;
                case JsonTokenType.PropertyName:
                    // A dictionary's keys can be text too, so they are scrubbed like values.
                    writer.WritePropertyName(scrub(reader.GetString() ?? ""));
                    break;
                case JsonTokenType.String:
                    writer.WriteStringValue(scrub(reader.GetString() ?? ""));
                    break;
                case JsonTokenType.Number:
                    writer.WriteRawValue(reader.ValueSpan, skipInputValidation: true);
                    break;
                case JsonTokenType.True:
                    writer.WriteBooleanValue(true);
                    break;
                case JsonTokenType.False:
                    writer.WriteBooleanValue(false);
                    break;
                case JsonTokenType.Null:
                    writer.WriteNullValue();
                    break;
                default:
                    break;
            }
        }
    }
}
