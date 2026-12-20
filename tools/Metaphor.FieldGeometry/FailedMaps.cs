using System.Text;
using System.Text.Json;
using Metaphor.Features.Field;
using static Metaphor.FieldGeometry.GeometryJson;

namespace Metaphor.FieldGeometry;

/// <summary>One thing that loads or names a map: its kind (<see cref="FailedMaps.ScriptLoad"/> and the rest), where
/// (a script path, an event scene, a travel file, a quest id, a person), what in it (a function, a destination's
/// script), and the chapters it is placed in, empty when none is known.</summary>
public sealed record MapCaller(string Kind, string Source, string? Detail, IReadOnlyList<int> Chapters);

/// <summary>A map the world model has no field file for, with everything found loading it and what that makes it.
/// </summary>
public sealed record FailedMapUse(int Map, string? Field, string Status, string Reason, string Use,
    IReadOnlyList<MapCaller> Callers)
{
    /// <summary>The chapters its callers are placed in, in order.</summary>
    public IReadOnlyList<int> Chapters => [.. Callers.SelectMany(c => c.Chapters).Distinct().Order()];
}

/// <summary>What the maps with no field file are (#2202, docs/findings/world-model-failed-maps-static.md): for each
/// failed or scene-stage map of the index, every script map load, event stage, travel point, quest and person placement
/// that names it, and from those a use: a cutscene stage, never loaded, walkable but missing geometry, or unknown.
/// Reads ids and names only.</summary>
public static class FailedMaps
{
    /// <summary>Where the file goes, from the repository root.</summary>
    public const string DataPath = "data/fields/failed-maps.json";

    /// <summary>The file's format.</summary>
    public const int Format = 1;

    /// <summary>A script's map call (or a wrapper of it) with the map as a constant: a field load.</summary>
    public const string ScriptLoad = "script-load";

    /// <summary>An event timeline whose field object is the map's field: the stage the event plays on.</summary>
    public const string EventStage = "event-stage";

    /// <summary>A travel point that leads to the map.</summary>
    public const string Travel = "travel";

    /// <summary>A quest that names the map or its field.</summary>
    public const string Quest = "quest";

    /// <summary>A person placed on the map's field.</summary>
    public const string Person = "person";

    /// <summary>Loaded only as an event's stage.</summary>
    public const string CutsceneStage = "cutscene-stage";

    /// <summary>Nothing found loads or names it.</summary>
    public const string NeverLoaded = "never-loaded";

    /// <summary>Loaded as a field (a script's map call or a travel point), so the player may be in control there,
    /// with no ground in the model.</summary>
    public const string Walkable = "walkable-missing-geometry";

    /// <summary>Named only by data that loads nothing itself (a quest, a person).</summary>
    public const string Unknown = "unknown";

    /// <summary>The uses in report order.</summary>
    public static IReadOnlyList<string> Uses { get; } = [CutsceneStage, NeverLoaded, Walkable, Unknown];

    private const string Source = "tools/Metaphor.FieldGeometry --failed-maps, docs/findings/world-model-failed-maps-static.md";

    /// <summary>Each map of <paramref name="index"/> (the index's JSON) with no field file, with the callers of it among
    /// <paramref name="callers"/> (by map id, or by field name when the map is null), in map order.</summary>
    public static IReadOnlyList<FailedMapUse> Build(string index, IEnumerable<(int? Map, string? Field, MapCaller Caller)> callers)
    {
        ArgumentNullException.ThrowIfNull(index);
        ArgumentNullException.ThrowIfNull(callers);
        var maps = new List<(int Map, string? Field, string Status, string Reason)>();
        using (var document = JsonDocument.Parse(index))
        {
            foreach (var m in document.RootElement.GetProperty("maps").EnumerateArray())
            {
                var status = m.GetProperty("status").GetString() ?? "";
                if (!WorldModel.HasFile(status))
                {
                    maps.Add((m.GetProperty("map").GetInt32(), m.GetProperty("field").GetString(), status,
                        string.Join("; ", m.GetProperty("reasons").EnumerateArray().Select(r => r.GetString()))));
                }
            }
        }
        var all = callers.ToList();
        var byMap = all.Where(c => c.Map is not null).ToLookup(c => c.Map!.Value, c => c.Caller);
        var byField = all.Where(c => c.Map is null && c.Field is not null).ToLookup(c => c.Field!, c => c.Caller, StringComparer.Ordinal);
        return [.. maps.Select(m =>
        {
            var found = byMap[m.Map].Concat(m.Field is { } f ? byField[f] : []).Distinct(CallerComparer.Instance)
                .OrderBy(c => c.Kind, StringComparer.Ordinal).ThenBy(c => c.Source, StringComparer.Ordinal)
                .ThenBy(c => c.Detail, StringComparer.Ordinal).ToList();
            return new FailedMapUse(m.Map, m.Field, m.Status, m.Reason, UseOf(found), found);
        })];
    }

    /// <summary>What the callers make a map: walkable when a script or a travel point loads it as a field, a cutscene
    /// stage when only events play on it, unknown when only quests or people name it, never loaded with none.</summary>
    public static string UseOf(IReadOnlyCollection<MapCaller> callers)
    {
        ArgumentNullException.ThrowIfNull(callers);
        return callers.Count == 0 ? NeverLoaded
            : callers.Any(c => c.Kind is ScriptLoad or Travel) ? Walkable
            : callers.All(c => c.Kind == EventStage) ? CutsceneStage
            : Unknown;
    }

    /// <summary>The script map loads of <paramref name="loads"/> (each with its script's path) whose map is a constant.
    /// </summary>
    public static IEnumerable<(int? Map, string? Field, MapCaller Caller)> Loads(IEnumerable<(string Script, MapLoad Load)> loads) =>
        loads.Where(l => l.Load.Map is not null).Select(l => ((int?)l.Load.Map, (string?)null,
            new MapCaller(ScriptLoad, l.Script, $"{l.Load.Function ?? "(unnamed)"} calls {l.Load.Callee}", [])));

    /// <summary>Each event scene's stage fields, with the scene's chapter from <paramref name="chapterOf"/>.</summary>
    public static IEnumerable<(int? Map, string? Field, MapCaller Caller)> Stages(IEnumerable<(string Scene, string Field)> stages,
        Func<string, int?> chapterOf) =>
        stages.Select(s => ((int?)null, (string?)s.Field,
            new MapCaller(EventStage, s.Scene, null, chapterOf(s.Scene) is { } c ? [c] : [])));

    /// <summary>The travel points of a travel network file's JSON (<c>data/travel/&lt;region&gt;.json</c>) and their
    /// maps; none for a file with no <c>destinations</c>, such as <c>fast-travel.json</c> (#2195).</summary>
    public static IEnumerable<(int? Map, string? Field, MapCaller Caller)> TravelPoints(string region, string json)
    {
        using var document = JsonDocument.Parse(json);
        if (!document.RootElement.TryGetProperty("destinations", out var destinations))
        {
            return [];
        }
        return [.. destinations.EnumerateArray()
            .Where(d => d.GetProperty("map").ValueKind == JsonValueKind.Number)
            .Select(d => ((int?)d.GetProperty("map").GetInt32(), (string?)null, new MapCaller(Travel, region,
                $"{Text(d, "name") ?? Int(d.GetProperty("id").GetInt32())} by {Text(d, "script") ?? "no script"}", (IReadOnlyList<int>)[])))];
    }

    private static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;


    /// <summary>Every map id and field a quest of <c>data/quests/quests.json</c> names anywhere (giver, target, sites),
    /// with the quest's chapter.</summary>
    public static IEnumerable<(int? Map, string? Field, MapCaller Caller)> QuestNames(string json)
    {
        using var document = JsonDocument.Parse(json);
        var found = new List<(int?, string?, MapCaller)>();
        foreach (var quest in document.RootElement.GetProperty("quests").EnumerateArray())
        {
            var id = quest.GetProperty("id").GetInt32();
            IReadOnlyList<int> chapters = quest.GetProperty("chapter").ValueKind == JsonValueKind.Number
                ? [quest.GetProperty("chapter").GetInt32()] : [];
            var caller = new MapCaller(Quest, $"{quest.GetProperty("kind").GetString()} {Int(id)}", null, chapters);
            found.AddRange(Names(quest).Distinct().Select(n => (n.Map, n.Field, caller)));
        }
        return found;
    }

    /// <summary>Each person of <c>data/people/placements.json</c> on their field, with their chapters.</summary>
    public static IEnumerable<(int? Map, string? Field, MapCaller Caller)> People(string json)
    {
        using var document = JsonDocument.Parse(json);
        return [.. document.RootElement.GetProperty("people").EnumerateArray().Select(p => ((int?)null,
            p.GetProperty("field").GetString(), new MapCaller(Person, p.GetProperty("name").GetString() ?? "", null,
                p.GetProperty("chapters").ValueKind == JsonValueKind.Array
                    ? [.. p.GetProperty("chapters").EnumerateArray().Select(c => c.GetInt32())] : [])))];
    }

    /// <summary>The file's JSON: format, build and source, the count by use and by chapter, then a line per map.
    /// </summary>
    public static string Write(IReadOnlyList<FailedMapUse> maps)
    {
        ArgumentNullException.ThrowIfNull(maps);
        var text = new StringBuilder("{\n");
        text.Append("  \"format\": ").Append(Int(Format)).Append(",\n");
        text.Append("  \"build\": ").Append(Str(GeometryJson.Build)).Append(",\n");
        text.Append("  \"source\": ").Append(Str(Source)).Append(",\n");
        text.Append("  \"unverified\": ").Append(Str("whether the player walks on a walkable-missing-geometry map, and " +
            "that a cutscene-stage one is only ever an event's stage, are [NEEDS VERIFICATION]")).Append(",\n");
        text.Append("  \"uses\": ").Append(Counts(maps)).Append(",\n");
        var chapters = maps.SelectMany(m => m.Chapters.Select(c => (Chapter: c, Map: m))).GroupBy(x => x.Chapter)
            .OrderBy(g => g.Key).ToList();
        text.Append("  \"chapters\": [");
        for (var i = 0; i < chapters.Count; i++)
        {
            text.Append(i == 0 ? "\n" : ",\n").Append("    {\"chapter\": ").Append(Int(chapters[i].Key))
                .Append(", \"uses\": ").Append(Counts([.. chapters[i].Select(x => x.Map)])).Append('}');
        }
        text.Append(chapters.Count == 0 ? "],\n" : "\n  ],\n");
        text.Append("  \"noChapter\": ").Append(Counts([.. maps.Where(m => m.Chapters.Count == 0)])).Append(",\n");
        text.Append("  \"maps\": [");
        for (var i = 0; i < maps.Count; i++)
        {
            var m = maps[i];
            text.Append(i == 0 ? "\n" : ",\n").Append("    {\"map\": ").Append(Int(m.Map)).Append(", \"field\": ")
                .Append(OptStr(m.Field)).Append(", \"status\": ").Append(Str(m.Status)).Append(", \"reason\": ")
                .Append(Str(m.Reason)).Append(", \"use\": ").Append(Str(m.Use)).Append(", \"chapters\": [")
                .Append(string.Join(", ", m.Chapters.Select(Int))).Append("], \"callers\": [")
                .Append(string.Join(", ", m.Callers.Select(c => "{\"kind\": " + Str(c.Kind) + ", \"source\": " +
                    Str(c.Source) + ", \"detail\": " + OptStr(c.Detail) + "}")))
                .Append("]}");
        }
        text.Append(maps.Count == 0 ? "]\n}\n" : "\n  ]\n}\n");
        return text.ToString();
    }

    /// <summary>The guidance report's lines (<see cref="GuidanceReport.WalkableNoFile"/>) from the file's JSON: a line
    /// for each map in use <see cref="Walkable"/>, with its loaders, in its first chapter when it has one.</summary>
    public static IEnumerable<GuidanceLine> Guidance(string? json)
    {
        if (json is null)
        {
            return [];
        }
        using var document = JsonDocument.Parse(json);
        return [.. document.RootElement.GetProperty("maps").EnumerateArray()
            .Where(m => m.GetProperty("use").GetString() == Walkable)
            .Select(m =>
            {
                var loaders = m.GetProperty("callers").EnumerateArray()
                    .Where(c => c.GetProperty("kind").GetString() is ScriptLoad or Travel)
                    .Select(c => c.GetProperty("source").GetString() + (c.GetProperty("detail").GetString() is { } d ? " " + d : ""))
                    .ToList();
                var chapters = m.GetProperty("chapters").EnumerateArray().Select(c => c.GetInt32()).ToList();
                return new GuidanceLine(m.GetProperty("field").GetString() ?? "no field", [m.GetProperty("map").GetInt32()],
                    chapters.Count == 0 ? null : chapters[0], GuidanceReport.WalkableNoFile,
                    $"{m.GetProperty("status").GetString()}, loaded as a field by {string.Join("; ", loaders.Take(3))}" +
                    (loaders.Count > 3 ? $" and {Int(loaders.Count - 3)} more" : ""));
            })];
    }

    private static string Counts(IReadOnlyList<FailedMapUse> maps) =>
        "{" + string.Join(", ", Uses.Select(u => Str(u) + ": " + Int(maps.Count(m => m.Use == u)))) + "}";

    // Every map id ("map": number) and field ("field": text) anywhere under an element.
    private static IEnumerable<(int? Map, string? Field)> Names(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in element.EnumerateObject())
            {
                if (property.Name == "map" && property.Value.ValueKind == JsonValueKind.Number)
                {
                    yield return (property.Value.GetInt32(), null);
                }
                else if (property.Name == "field" && property.Value.ValueKind == JsonValueKind.String)
                {
                    yield return (null, property.Value.GetString());
                }
                foreach (var inner in Names(property.Value))
                {
                    yield return inner;
                }
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var inner in element.EnumerateArray().SelectMany(Names))
            {
                yield return inner;
            }
        }
    }

    private sealed class CallerComparer : IEqualityComparer<MapCaller>
    {
        public static readonly CallerComparer Instance = new();

        public bool Equals(MapCaller? x, MapCaller? y) => x is not null && y is not null && x.Kind == y.Kind &&
            x.Source == y.Source && x.Detail == y.Detail && x.Chapters.SequenceEqual(y.Chapters);

        public int GetHashCode(MapCaller obj) => HashCode.Combine(obj.Kind, obj.Source, obj.Detail);
    }
}
