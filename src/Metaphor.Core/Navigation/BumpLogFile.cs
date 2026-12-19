using System.Globalization;
using System.Text.Json;

namespace Metaphor.Core.Navigation;

/// <summary>The blocked-bump log's file (#2198): <c>{"format": 1, "fields": {"f_0151_007": [{"x": 0, "y": 0, "z": 0,
/// "heading": 0, "at": 0}]}}</c>, a field file's name to its bumps. Positions, facings and times only. One home for
/// the mod's store and the export tool, so they read the same shape.</summary>
public static class BumpLogFile
{
    /// <summary>The file's format number.</summary>
    public const int Format = 1;

    /// <summary>The largest file read, in bytes.</summary>
    public const int MaxSize = 512 * 1024;

    /// <summary>The bumps of each field in <paramref name="text"/>, or null when it isn't of the shape above (so a
    /// caller leaves it unread rather than replace it).</summary>
    public static Dictionary<string, List<Bump>>? Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (text.Length > MaxSize)
        {
            return null;
        }
        try
        {
            using var document = JsonDocument.Parse(text);
            if (document.RootElement.ValueKind != JsonValueKind.Object ||
                !document.RootElement.TryGetProperty("fields", out var all) || all.ValueKind != JsonValueKind.Object)
            {
                return null;
            }
            var fields = new Dictionary<string, List<Bump>>(StringComparer.Ordinal);
            foreach (var entry in all.EnumerateObject())
            {
                if (entry.Value.ValueKind != JsonValueKind.Array)
                {
                    return null;
                }
                var bumps = new List<Bump>();
                foreach (var item in entry.Value.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.Object || !Number(item, "x", out var x) ||
                        !Number(item, "y", out var y) || !Number(item, "z", out var z) ||
                        !Number(item, "heading", out var heading) || !Number(item, "at", out var at))
                    {
                        return null;
                    }
                    bumps.Add(new Bump((float)x, (float)y, (float)z, heading, (long)at));
                }
                fields[entry.Name] = bumps;
            }
            return fields;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>The file's text for <paramref name="fields"/>, in field order.</summary>
    public static string Write(IReadOnlyDictionary<string, List<Bump>> fields)
    {
        ArgumentNullException.ThrowIfNull(fields);
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject();
            writer.WriteNumber("format", Format);
            writer.WriteStartObject("fields");
            foreach (var (field, bumps) in fields.Where(f => f.Value.Count > 0).OrderBy(f => f.Key, StringComparer.Ordinal))
            {
                writer.WriteStartArray(field);
                foreach (var bump in bumps)
                {
                    writer.WriteStartObject();
                    writer.WriteNumber("x", bump.X);
                    writer.WriteNumber("y", bump.Y);
                    writer.WriteNumber("z", bump.Z);
                    writer.WriteNumber("heading", bump.Heading);
                    writer.WriteNumber("at", bump.At);
                    writer.WriteEndObject();
                }
                writer.WriteEndArray();
            }
            writer.WriteEndObject();
            writer.WriteEndObject();
        }
        return System.Text.Encoding.UTF8.GetString(stream.ToArray());
    }

    /// <summary>The field's name as the files give it: <c>f_AAAA_BBB</c>.</summary>
    public static string FieldName(int a, int b) => string.Create(CultureInfo.InvariantCulture, $"f_{a:D4}_{b:D3}");

    private static bool Number(JsonElement item, string name, out double value)
    {
        value = 0;
        return item.TryGetProperty(name, out var field) && field.ValueKind == JsonValueKind.Number &&
            field.TryGetDouble(out value) && double.IsFinite(value);
    }
}
