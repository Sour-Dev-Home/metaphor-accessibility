using System.Text.Json;
using Metaphor.FieldWalk;

namespace Metaphor.WalkView;

/// <summary>One walk of a trace folder: the <c>walk</c> line that names it and says how it ended (null in an empty file),
/// and the steps after it.</summary>
public sealed record TracedWalk(string Stem, TraceStep? Header, IReadOnlyList<TraceStep> Steps)
{
    /// <summary>The walk's name, such as <c>flag 0x3c0c</c>, or its file's stem.</summary>
    public string Name => Header?.Text ?? Stem;

    /// <summary>The maps the walk's steps stand on, in the order it reached them.</summary>
    public IReadOnlyList<int> Maps => [.. Steps.Select(step => step.Map).Distinct()];
}

/// <summary>A trace folder as <see cref="WalkTrace"/> wrote it (#2401): <c>*.jsonl</c>, a walk each, and
/// <c>map-&lt;id&gt;.json</c> for each map visited.</summary>
public sealed class TraceFolder
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    private TraceFolder(IReadOnlyList<TracedWalk> walks, IReadOnlyDictionary<int, TraceMap> maps)
    {
        Walks = walks;
        Maps = maps;
    }

    /// <summary>The walks, by file name.</summary>
    public IReadOnlyList<TracedWalk> Walks { get; }

    /// <summary>The maps, by id.</summary>
    public IReadOnlyDictionary<int, TraceMap> Maps { get; }

    /// <summary>Reads the trace in <paramref name="folder"/>; throws <see cref="InvalidDataException"/> naming the file and
    /// line of what isn't a trace.</summary>
    public static TraceFolder Load(string folder)
    {
        ArgumentNullException.ThrowIfNull(folder);
        var walks = Directory.GetFiles(folder, "*.jsonl").Order(StringComparer.Ordinal).Select(Walk).ToList();
        var maps = new Dictionary<int, TraceMap>();
        foreach (var file in Directory.GetFiles(folder, "map-*.json").Order(StringComparer.Ordinal))
        {
            var map = Read<TraceMap>(file, File.ReadAllText(file), 0);
            maps[map.Map] = map;
        }
        return new(walks, maps);
    }

    private static TracedWalk Walk(string file)
    {
        var steps = File.ReadLines(file).Select((line, i) => (line, i)).Where(row => row.line.Length > 0)
            .Select(row => Read<TraceStep>(file, row.line, row.i + 1)).ToList();
        var header = steps is [{ Event: "walk" } first, ..] ? first : null;
        return new(Path.GetFileNameWithoutExtension(file), header, header is null ? steps : steps.Skip(1).ToList());
    }

    private static T Read<T>(string file, string json, int line)
    {
        try
        {
            return JsonSerializer.Deserialize<T>(json, Json) ?? throw new InvalidDataException($"{file}:{line}: not a trace line");
        }
        catch (JsonException e)
        {
            throw new InvalidDataException($"{file}:{line}: not a trace line: {e.Message}", e);
        }
    }
}
