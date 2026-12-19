using System.Text;
using Metaphor.CpkExtract;

namespace Metaphor.ScriptTable;

/// <summary>The whole-game scene list's command line (#1019): <c>scene-list --story-events &lt;story-events.json&gt;
/// --out &lt;file.json&gt;</c>, with <c>--chapters</c> (default <c>data/objectives/chapters.json</c>), <c>--maps</c>
/// (default <c>data/fields/maps/index.json</c>) and the script table's <c>--game</c> or <c>--extracted</c>. Ids,
/// numbers and frames only, so the output can be committed. Errors name the rule, never a local path.</summary>
public static class SceneListCommand
{
    private const string Usage =
        "usage: script-table scene-list --story-events <story-events.json> --out <file.json> [--game <folder> | --extracted <folder>]\n" +
        "                               [--chapters <chapters.json>] [--maps <maps/index.json>]\n" +
        "  --story-events  tools/Metaphor.StoryFlags --events' story-events.json (git-ignored out/sf/).\n" +
        "  --out           the list, under the repository's data/ or out/ (data/scenes/scene-list.json).";

    private static readonly string[] AllowedFolders = ["data", "out"];

    public static int Run(string[] args, Func<string, string?> environment, string currentDirectory, TextWriter output, TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);
        var options = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var i = 0; i + 1 < args.Length; i += 2)
        {
            if (args[i] is not ("--story-events" or "--out" or "--game" or "--extracted" or "--chapters" or "--maps") ||
                !options.TryAdd(args[i], args[i + 1]))
            {
                error.WriteLine(Usage);
                return 2;
            }
        }
        if (args.Length % 2 != 0 || !options.TryGetValue("--story-events", out var eventsPath) ||
            !options.TryGetValue("--out", out var outPath) || (options.ContainsKey("--game") && options.ContainsKey("--extracted")))
        {
            error.WriteLine(Usage);
            return 2;
        }
        try
        {
            var root = OutputGuard.FindRepositoryRoot(currentDirectory);
            var target = Path.GetFullPath(outPath, currentDirectory);
            var allowed = AllowedFolders.Select(f => Path.GetFullPath(Path.Combine(root, f)))
                .FirstOrDefault(f => target.StartsWith(f + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase));
            try
            {
                OutputGuard.EnsureInside(allowed ?? throw new RefusedPathException("outside"), target);
            }
            catch (RefusedPathException)
            {
                error.WriteLine("refused: --out must be a file under the repository's data/ or out/ folder, with no link on the way");
                return 2;
            }
            var eventsFile = Path.GetFullPath(eventsPath, currentDirectory);
            var chaptersFile = Path.GetFullPath(options.GetValueOrDefault("--chapters") ?? Path.Combine(root, "data/objectives/chapters.json"), currentDirectory);
            var mapsFile = Path.GetFullPath(options.GetValueOrDefault("--maps") ?? Path.Combine(root, "data/fields/maps/index.json"), currentDirectory);
            if (!File.Exists(eventsFile) || SceneListBuilder.ParseEvents(File.ReadAllText(eventsFile)) is not { } story)
            {
                error.WriteLine("the --story-events file is missing or isn't a story-events.json this reads");
                return 2;
            }
            if (!File.Exists(chaptersFile) || SceneListBuilder.ParseChapters(File.ReadAllText(chaptersFile)) is not { } chapters)
            {
                error.WriteLine("the --chapters file is missing or isn't a chapters.json this reads");
                return 2;
            }
            if (!File.Exists(mapsFile) || SceneListBuilder.ParseFieldMaps(File.ReadAllText(mapsFile)) is not { } maps)
            {
                error.WriteLine("the --maps file is missing or isn't a map index this reads");
                return 2;
            }
            return ScriptTableCommand.WithFiles(
                options.GetValueOrDefault("--game"), options.GetValueOrDefault("--extracted"), environment, currentDirectory, error,
                files =>
                {
                    var list = SceneListBuilder.Build(files, story.Events, story.Progress, chapters, maps);
                    Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                    File.WriteAllText(target, SceneListBuilder.ToJson(list), new UTF8Encoding(false));
                    output.WriteLine(
                        $"scenes {list.Count}: events {list.Count(e => e.Kind == "event")}, movies {list.Count(e => e.Kind == "movie")}; " +
                        $"with a chapter {list.Count(e => e.Chapter is not null)}");
                    output.WriteLine("written to " + Path.GetRelativePath(root, target).Replace('\\', '/'));
                    return 0;
                });
        }
        catch (RefusedPathException refused)
        {
            error.WriteLine("refused: " + refused.Message);
            return 2;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            error.WriteLine($"could not read or write a file ({e.GetType().Name})");
            return 1;
        }
    }
}
