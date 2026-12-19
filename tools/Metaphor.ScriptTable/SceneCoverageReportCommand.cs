using System.Text;
using Metaphor.CpkExtract;

namespace Metaphor.ScriptTable;

/// <summary>The whole-game coverage page's command line (#1019): <c>scene-coverage --scene-list &lt;file&gt;</c> with
/// <c>--cards &lt;folder&gt;</c> (default <c>data/scene-cards</c>) and either <c>--out &lt;page.md&gt;</c> to write the page or
/// <c>--check &lt;page.md&gt;</c> to exit 1 when the page isn't what the list and cards give (stale). Reads only the
/// repository's committed files. Errors name the rule, never a local path.</summary>
public static class SceneCoverageReportCommand
{
    private const string Usage =
        "usage: script-table scene-coverage --scene-list <scene-list.json> (--out <page.md> | --check <page.md>) [--cards <folder>]\n" +
        "  --cards  the scene cards folder (default data/scene-cards under the repository).";

    private static readonly string[] AllowedFolders = ["docs", "out"];

    public static int Run(string[] args, string currentDirectory, TextWriter output, TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);
        var options = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var i = 0; i + 1 < args.Length; i += 2)
        {
            if (args[i] is not ("--scene-list" or "--out" or "--check" or "--cards") || !options.TryAdd(args[i], args[i + 1]))
            {
                error.WriteLine(Usage);
                return 2;
            }
        }
        if (args.Length % 2 != 0 || !options.TryGetValue("--scene-list", out var listPath) ||
            options.ContainsKey("--out") == options.ContainsKey("--check"))
        {
            error.WriteLine(Usage);
            return 2;
        }
        try
        {
            var root = OutputGuard.FindRepositoryRoot(currentDirectory);
            var listFile = Path.GetFullPath(listPath, currentDirectory);
            if (!File.Exists(listFile) || SceneListBuilder.ParseList(File.ReadAllText(listFile)) is not { } list)
            {
                error.WriteLine("the --scene-list file is missing or isn't a scene list this reads");
                return 2;
            }
            var cards = Path.GetFullPath(options.GetValueOrDefault("--cards") ?? Path.Combine(root, "data/scene-cards"), currentDirectory);
            var page = SceneCoverageReport.Markdown(list, SceneCoverage.Described(cards));
            if (options.TryGetValue("--check", out var checkPath))
            {
                var current = File.Exists(Path.GetFullPath(checkPath, currentDirectory))
                    ? File.ReadAllText(Path.GetFullPath(checkPath, currentDirectory)).ReplaceLineEndings("\n")
                    : null;
                if (current == page)
                {
                    output.WriteLine("the coverage page is up to date");
                    return 0;
                }
                error.WriteLine("the coverage page is stale: run scene-coverage with --out on it (docs/contributors/how-to/build-the-script-table.md)");
                return 1;
            }
            var target = Path.GetFullPath(options["--out"], currentDirectory);
            var allowed = AllowedFolders.Select(f => Path.GetFullPath(Path.Combine(root, f)))
                .FirstOrDefault(f => target.StartsWith(f + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase));
            try
            {
                OutputGuard.EnsureInside(allowed ?? throw new RefusedPathException("outside"), target);
            }
            catch (RefusedPathException)
            {
                error.WriteLine("refused: --out must be a file under the repository's docs/ or out/ folder, with no link on the way");
                return 2;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.WriteAllText(target, page, new UTF8Encoding(false));
            output.WriteLine("written to " + Path.GetRelativePath(root, target).Replace('\\', '/'));
            return 0;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            error.WriteLine($"could not read or write a file ({e.GetType().Name})");
            return 1;
        }
    }
}
