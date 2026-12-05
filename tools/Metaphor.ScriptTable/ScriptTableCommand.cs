using System.Text.RegularExpressions;
using Metaphor.CpkExtract;

namespace Metaphor.ScriptTable;

/// <summary>The script table's command line (#1015). It reads the game's <c>base.cpk</c> from the game folder
/// (<c>--game</c>, or the folder of <c>METAPHOR_GAME_EXE</c>), or an extracted folder (<c>--extracted</c>), and writes
/// to the repository's git-ignored <c>out/script-table/</c> only. Errors name the rule, never a local path, so they are
/// safe to paste into an issue.</summary>
public static class ScriptTableCommand
{
    private const string Usage =
        "usage: script-table [--game <folder> | --extracted <folder>] [--lang EN] [--scenes e01_*,e00_*]\n" +
        "  --game       the game's folder, holding base.cpk; by default the folder of METAPHOR_GAME_EXE.\n" +
        "  --extracted  a folder of files laid out as the archive names them (from Metaphor.CpkExtract).\n" +
        "  --lang       the message language folder, EN by default.\n" +
        "  --scenes     scene ids to keep, comma-separated, * and ? as wildcards; all by default.\n" +
        "  Writes out/script-table/script-table.jsonl, script-table.csv and summary.txt.";

    /// <summary>The output folder under the repository root.</summary>
    public const string OutputFolder = "out/script-table";

    /// <summary>Runs the command; returns the exit code (0 done, 1 the files couldn't be read, 2 usage or a refused
    /// path).</summary>
    public static int Run(string[] args, Func<string, string?> environment, string currentDirectory, TextWriter output, TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);
        if (Options.Parse(args) is not { } options)
        {
            error.WriteLine(Usage);
            return 2;
        }
        try
        {
            var root = OutputGuard.FindRepositoryRoot(currentDirectory);
            var folder = Path.GetFullPath(Path.Combine(root, OutputFolder));
            OutputGuard.EnsureInside(root, folder);
            return WithFiles(options.Game, options.Extracted, environment, currentDirectory, error, files =>
            {
                var table = ScriptTableBuilder.Build(files, options.Language, options.Scenes);
                Directory.CreateDirectory(folder);
                ScriptTableWriter.Write(table, folder);
                output.Write(ScriptTableWriter.Summary(table.Summary));
                output.WriteLine("written to " + OutputFolder + "/");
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
            // Only the exception's kind: its message can hold a local path.
            error.WriteLine($"could not read or write a file ({e.GetType().Name})");
            return 1;
        }
        catch (RegexMatchTimeoutException)
        {
            error.WriteLine("a --scenes pattern took too long to match");
            return 2;
        }
    }

    // Runs work on the game's files: an extracted folder, or base.cpk from --game or METAPHOR_GAME_EXE's folder.
    // Returns work's exit code, or 2 (no source) or 1 (an archive this doesn't read).
    internal static int WithFiles(
        string? game, string? extracted, Func<string, string?> environment, string currentDirectory, TextWriter error,
        Func<IGameFiles, int> work)
    {
        if (extracted is not null)
        {
            var source = Path.GetFullPath(extracted, currentDirectory);
            if (!Directory.Exists(source))
            {
                error.WriteLine("the --extracted folder doesn't exist");
                return 2;
            }
            return work(new FolderGameFiles(source));
        }
        game ??= environment("METAPHOR_GAME_EXE") is { Length: > 0 } exe ? Path.GetDirectoryName(Path.GetFullPath(exe)) : null;
        var archive = game is null ? null : Path.Combine(Path.GetFullPath(game, currentDirectory), "base.cpk");
        if (archive is null || !File.Exists(archive))
        {
            error.WriteLine("no base.cpk found: pass --game <folder> or --extracted <folder>, or set METAPHOR_GAME_EXE");
            return 2;
        }
        using var files = CpkGameFiles.Open(archive);
        if (files is null)
        {
            error.WriteLine("base.cpk isn't an archive this reads (its table of contents is missing, damaged or encrypted)");
            return 1;
        }
        return work(files);
    }

    private sealed record Options(string? Game, string? Extracted, string Language, SceneFilter Scenes)
    {
        public static Options? Parse(string[] args)
        {
            string? game = null, extracted = null, language = null, scenes = null;
            for (var i = 0; i < args.Length; i++)
            {
                if (i + 1 >= args.Length)
                {
                    return null;
                }
                var value = args[++i];
                switch (args[i - 1])
                {
                    case "--game" when game is null:
                        game = value;
                        break;
                    case "--extracted" when extracted is null:
                        extracted = value;
                        break;
                    case "--lang" when language is null:
                        language = value;
                        break;
                    case "--scenes" when scenes is null:
                        scenes = value;
                        break;
                    default:
                        return null;
                }
            }
            // A language is a folder name such as EN or ES-419, never a path.
            if ((game is not null && extracted is not null) ||
                (language is not null && (language.Length == 0 || !language.All(c => char.IsAsciiLetterOrDigit(c) || c == '-'))))
            {
                return null;
            }
            return new(game, extracted, language ?? "EN", SceneFilter.Parse(scenes));
        }
    }
}
