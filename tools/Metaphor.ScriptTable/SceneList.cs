using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace Metaphor.ScriptTable;

/// <summary>A story event that plays scenes, as <c>tools/Metaphor.StoryFlags --events</c> writes it
/// (<c>story-events.json</c>, docs/findings/story-events-from-scripts-static.md): its field and the flags it needs on
/// and sets, by number.</summary>
public sealed record SceneEventRef(string? Field, IReadOnlyList<int> Needs, IReadOnlyList<int> Sets, IReadOnlyList<string> Scenes);

/// <summary>One scene of the whole-game list (#1019): an in-engine event (<c>COMMON/event/*.EVT</c>) or a pre-rendered
/// movie (a <c>.usm</c>). Ids and numbers only: no dialogue or text.</summary>
/// <param name="Scene">The scene id: the EVT's or the movie's file name without its extension.</param>
/// <param name="Kind"><c>event</c> or <c>movie</c>.</param>
/// <param name="Folder">A movie's folder under <c>COMMON/movie/</c> (<c>event</c>, <c>common</c>...); null for an event.</param>
/// <param name="Series">The id's first part (<c>e01</c>, <c>q27</c>, <c>f60</c>...).</param>
/// <param name="Chapter">The chapter (data/objectives/chapters.json), or null when no event placing the scene shows one.</param>
/// <param name="ChapterBasis"><c>flag</c> (an event that plays it needs or sets a story progress flag of the chapter) or
/// <c>field</c> (no flag, but every flagged event on its field is in one chapter) or <c>series</c> (an <c>eNN</c>
/// scene between two scenes of its series, in id order, that are in one chapter: inferred, <c>[NEEDS VERIFICATION]</c>);
/// null with no chapter.</param>
/// <param name="Fields">The fields of the events that play it, sorted.</param>
/// <param name="Maps">The map numbers of those fields (<c>data/fields/maps/index.json</c>), sorted.</param>
/// <param name="Frames">An event's length in frames (its EVT header); null for a movie.</param>
/// <param name="FrameRate">An event's frames per second; null for a movie.</param>
/// <param name="Seconds">An event's length in seconds to a tenth; null for a movie, whose length the files here don't
/// give <c>[NEEDS VERIFICATION]</c>.</param>
public sealed record SceneListEntry(
    string Scene, string Kind, string? Folder, string Series, int? Chapter, string? ChapterBasis, IReadOnlyList<string> Fields,
    IReadOnlyList<int> Maps, int? Frames, int? FrameRate, double? Seconds);

/// <summary>The whole-game scene list (#1019, #1013): every event and movie in the game files, with the chapter it
/// belongs to and where it plays. The EVT header layout is docs/findings/event-and-scene-data-static.md's (game build
/// 548ddc95…); chapters come from the story flag graph's progress flags
/// (docs/findings/chapters-whole-game-static.md).</summary>
public static class SceneListBuilder
{
    /// <summary>The build the layouts were checked on.</summary>
    public const string GameBuild = "548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504";

    private const string MovieFolder = "COMMON/movie/";

    /// <summary>The chapter a flag belongs to: the last chapter whose start is at or below it; null before the first.</summary>
    public static int? ChapterOfFlag(int flag, IReadOnlyList<(int Chapter, int Start)> chapters)
    {
        ArgumentNullException.ThrowIfNull(chapters);
        int? found = null;
        foreach (var (chapter, start) in chapters.OrderBy(c => c.Start))
        {
            if (flag >= start)
            {
                found = chapter;
            }
        }
        return found;
    }

    /// <summary>Each scene's chapter and basis. An event's chapter is that of the highest progress flag it needs on (flags
    /// stay set, so the newest is the step it waits for), else the lowest it sets; a scene's, the earliest of its events.
    /// A scene with no such event takes its field's chapter when every flagged event on that field is in one; an
    /// <c>eNN</c> scene still without one takes the chapter its neighbours in id order share (<paramref name="allScenes"/>
    /// holds every scene id).</summary>
    public static IReadOnlyDictionary<string, (int Chapter, string Basis)> Chapters(
        IReadOnlyList<SceneEventRef> events, IReadOnlySet<int> progress, IReadOnlyList<(int Chapter, int Start)> chapters,
        IEnumerable<string> allScenes)
    {
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(allScenes);
        ArgumentNullException.ThrowIfNull(progress);
        ArgumentNullException.ThrowIfNull(chapters);
        var eventChapters = events.Select(e =>
        {
            var needs = e.Needs.Where(progress.Contains).ToList();
            var sets = e.Sets.Where(progress.Contains).ToList();
            var flag = needs.Count > 0 ? needs.Max() : sets.Count > 0 ? sets.Min() : (int?)null;
            return flag is { } f ? ChapterOfFlag(f, chapters) : null;
        }).ToList();
        var result = new Dictionary<string, (int, string)>(StringComparer.Ordinal);
        var pending = new Dictionary<string, (int, string)>(StringComparer.Ordinal);
        for (var i = 0; i < events.Count; i++)
        {
            if (eventChapters[i] is not { } chapter)
            {
                continue;
            }
            foreach (var scene in events[i].Scenes)
            {
                if (!result.TryGetValue(scene, out var known) || chapter < known.Item1)
                {
                    result[scene] = (chapter, "flag");
                }
            }
        }
        var fieldChapters = new Dictionary<string, HashSet<int>>(StringComparer.Ordinal);
        for (var i = 0; i < events.Count; i++)
        {
            if (eventChapters[i] is { } chapter && events[i].Field is { } field)
            {
                if (!fieldChapters.TryGetValue(field, out var set))
                {
                    fieldChapters[field] = set = [];
                }
                set.Add(chapter);
            }
        }
        for (var i = 0; i < events.Count; i++)
        {
            if (events[i].Field is { } field && fieldChapters.TryGetValue(field, out var set) && set.Count == 1)
            {
                foreach (var scene in events[i].Scenes.Where(s => !result.ContainsKey(s)))
                {
                    result[scene] = (set.Single(), "field");
                }
            }
        }
        foreach (var series in allScenes.Distinct(StringComparer.Ordinal).Where(IsStorySeries)
                     .GroupBy(s => s.Split('_')[0], StringComparer.Ordinal))
        {
            var ordered = series.Order(StringComparer.Ordinal).ToList();
            for (var i = 0; i < ordered.Count; i++)
            {
                if (result.ContainsKey(ordered[i]))
                {
                    continue;
                }
                var before = ordered.Take(i).Reverse().Where(result.ContainsKey).Select(s => result[s].Item1).Cast<int?>().FirstOrDefault();
                var after = ordered.Skip(i + 1).Where(result.ContainsKey).Select(s => result[s].Item1).Cast<int?>().FirstOrDefault();
                if (before is not null && before == after)
                {
                    pending[ordered[i]] = (before.Value, "series");
                }
            }
        }
        foreach (var (scene, value) in pending)
        {
            result[scene] = value;
        }
        return result;
    }

    private static bool IsStorySeries(string scene) =>
        scene.Length > 3 && scene[0] == 'e' && char.IsAsciiDigit(scene[1]) && char.IsAsciiDigit(scene[2]) && scene[3] == '_';

    /// <summary>The list, in id order (events before movies on one id).</summary>
    public static IReadOnlyList<SceneListEntry> Build(
        IGameFiles files, IReadOnlyList<SceneEventRef> events, IReadOnlySet<int> progress,
        IReadOnlyList<(int Chapter, int Start)> chapters, IReadOnlyDictionary<string, int> fieldMaps)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(fieldMaps);
        var evtPaths = new Dictionary<string, string>(StringComparer.Ordinal);
        var movies = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var path in files.Paths.Order(StringComparer.Ordinal))
        {
            if (path.StartsWith(ScriptTableBuilder.EventFolder, StringComparison.Ordinal) &&
                ScriptTableBuilder.SceneOf(path, ".EVT") is { } evt)
            {
                evtPaths.TryAdd(evt, path);
            }
            else if (path.StartsWith(MovieFolder, StringComparison.Ordinal) &&
                     ScriptTableBuilder.SceneOf(path, ".usm") is { } movie)
            {
                var rest = path[MovieFolder.Length..];
                movies.TryAdd(movie, rest.Contains('/', StringComparison.Ordinal) ? rest[..rest.IndexOf('/', StringComparison.Ordinal)] : "");
            }
        }
        var read = files.Read([.. evtPaths.Values]);
        var chapterOf = Chapters(events, progress, chapters, evtPaths.Keys.Concat(movies.Keys));
        var fieldsOf = new Dictionary<string, SortedSet<string>>(StringComparer.Ordinal);
        foreach (var e in events.Where(e => e.Field is not null))
        {
            foreach (var scene in e.Scenes)
            {
                if (!fieldsOf.TryGetValue(scene, out var set))
                {
                    fieldsOf[scene] = set = new SortedSet<string>(StringComparer.Ordinal);
                }
                set.Add(e.Field!);
            }
        }
        SceneListEntry Entry(string id, string kind, EvtHeader? header, string? folder = null)
        {
            var fields = fieldsOf.TryGetValue(id, out var set) ? [.. set] : Array.Empty<string>();
            var maps = fields.Where(fieldMaps.ContainsKey).Select(f => fieldMaps[f]).Distinct().Order().ToArray();
            var chapter = chapterOf.TryGetValue(id, out var found) ? found : ((int, string)?)null;
            return new SceneListEntry(
                id, kind, folder, id.Split('_')[0], chapter?.Item1, chapter?.Item2, fields, maps, header?.Frames, header?.FrameRate,
                header is { FrameRate: > 0 } h ? Math.Round(10.0 * h.Frames / h.FrameRate) / 10.0 : null);
        }
        var entries = new List<SceneListEntry>();
        foreach (var (id, path) in evtPaths)
        {
            entries.Add(Entry(id, "event", read.TryGetValue(path, out var bytes) ? EvtTimeline.Header(bytes) : null));
        }
        entries.AddRange(movies.Select(m => Entry(m.Key, "movie", null, m.Value)));
        return [.. entries.OrderBy(e => e.Scene, StringComparer.Ordinal).ThenBy(e => e.Kind, StringComparer.Ordinal)];
    }

    /// <summary>The events that play scenes and the story-progress flag numbers (flags named <c>SNR_PROGRESS*</c>); null when
    /// <paramref name="json"/> isn't a <c>story-events.json</c> this reads.</summary>
    public static (IReadOnlyList<SceneEventRef> Events, IReadOnlySet<int> Progress)? ParseEvents(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            var progress = root.GetProperty("flags").EnumerateObject()
                .Where(p => (p.Value.GetString() ?? "").StartsWith("SNR_PROGRESS", StringComparison.Ordinal))
                .Select(p => Flag(p.Name)).ToHashSet();
            var events = root.GetProperty("events").EnumerateArray()
                .Select(e => new SceneEventRef(
                    e.GetProperty("field").ValueKind == JsonValueKind.String ? e.GetProperty("field").GetString() : null,
                    [.. e.GetProperty("needs").EnumerateArray().Select(f => Flag(f.GetString()!))],
                    [.. e.GetProperty("sets").EnumerateArray().Select(f => Flag(f.GetString()!))],
                    [.. e.GetProperty("scenes").EnumerateArray().Select(s => s.GetString()!)]))
                .Where(e => e.Scenes.Count > 0).ToList();
            return (events, progress);
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            return null;
        }
    }

    /// <summary>The chapters' numbers and start flags from <c>data/objectives/chapters.json</c>; null when it isn't that.
    /// </summary>
    public static IReadOnlyList<(int Chapter, int Start)>? ParseChapters(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            return [.. document.RootElement.GetProperty("chapters").EnumerateArray()
                .Select(c => (c.GetProperty("chapter").GetInt32(), Flag(c.GetProperty("starts").GetString()!)))];
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            return null;
        }
    }

    /// <summary>Field to map number from <c>data/fields/maps/index.json</c>; null when it isn't that.</summary>
    public static IReadOnlyDictionary<string, int>? ParseFieldMaps(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var maps = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var m in document.RootElement.GetProperty("maps").EnumerateArray())
            {
                if (m.GetProperty("field").ValueKind == JsonValueKind.String)
                {
                    maps.TryAdd(m.GetProperty("field").GetString()!, m.GetProperty("map").GetInt32());
                }
            }
            return maps;
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            return null;
        }
    }

    /// <summary>The scenes of a committed list; null when <paramref name="json"/> isn't one.</summary>
    public static IReadOnlyList<SceneListEntry>? ParseList(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            return [.. document.RootElement.GetProperty("scenes").EnumerateArray().Select(s => new SceneListEntry(
                s.GetProperty("scene").GetString()!, s.GetProperty("kind").GetString()!,
                s.TryGetProperty("folder", out var folder) ? folder.GetString() : null, s.GetProperty("series").GetString()!,
                Int(s, "chapter"), s.TryGetProperty("chapterBasis", out var b) ? b.GetString() : null,
                [.. s.GetProperty("fields").EnumerateArray().Select(f => f.GetString()!)],
                [.. s.GetProperty("maps").EnumerateArray().Select(m => m.GetInt32())],
                Int(s, "frames"), Int(s, "frameRate"),
                s.TryGetProperty("seconds", out var sec) && sec.ValueKind == JsonValueKind.Number ? sec.GetDouble() : null))];
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            return null;
        }
    }

    private static int? Int(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt32() : null;

    private static int Flag(string text) =>
        int.Parse(text.StartsWith("0x", StringComparison.Ordinal) ? text[2..] : text, NumberStyles.HexNumber, CultureInfo.InvariantCulture);

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.Never,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>The list as JSON, with the build it was read on: one line per scene, so a diff reads by scene.</summary>
    public static string ToJson(IReadOnlyList<SceneListEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var compact = new JsonSerializerOptions(Json) { WriteIndented = false };
        var head = JsonSerializer.Serialize(new
        {
            generatedBy = "tools/Metaphor.ScriptTable scene-list",
            build = GameBuild,
            sources = "docs/findings/cutscene-scene-list-static.md",
        }, compact);
        return head[..^1] + ",\"scenes\":[\n" + string.Join(",\n", entries.Select(e => JsonSerializer.Serialize(e, compact))) + "\n]}\n";
    }
}
