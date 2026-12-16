using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Metaphor.Core.Recording;

/// <summary>How a recording (#1872, ADR 0035) writes values: System.Text.Json by the value's declared type, with
/// fields included (for tuples) and text left unescaped, so the scrubber sees names as they are.</summary>
public static class RecordJson
{
    /// <summary>The options a recording writes and a replay reads with.</summary>
    public static JsonSerializerOptions Options { get; } = new()
    {
        IncludeFields = true,
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new Bytes() },
    };

    /// <summary><paramref name="value"/> as JSON, or null when it can't be written.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "A value the recorder can't write must never stop the mod.")]
    public static string? Of<T>(T value)
    {
        try
        {
            return JsonSerializer.Serialize(value, Options);
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>The arguments of a read as a JSON array: numbers and enums as numbers, anything else as JSON.</summary>
    public static string Args(params object?[] args)
    {
        ArgumentNullException.ThrowIfNull(args);
        return args.Length switch
        {
            0 => "[]",
            1 => "[" + Arg(args[0]) + "]",
            _ => "[" + string.Join(',', args.Select(Arg)) + "]",
        };
    }

    /// <summary>A recorded value as <typeparamref name="T"/>.</summary>
    public static T? Read<T>(string json) => JsonSerializer.Deserialize<T>(json, Options);

    // Bytes as base64, broken up so the scrubber never sees a run of hex digits long enough to be a memory dump: it cut
    // pieces out of the middle of zero-filled records, and a replay couldn't read them back (#1991). Plain base64, as
    // older recordings have it, reads too.
    private sealed class Bytes : JsonConverter<byte[]>
    {
        // Shorter than the scrubber's shortest run (LogScrubber.MinRunDigits, 34); a multiple of 4, base64's unit.
        private const int Piece = 32;
        private const char Break = '*';

        public override byte[]? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            try
            {
                return Convert.FromBase64String((reader.GetString() ?? "").Replace($"{Break}", "", StringComparison.Ordinal));
            }
            catch (FormatException damaged)
            {
                throw new JsonException("bytes that aren't base64", damaged);
            }
        }

        public override void Write(Utf8JsonWriter writer, byte[] value, JsonSerializerOptions options) =>
            writer.WriteStringValue(string.Join(Break, Convert.ToBase64String(value).Chunk(Piece).Select(piece => new string(piece))));
    }

    private static string Arg(object? arg) => arg switch
    {
        null => "null",
        int number => number.ToString(CultureInfo.InvariantCulture),
        long number => number.ToString(CultureInfo.InvariantCulture),
        Enum value => Convert.ToInt64(value, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture),
        _ => Of<object>(arg) ?? "null",
    };
}

/// <summary>The recorder calls the seams make.</summary>
public static class RecorderExtensions
{
    /// <summary>Records <paramref name="value"/> as the read <paramref name="name"/> took with
    /// <paramref name="args"/>, or that it couldn't be written, and returns it.</summary>
    public static T Read<T>(this IRecorder recorder, string name, string? args, T value)
    {
        ArgumentNullException.ThrowIfNull(recorder);
        if (!recorder.IsOn)
        {
            return value;
        }
        var json = RecordJson.Of(value);
        recorder.Add(json is null ? RecordKind.Unrecordable : RecordKind.Read, name, args, json);
        return value;
    }

    /// <summary>Records an entry of <paramref name="kind"/> whose payload is <paramref name="value"/>.</summary>
    public static void Note<T>(this IRecorder recorder, RecordKind kind, string name, T value, string? args = null)
    {
        ArgumentNullException.ThrowIfNull(recorder);
        if (!recorder.IsOn)
        {
            return;
        }
        var json = RecordJson.Of(value);
        recorder.Add(json is null ? RecordKind.Unrecordable : kind, name, args, json);
    }
}
