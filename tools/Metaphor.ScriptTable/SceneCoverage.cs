using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Metaphor.ScriptTable;

/// <summary>One chapter's scenes as the scene index lists them (<c>data/scenes/chapter1-scenes.json</c>).</summary>
/// <param name="Chapter">The chapter's name, from its index file's (<c>chapter1-scenes.json</c> is <c>1</c>).</param>
/// <param name="Scenes">The scene ids, in the index's order.</param>
public sealed record ChapterScenes(string Chapter, IReadOnlyList<string> Scenes);

/// <summary>The cutscene description coverage report (#1019): per chapter, the scenes in the game data (the scene
/// index, #1619) against the scenes the mod has a description for (the scene cards, ADR 0027). Ids and counts only.
/// </summary>
public static partial class SceneCoverage
{
    /// <summary>The chapter an index file is for: the number in <c>chapter&lt;n&gt;-scenes.json</c>, else the file's
    /// name without its extension.</summary>
    public static string ChapterOf(string indexPath)
    {
        var name = Path.GetFileNameWithoutExtension(indexPath);
        var match = ChapterName().Match(name);
        return match.Success ? match.Groups[1].Value : name;
    }

    /// <summary>The scene ids in a scene index's JSON; null when it isn't an index (no <c>scenes</c> array).</summary>
    public static IReadOnlyList<string>? ParseIndex(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object ||
                !document.RootElement.TryGetProperty("scenes", out var scenes) || scenes.ValueKind != JsonValueKind.Array)
            {
                return null;
            }
            return
            [
                .. scenes.EnumerateArray()
                    .Where(scene => scene.ValueKind == JsonValueKind.Object)
                    .Select(scene => scene.TryGetProperty("scene", out var id) && id.ValueKind == JsonValueKind.String ? id.GetString() : null)
                    .OfType<string>(),
            ];
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>The scenes described under <paramref name="cardsFolder"/>, laid out as the mod reads them
    /// (<c>&lt;scene&gt;/scene-card.json</c>): a card counts when at least one entry has a <c>type</c> and a <c>brief</c>
    /// or <c>full</c> text, as the mod plays it. Its scene is its <c>scene</c> field, else its folder's name. None when the folder is missing; a file that
    /// isn't JSON counts as no description.</summary>
    public static IReadOnlySet<string> Described(string cardsFolder)
    {
        var described = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (!Directory.Exists(cardsFolder))
        {
            return described;
        }
        foreach (var folder in Directory.EnumerateDirectories(cardsFolder))
        {
            var file = Path.Combine(folder, "scene-card.json");
            if (File.Exists(file) && CardScene(File.ReadAllText(file), Path.GetFileName(folder)) is { } scene)
            {
                described.Add(scene);
            }
        }
        return described;
    }

    /// <summary>The scene a card describes, or null when it has no entry with text or isn't JSON.</summary>
    public static string? CardScene(string json, string folderScene)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("entries", out var entries) ||
                entries.ValueKind != JsonValueKind.Array || !entries.EnumerateArray().Any(HasText))
            {
                return null;
            }
            return root.TryGetProperty("scene", out var scene) && scene.ValueKind == JsonValueKind.String &&
                   !string.IsNullOrWhiteSpace(scene.GetString()) ? scene.GetString()! : folderScene;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>The report: per chapter, its scene count, how many are described with the share, and the ids not yet
    /// described; then any described scene no chapter lists.</summary>
    public static string Report(IReadOnlyList<ChapterScenes> chapters, IReadOnlySet<string> described)
    {
        ArgumentNullException.ThrowIfNull(chapters);
        ArgumentNullException.ThrowIfNull(described);
        var report = new StringBuilder();
        var listed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var chapter in chapters)
        {
            var scenes = chapter.Scenes.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            listed.UnionWith(scenes);
            var done = scenes.Count(described.Contains);
            var share = scenes.Count == 0 ? 0 : (int)Math.Floor(100.0 * done / scenes.Count);
            report.Append(CultureInfo.InvariantCulture,
                $"chapter {chapter.Chapter}: {scenes.Count} scenes in the game data, {done} described ({share}%)").AppendLine();
            var missing = scenes.Where(scene => !described.Contains(scene)).ToList();
            if (missing.Count > 0)
            {
                report.Append("  not described: ").AppendJoin(' ', missing).AppendLine();
            }
        }
        var stray = described.Where(scene => !listed.Contains(scene)).Order(StringComparer.OrdinalIgnoreCase).ToList();
        if (stray.Count > 0)
        {
            report.Append(CultureInfo.InvariantCulture, $"described, in no chapter's index: {stray.Count}: ")
                .AppendJoin(' ', stray).AppendLine();
        }
        return report.ToString();
    }

    // As the mod's SceneCards.Entry: an entry plays only with a type and a brief or full text.
    private static bool HasText(JsonElement entry) =>
        entry.ValueKind == JsonValueKind.Object && Text(entry, "type") &&
        (Text(entry, "brief") || Text(entry, "full"));

    private static bool Text(JsonElement entry, string name) =>
        entry.TryGetProperty(name, out var text) && text.ValueKind == JsonValueKind.String &&
        !string.IsNullOrWhiteSpace(text.GetString());

    [GeneratedRegex(@"^chapter(\d+)-scenes$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex ChapterName();
}
