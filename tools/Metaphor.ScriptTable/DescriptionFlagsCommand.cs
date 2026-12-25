using Metaphor.CpkExtract;
using Metaphor.Features.Dialogue;

namespace Metaphor.ScriptTable;

/// <summary>The description flags' command line (#2494): <c>description-flags --log &lt;report-log.txt&gt;</c> with
/// <c>--cards &lt;folder&gt;</c> (default <c>data/scene-cards</c>). It prints to the console only, since a description retells
/// the game's story. Errors name the rule, never a local path.</summary>
public static class DescriptionFlagsCommand
{
    private const string Usage =
        "usage: script-table description-flags --log <report-log.txt> [--cards <folder>]\n" +
        "  --cards  the scene cards folder (default data/scene-cards under the repository).";

    public static int Run(string[] args, string currentDirectory, TextWriter output, TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);
        var options = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var i = 0; i + 1 < args.Length; i += 2)
        {
            if (args[i] is not ("--log" or "--cards") || !options.TryAdd(args[i], args[i + 1]))
            {
                error.WriteLine(Usage);
                return 2;
            }
        }
        if (args.Length % 2 != 0 || !options.TryGetValue("--log", out var logPath))
        {
            error.WriteLine(Usage);
            return 2;
        }
        try
        {
            var log = Path.GetFullPath(logPath, currentDirectory);
            if (!File.Exists(log))
            {
                error.WriteLine("the --log file is missing");
                return 2;
            }
            var folder = options.TryGetValue("--cards", out var given)
                ? Path.GetFullPath(given, currentDirectory)
                : Path.Combine(OutputGuard.FindRepositoryRoot(currentDirectory), "data", "scene-cards");
            if (given is not null && !Directory.Exists(folder))
            {
                error.WriteLine("the --cards folder is missing");
                return 2;
            }
            var cards = SceneCards.Load(folder, problem => error.WriteLine("card left out: " + problem));
            output.Write(DescriptionFlagList.Report(DescriptionFlagList.Read(File.ReadLines(log)), cards));
            error.WriteLine("local only: don't paste a description's text into an issue or PR");
            return 0;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            error.WriteLine($"could not read a file ({e.GetType().Name})");
            return 1;
        }
    }
}
