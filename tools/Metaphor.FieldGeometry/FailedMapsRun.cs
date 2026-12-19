using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Metaphor.Features.Field;

namespace Metaphor.FieldGeometry;

/// <summary>The <c>--failed-maps</c> run (#2202): reads every script and event timeline in the archive and the
/// repository's travel, quest and people files, then writes, or with <c>--check</c> compares,
/// <see cref="FailedMaps.DataPath"/>.</summary>
public static class FailedMapsRun
{
    /// <summary>The usage line.</summary>
    public const string Usage = "usage: field-geometry --failed-maps <cpk> [--check], from the repository root";

    /// <summary>The scene list (#1019), for each event scene's chapter; optional.</summary>
    public const string SceneListPath = "data/scenes/scene-list.json";

    private const string Regenerate = "dotnet run --project tools/Metaphor.FieldGeometry -c Release -- --failed-maps base.cpk";

    // An EVT object of this type is the field the event plays on (docs/raw-sources/atlus-evt-ecs-format-community-2026-11-24.md:
    // EvtTool's object type Field, 0x00000003).
    private const int FieldObject = 3;

    /// <summary>Runs from <paramref name="root"/> over the archive's files <paramref name="paths"/>, read through
    /// <paramref name="read"/>; 0 written or current, 1 stale or the index missing, 2 a usage error.</summary>
    public static int Run(IReadOnlyList<string> args, Func<string, byte[]?> read, IEnumerable<string> paths, string root,
        TextWriter output, TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(read);
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);
        var check = args is ["--check"];
        if (args.Count > 1 || (args.Count == 1 && !check))
        {
            error.WriteLine(Usage);
            return 2;
        }
        var indexPath = Path.Combine(root, WorldModel.Folder, WorldModel.IndexName);
        if (!File.Exists(indexPath))
        {
            error.WriteLine($"run from the repository root: {WorldModel.Folder}/{WorldModel.IndexName} is needed");
            return 1;
        }
        string? Repo(string path) => File.Exists(Path.Combine(root, path)) ? File.ReadAllText(Path.Combine(root, path)) : null;
        var (loads, unresolved, scripts) = ScriptLoads(read, paths);
        var stages = Stages(read, paths);
        var chapterOf = SceneChapters(Repo(SceneListPath));
        var callers = FailedMaps.Loads(loads).Concat(FailedMaps.Stages(stages, s => chapterOf.TryGetValue(s, out var c) ? c : null));
        var travel = Path.Combine(root, QuestsRun.TravelFolder);
        if (Directory.Exists(travel))
        {
            foreach (var file in Directory.EnumerateFiles(travel, "*.json").Where(f => Path.GetFileName(f) != "index.json").Order(StringComparer.Ordinal))
            {
                callers = callers.Concat(FailedMaps.TravelPoints($"{QuestsRun.TravelFolder}/{Path.GetFileName(file)}", File.ReadAllText(file)));
            }
        }
        if (Repo(QuestsRun.DataPath) is { } quests)
        {
            callers = callers.Concat(FailedMaps.QuestNames(quests));
        }
        if (Repo("data/people/placements.json") is { } people)
        {
            callers = callers.Concat(FailedMaps.People(people));
        }
        var maps = FailedMaps.Build(File.ReadAllText(indexPath), callers.ToList());
        var json = FailedMaps.Write(maps);
        var dataPath = Path.Combine(root, FailedMaps.DataPath);
        if (check)
        {
            if (!File.Exists(dataPath) || File.ReadAllText(dataPath).ReplaceLineEndings("\n") != json)
            {
                error.WriteLine($"{FailedMaps.DataPath} is stale: run `{Regenerate}`");
                return 1;
            }
            output.WriteLine($"{FailedMaps.DataPath} is current");
            return 0;
        }
        File.WriteAllText(dataPath, json, new UTF8Encoding(false));
        var uses = string.Join(", ", FailedMaps.Uses.Select(u => string.Create(CultureInfo.InvariantCulture, $"{maps.Count(m => m.Use == u)} {u}")));
        output.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"read {scripts} scripts ({loads.Count} constant map loads, {unresolved} with a map no static read names) " +
            $"and {stages.Count} event stages; wrote {FailedMaps.DataPath}: {maps.Count} maps, {uses}"));
        return 0;
    }

    /// <summary>The fields an event timeline's field objects name (type 3; major id at <c>+0x10</c>, minor id the
    /// 16-bit word at <c>+0x16</c>, the object table's count, offset and record size at <c>+0x30</c>/<c>+0x34</c>/
    /// <c>+0x38</c>, as <c>tools/Metaphor.ScriptTable</c>'s <c>EvtTimeline.Objects</c> reads them), or empty when the
    /// bytes aren't an EVT this reads.</summary>
    public static IReadOnlyList<string> StageFields(ReadOnlySpan<byte> evt)
    {
        if (evt.Length < 0x3c || !evt.StartsWith("EVT\0"u8))
        {
            return [];
        }
        var (count, offset, size) = (BinaryPrimitives.ReadInt32LittleEndian(evt[0x30..]),
            BinaryPrimitives.ReadInt32LittleEndian(evt[0x34..]), BinaryPrimitives.ReadInt32LittleEndian(evt[0x38..]));
        if (count < 0 || size < 0x18 || offset < 0 || (long)offset + ((long)count * size) > evt.Length)
        {
            return [];
        }
        var fields = new List<string>();
        for (var i = 0; i < count; i++)
        {
            var o = evt.Slice(offset + (i * size), size);
            if (BinaryPrimitives.ReadInt32LittleEndian(o[0x04..]) == FieldObject)
            {
                fields.Add(MapIconPoints.FieldName(BinaryPrimitives.ReadInt32LittleEndian(o[0x10..]),
                    BinaryPrimitives.ReadInt16LittleEndian(o[0x16..])));
            }
        }
        return fields;
    }

    // Every script's map loads with a constant map, the count of those whose map isn't one, and the scripts read. The
    // shared folder and English only: the other languages' copies of the interface scripts would repeat them.
    private static (List<(string Script, MapLoad Load)> Loads, int Unresolved, int Scripts) ScriptLoads(
        Func<string, byte[]?> read, IEnumerable<string> paths)
    {
        var loads = new List<(string, MapLoad)>();
        var (unresolved, scripts) = (0, 0);
        foreach (var path in paths.Where(p => p.EndsWith(".cnut", StringComparison.Ordinal) &&
            (p.StartsWith("COMMON/", StringComparison.Ordinal) || p.StartsWith("EN/", StringComparison.Ordinal))))
        {
            if (read(path) is { } bytes && SquirrelMapCalls.Loads(bytes) is { } found)
            {
                scripts++;
                loads.AddRange(found.Where(l => l.Map is not null).Select(l => (path, l)));
                unresolved += found.Count(l => l.Map is null);
            }
        }
        return (loads, unresolved, scripts);
    }

    private static List<(string Scene, string Field)> Stages(Func<string, byte[]?> read, IEnumerable<string> paths) =>
        [.. paths.Where(p => p.EndsWith(".evt", StringComparison.OrdinalIgnoreCase))
            .SelectMany(p => read(p) is { } bytes
                ? StageFields(bytes).Select(f => (Path.GetFileNameWithoutExtension(p), f))
                : [])];

    // Each scene's chapter from the scene list, when it has one.
    private static Dictionary<string, int> SceneChapters(string? json)
    {
        var chapters = new Dictionary<string, int>(StringComparer.Ordinal);
        if (json is null)
        {
            return chapters;
        }
        using var document = JsonDocument.Parse(json);
        foreach (var scene in document.RootElement.GetProperty("scenes").EnumerateArray())
        {
            if (scene.GetProperty("chapter").ValueKind == JsonValueKind.Number)
            {
                chapters[scene.GetProperty("scene").GetString()!] = scene.GetProperty("chapter").GetInt32();
            }
        }
        return chapters;
    }
}
