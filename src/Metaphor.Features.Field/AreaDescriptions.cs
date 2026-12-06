using System.Globalization;
using System.Text.Json;

namespace Metaphor.Features.Field;

/// <summary>Hand-written descriptions of each field map (#698): our own text, written from play, in
/// <c>data/fields/area-descriptions.json</c>, one section a chapter (ADR 0016). No game text is copied. A row is
/// <c>{ "map": 137, "field": "f_0150_001", "place": "…", "description": "…" }</c>: <c>map</c> is the map id "where am
/// I" reads, <c>field</c> and <c>place</c> are notes for the writer and never spoken, and an empty description means
/// none yet. The format is in docs/contributors/how-to/write-an-area-description.md. The file is built into the
/// assembly, so a test reads the one that ships.</summary>
public sealed class AreaDescriptions
{
    /// <summary>The file's name in <c>data/fields</c>.</summary>
    public const string FileName = "area-descriptions.json";

    /// <summary>The longest description, in characters: about 40 words, some 15 seconds at a screen reader's usual
    /// rate, so the key gives an overview rather than a tour. A longer one fails the file's test.</summary>
    public const int MaxLength = 250;

    private const string Resource = "Metaphor.Features.Field.area-descriptions.json";

    private readonly Dictionary<int, string> byMap;
    private readonly int[] maps;

    private AreaDescriptions(Dictionary<int, string> byMap, int[] maps)
    {
        this.byMap = byMap;
        this.maps = maps;
    }

    /// <summary>No descriptions.</summary>
    public static AreaDescriptions Empty { get; } = new([], []);

    /// <summary>Every map the file lists, with a description or not.</summary>
    public IReadOnlyList<int> Maps => maps;

    /// <summary>The description of map <paramref name="mapId"/>, or null when it has none.</summary>
    public string? Of(int mapId) => byMap.TryGetValue(mapId, out var text) ? text : null;

    /// <summary>The file built into the assembly; empty when it breaks the schema, with its problem handed to
    /// <paramref name="problem"/>.</summary>
    public static AreaDescriptions Shipped(Action<string> problem)
    {
        ArgumentNullException.ThrowIfNull(problem);
        using var stream = typeof(AreaDescriptions).Assembly.GetManifestResourceStream(Resource);
        if (stream is null)
        {
            problem($"{FileName}: not built in");
            return Empty;
        }
        using var reader = new StreamReader(stream);
        try
        {
            return Parse(reader.ReadToEnd());
        }
        catch (FormatException e)
        {
            problem(e.Message);
            return Empty;
        }
    }

    /// <summary>The descriptions in <paramref name="json"/>; throws a <see cref="FormatException"/> saying what breaks
    /// the schema.</summary>
    public static AreaDescriptions Parse(string json)
    {
        var byMap = new Dictionary<int, string>();
        var listed = new List<int>();
        var chapters = new HashSet<int>();
        foreach (var chapter in ObjectiveData.Lists(json, FileName, "chapters")["chapters"])
        {
            ObjectiveData.Only(chapter, FileName, "chapter", "maps");
            if (!chapter.TryGetProperty("chapter", out var number) || number.ValueKind != JsonValueKind.Number ||
                !number.TryGetInt32(out var chapterNumber) || chapterNumber < 1)
            {
                throw ObjectiveData.Refused(FileName, "each chapter needs chapter, a whole number from 1");
            }
            if (!chapters.Add(chapterNumber))
            {
                throw ObjectiveData.Refused(FileName, $"chapter {Number(chapterNumber)} is listed twice");
            }
            if (!chapter.TryGetProperty("maps", out var rows) || rows.ValueKind != JsonValueKind.Array)
            {
                throw ObjectiveData.Refused(FileName, $"chapter {chapterNumber} needs maps, a list");
            }
            foreach (var row in rows.EnumerateArray())
            {
                var map = Row(row);
                if (listed.Contains(map))
                {
                    throw ObjectiveData.Refused(FileName, $"map {Number(map)} is listed twice");
                }
                listed.Add(map);
                var text = row.GetProperty("description").GetString()!.Trim();
                if (text.Length > MaxLength)
                {
                    throw ObjectiveData.Refused(FileName,
                        $"map {Number(map)}'s description is {Number(text.Length)} characters, over {Number(MaxLength)}");
                }
                if (text.Length > 0)
                {
                    byMap[map] = text;
                }
            }
        }
        return new(byMap, [.. listed]);
    }

    // A row's map id, after checking its keys and types.
    private static int Row(JsonElement row)
    {
        if (row.ValueKind != JsonValueKind.Object)
        {
            throw ObjectiveData.Refused(FileName, "each map must be an object");
        }
        ObjectiveData.Only(row, FileName, "map", "field", "place", "description");
        if (!row.TryGetProperty("map", out var id) || id.ValueKind != JsonValueKind.Number ||
            !id.TryGetInt32(out var map) || map < 0)
        {
            throw ObjectiveData.Refused(FileName, "each map needs map, a whole number from 0");
        }
        if (!row.TryGetProperty("description", out var text) || text.ValueKind != JsonValueKind.String)
        {
            throw ObjectiveData.Refused(FileName, $"map {Number(map)} needs description, text (empty for none yet)");
        }
        foreach (var note in (string[])["field", "place"])
        {
            if (row.TryGetProperty(note, out var value) && value.ValueKind != JsonValueKind.String)
            {
                throw ObjectiveData.Refused(FileName, $"map {Number(map)}: {note} must be text");
            }
        }
        return map;
    }

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
}
