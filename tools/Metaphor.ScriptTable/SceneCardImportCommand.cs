using System.Text;
using Metaphor.CpkExtract;

namespace Metaphor.ScriptTable;

/// <summary>The scene card import's command line (#2493): <c>scene-cards --from &lt;export folder&gt;</c> with
/// <c>--out &lt;folder&gt;</c> (default <c>data/scene-cards</c>). Every <c>&lt;scene&gt;/scene-card.json</c> under the export
/// folder is trimmed (<see cref="SceneCardImport"/>) and replaces that scene's card; other scenes' cards stay. One bad
/// card and nothing is written. Prints scene ids only: never a description, never a local path.</summary>
public static class SceneCardImportCommand
{
    private const string FileName = "scene-card.json";

    private const string Usage =
        "usage: script-table scene-cards --from <export folder> [--out <folder>]\n" +
        "  --from  gpu-fleet's export, <scene>/scene-card.json (schema scene-card-v2).\n" +
        "  --out   the cards the mod ships (default data/scene-cards), under the repository's data/ or out/.";

    private static readonly string[] AllowedFolders = ["data", "out"];

    public static int Run(string[] args, string currentDirectory, TextWriter output, TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);
        var options = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var i = 0; i + 1 < args.Length; i += 2)
        {
            if (args[i] is not ("--from" or "--out") || !options.TryAdd(args[i], args[i + 1]))
            {
                error.WriteLine(Usage);
                return 2;
            }
        }
        if (args.Length % 2 != 0 || !options.TryGetValue("--from", out var from))
        {
            error.WriteLine(Usage);
            return 2;
        }
        try
        {
            var root = OutputGuard.FindRepositoryRoot(currentDirectory);
            var target = Path.GetFullPath(options.GetValueOrDefault("--out") ?? Path.Combine(root, "data", "scene-cards"), currentDirectory);
            var allowed = AllowedFolders.Select(folder => Path.GetFullPath(Path.Combine(root, folder)))
                .FirstOrDefault(folder => target.StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase));
            var source = Path.GetFullPath(from, currentDirectory);
            var scenes = !Directory.Exists(source) ? [] : Directory.EnumerateDirectories(source)
                .Select(folder => Path.GetFileName(folder))
                .Where(scene => File.Exists(Path.Combine(source, scene, FileName)))
                .Order(StringComparer.Ordinal).ToList();
            if (scenes.Count == 0)
            {
                error.WriteLine($"no <scene>/{FileName} under the --from folder");
                return 2;
            }

            var cards = new List<(string Scene, string File, string Text)>();
            var bad = false;
            foreach (var scene in scenes)
            {
                var file = Path.Combine(target, scene, FileName);
                OutputGuard.EnsureInside(allowed ?? throw new RefusedPathException("--out must be under the repository's data/ or out/ folder"), file);
                try
                {
                    cards.Add((scene, file, SceneCardImport.Trim(File.ReadAllText(Path.Combine(source, scene, FileName)), scene,
                        entry => output.WriteLine($"{scene}: left out {entry}, a type the mod doesn't play"))));
                }
                catch (FormatException problem)
                {
                    error.WriteLine($"{scene}: {problem.Message}");
                    bad = true;
                }
            }
            if (bad)
            {
                error.WriteLine("nothing was written");
                return 1;
            }
            foreach (var (scene, file, text) in cards)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                File.WriteAllText(file, text, new UTF8Encoding(false));
                output.WriteLine(scene);
            }
            output.WriteLine($"{cards.Count} cards written; now regenerate the coverage page (scene-coverage --out)");
            return 0;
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
