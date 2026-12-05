using System.Text;
using System.Text.RegularExpressions;
using Metaphor.CpkExtract;

namespace Metaphor.ScriptTable;

/// <summary>The scene index's command line (#1619 item 5): <c>scene-index --story-graph &lt;story-graph.json&gt;</c>
/// with the script table's <c>--game</c>, <c>--extracted</c>, <c>--lang</c> and <c>--scenes</c>, writing the index to
/// <c>--out</c>, a file under the repository's <c>data/</c> or <c>out/</c>. Ids, counts and frames only, so the
/// output can be committed. Errors name the rule, never a local path.</summary>
public static class SceneIndexCommand
{
    private const string Usage =
        "usage: script-table scene-index --story-graph <file> --out <file.json> [--game <folder> | --extracted <folder>]\n" +
        "                                [--lang EN] [--scenes e00_*,e01_*]\n" +
        "  --story-graph  tools/Metaphor.StoryFlags's story-graph.json; every scene its nodes play is indexed.\n" +
        "  --out          the index file, under the repository's data/ or out/ (data/scenes/chapter1-scenes.json).\n" +
        "  --scenes       EVT scene ids to add, comma-separated, * and ? as wildcards.";

    public static int Run(string[] args, Func<string, string?> environment, string currentDirectory, TextWriter output, TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);
        var options = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var i = 0; i + 1 < args.Length; i += 2)
        {
            if (args[i] is not ("--story-graph" or "--out" or "--game" or "--extracted" or "--lang" or "--scenes") ||
                !options.TryAdd(args[i], args[i + 1]))
            {
                error.WriteLine(Usage);
                return 2;
            }
        }
        var language = options.GetValueOrDefault("--lang") ?? "EN";
        if (args.Length % 2 != 0 || !options.TryGetValue("--story-graph", out var graphPath) || !options.TryGetValue("--out", out var outPath) ||
            (options.ContainsKey("--game") && options.ContainsKey("--extracted")) ||
            language.Length == 0 || !language.All(c => char.IsAsciiLetterOrDigit(c) || c == '-'))
        {
            error.WriteLine(Usage);
            return 2;
        }
        try
        {
            var root = OutputGuard.FindRepositoryRoot(currentDirectory);
            var target = Path.GetFullPath(outPath, currentDirectory);
            // Only data/ (committed derived data) or out/ (git-ignored), so it can't overwrite source or settings.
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
            var graphFile = Path.GetFullPath(graphPath, currentDirectory);
            if (!File.Exists(graphFile) || SceneIndexBuilder.ParseGraph(File.ReadAllText(graphFile)) is not { } graph)
            {
                error.WriteLine("the --story-graph file is missing or isn't a story graph this reads");
                return 2;
            }
            var scenes = options.TryGetValue("--scenes", out var patterns) ? SceneFilter.Parse(patterns) : null;
            return ScriptTableCommand.WithFiles(
                options.GetValueOrDefault("--game"), options.GetValueOrDefault("--extracted"), environment, currentDirectory, error,
                files =>
                {
                    var index = SceneIndexBuilder.Build(files, language, scenes, graph);
                    Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                    File.WriteAllText(target, SceneIndexBuilder.ToJson(index), new UTF8Encoding(false));
                    output.WriteLine($"scenes {index.Count}, with an EVT {index.Count(e => e.Evt)}, camera sets {index.Sum(e => e.CameraCuts ?? 0)}");
                    output.WriteLine("written to " + Path.GetRelativePath(root, target).Replace('\\', '/'));
                    return 0;
                });
        }
        catch (RefusedPathException refused)
        {
            error.WriteLine("refused: " + refused.Message);
            return 2;
        }
        catch (RegexMatchTimeoutException)
        {
            error.WriteLine("a --scenes pattern took too long to match");
            return 2;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            error.WriteLine($"could not read or write a file ({e.GetType().Name})");
            return 1;
        }
    }

    private static readonly string[] AllowedFolders = ["data", "out"];
}
