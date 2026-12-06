namespace Metaphor.ScriptTable;

/// <summary>The coverage report's command line (#1019): <c>coverage --index &lt;chapterN-scenes.json&gt;</c>, once per
/// chapter, and <c>--cards &lt;folder&gt;</c>, the scene cards as the mod reads them (<c>data/scene-cards</c> in the
/// mod's folder). Reads only, and prints <see cref="SceneCoverage.Report"/>. Errors name the rule, never a local path.
/// </summary>
public static class SceneCoverageCommand
{
    private const string Usage =
        "usage: script-table coverage --index <chapterN-scenes.json> [--index <file> ...] --cards <folder>\n" +
        "  --index  a scene index (data/scenes/chapter1-scenes.json), once per chapter.\n" +
        "  --cards  the scene cards folder, <scene>/scene-card.json as the mod reads them.";

    public static int Run(string[] args, string currentDirectory, TextWriter output, TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);
        var indexes = new List<string>();
        string? cards = null;
        for (var i = 0; i + 1 < args.Length; i += 2)
        {
            switch (args[i])
            {
                case "--index":
                    indexes.Add(args[i + 1]);
                    break;
                case "--cards" when cards is null:
                    cards = args[i + 1];
                    break;
                default:
                    error.WriteLine(Usage);
                    return 2;
            }
        }
        if (args.Length % 2 != 0 || indexes.Count == 0 || cards is null)
        {
            error.WriteLine(Usage);
            return 2;
        }
        try
        {
            var chapters = new List<ChapterScenes>();
            foreach (var index in indexes)
            {
                var file = Path.GetFullPath(index, currentDirectory);
                if (!File.Exists(file) || SceneCoverage.ParseIndex(File.ReadAllText(file)) is not { } scenes)
                {
                    error.WriteLine("an --index file is missing or isn't a scene index");
                    return 2;
                }
                chapters.Add(new ChapterScenes(SceneCoverage.ChapterOf(file), scenes));
            }
            output.Write(SceneCoverage.Report(chapters, SceneCoverage.Described(Path.GetFullPath(cards, currentDirectory))));
            return 0;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            error.WriteLine($"could not read a file ({e.GetType().Name})");
            return 1;
        }
    }
}
