using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Metaphor.ScriptTable;

/// <summary>One node of the story flag graph (<c>tools/Metaphor.StoryFlags</c>'s <c>story-graph.json</c>, #1619 item
/// 3): its place in story order, id, the flags it needs on and off, sets and clears, and the scenes it plays.</summary>
public sealed record StoryNode(
    int Order, string Id, IReadOnlyList<string> Needs, IReadOnlyList<string> NeedsOff, IReadOnlyList<string> Sets,
    IReadOnlyList<string> Clears, IReadOnlyList<string> Scenes);

/// <summary>A scene object the index lists: its object id and resource ids.</summary>
public sealed record SceneActor([property: JsonPropertyName("object")] int ObjectId, int Resource, int Sub, int Minor);

/// <summary>One scene of the index. <paramref name="Order"/> is the first story graph node that plays it (null when
/// none does); the EVT fields are null for a scene with no readable EVT. Ids, counts and frames only: no game text.
/// </summary>
public sealed record SceneEntry(
    string Scene, int? Order, IReadOnlyList<string> Nodes, bool Evt, int? Frames, int? FrameRate,
    IReadOnlyList<string> Speakers, IReadOnlyList<SceneActor> Characters, IReadOnlyList<SceneActor> Models,
    int? Messages, int? CameraCuts, IReadOnlyList<int> CameraFrames, IReadOnlyDictionary<string, int> Commands,
    IReadOnlyList<string> Needs, IReadOnlyList<string> NeedsOff, IReadOnlyList<string> Sets, IReadOnlyList<string> Clears);

/// <summary>The scene index (#1619 item 5, #1563): per scene, its length, frame rate, speakers, characters (objects of
/// type <c>0x01000101</c>) and other models (<c>0x00040101</c>), how many of each command, its camera sets
/// (<c>CSD_</c>) and lines (<c>Msg_</c>), and the story flags of the graph nodes that play it. The layouts are
/// docs/findings/event-and-scene-data-static.md's and docs/findings/csd-camera-set-static.md's (game build
/// 548ddc95…).</summary>
public static class SceneIndexBuilder
{
    /// <summary>Object type of a character (docs/findings/event-and-scene-data-static.md).</summary>
    public const int CharacterType = 0x01000101;

    /// <summary>Object type of the other animated models (docs/findings/csd-camera-set-static.md).</summary>
    public const int ModelType = 0x00040101;

    /// <summary>The graph's nodes, or null when <paramref name="json"/> isn't a graph this reads.</summary>
    public static IReadOnlyList<StoryNode>? ParseGraph(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            if (!document.RootElement.TryGetProperty("nodes", out var nodes) || nodes.ValueKind != JsonValueKind.Array)
            {
                return null;
            }
            return [.. nodes.EnumerateArray().Select(n => new StoryNode(
                n.GetProperty("order").GetInt32(), n.GetProperty("id").GetString() ?? throw new FormatException(),
                Strings(n, "needs"), Strings(n, "needsOff"), Strings(n, "sets"), Strings(n, "clears"), Strings(n, "scenes")))];
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            return null;
        }
    }

    private static string[] Strings(JsonElement node, string name) =>
        [.. node.GetProperty(name).EnumerateArray().Select(e => e.GetString() ?? throw new FormatException())];

    /// <summary>Indexes every scene a graph node plays and, when <paramref name="scenes"/> is given, every EVT scene it
    /// keeps; in story order, then by id.</summary>
    public static IReadOnlyList<SceneEntry> Build(
        IGameFiles files, string language, SceneFilter? scenes, IReadOnlyList<StoryNode> graph)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(graph);
        var evts = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var path in files.Paths.Order(StringComparer.Ordinal))
        {
            if (path.StartsWith(ScriptTableBuilder.EventFolder, StringComparison.Ordinal) &&
                ScriptTableBuilder.SceneOf(path, ".EVT") is { } evt)
            {
                evts.TryAdd(evt, path);
            }
        }
        var byScene = new Dictionary<string, List<StoryNode>>(StringComparer.Ordinal);
        foreach (var node in graph.OrderBy(n => n.Order))
        {
            foreach (var scene in node.Scenes)
            {
                if (!byScene.TryGetValue(scene, out var list))
                {
                    byScene[scene] = list = [];
                }
                list.Add(node);
            }
        }
        var ids = byScene.Keys.Union(scenes is null ? [] : evts.Keys.Where(scenes.Keeps)).ToList();
        if (ids.Count == 0)
        {
            return [];
        }
        // The ids hold no * or ?, so each pattern keeps its own scene only.
        var filter = SceneFilter.Parse(string.Join(',', ids));
        var speakers = ScriptTableBuilder.Build(files, language, filter).Rows
            .GroupBy(r => r.Scene, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<string>)[.. g.Select(r => r.SpeakerId).OfType<string>().Where(s => s.Length > 0).Distinct()], StringComparer.Ordinal);
        var read = files.Read([.. ids.Select(evts.GetValueOrDefault).OfType<string>()]);
        var entries = new List<SceneEntry>();
        foreach (var id in ids)
        {
            var nodes = byScene.GetValueOrDefault(id) ?? [];
            var bytes = evts.TryGetValue(id, out var path) && read.TryGetValue(path, out var b) ? b : null;
            var header = bytes is null ? null : EvtTimeline.Header(bytes);
            var objects = bytes is null ? null : EvtTimeline.Objects(bytes);
            var commands = bytes is null ? null : EvtTimeline.Commands(bytes);
            var cameras = bytes is null ? null : EvtTimeline.Cameras(bytes);
            var evt = header is not null && objects is not null && commands is not null && cameras is not null;
            entries.Add(new(
                id, nodes.Count > 0 ? nodes[0].Order : null, [.. nodes.Select(n => n.Id)], evt,
                evt ? header!.Value.Frames : null, evt ? header!.Value.FrameRate : null,
                speakers.GetValueOrDefault(id) ?? [], evt ? Actors(objects!, CharacterType) : [],
                evt ? Actors(objects!, ModelType) : [],
                evt ? commands!.Count(c => c.Code == "Msg_") : null, evt ? cameras!.Count : null,
                evt ? [.. cameras!.Select(c => c.StartFrame)] : [],
                evt ? commands!.GroupBy(c => c.Code, StringComparer.Ordinal).OrderBy(g => g.Key, StringComparer.Ordinal)
                    .ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal) : new Dictionary<string, int>(),
                Flags(nodes, n => n.Needs), Flags(nodes, n => n.NeedsOff), Flags(nodes, n => n.Sets), Flags(nodes, n => n.Clears)));
        }
        return [.. entries.OrderBy(e => e.Order ?? int.MaxValue).ThenBy(e => e.Scene, StringComparer.Ordinal)];
    }

    private static SceneActor[] Actors(IReadOnlyList<EvtObject> objects, int type) =>
        [.. objects.Where(o => o.Type == type).Select(o => new SceneActor(o.Id, o.Resource, o.ResourceSub, o.ResourceMinor))];

    // The flags of every node playing the scene, once each, by number.
    private static string[] Flags(List<StoryNode> nodes, Func<StoryNode, IReadOnlyList<string>> pick) =>
        [.. nodes.SelectMany(pick).Distinct(StringComparer.Ordinal)
            .OrderBy(f => f.Length > 2 && int.TryParse(f.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var n) ? n : int.MaxValue)
            .ThenBy(f => f, StringComparer.Ordinal)];

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>The index as JSON, with the build its layouts were checked on.</summary>
    public static string ToJson(IReadOnlyList<SceneEntry> entries) =>
        JsonSerializer.Serialize(new
        {
            generatedBy = "tools/Metaphor.ScriptTable scene-index",
            layoutsCheckedOn = "548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504",
            finding = "docs/findings/csd-camera-set-static.md",
            scenes = entries,
        }, Json).ReplaceLineEndings("\n") + "\n";
}
