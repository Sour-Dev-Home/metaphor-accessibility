using Metaphor.Core;
using Metaphor.CpkExtract;

namespace Metaphor.BgmCues;

/// <summary>The BGM cue table's command line (#1619 item 4). It reads <c>COMMON/sound/bgm.acb</c> from the game's
/// <c>base.cpk</c> (<c>--game</c>, or the folder of <c>METAPHOR_GAME_EXE</c>) or from a file (<c>--acb</c>), and writes
/// to the repository's git-ignored <c>out/bgm-cues/</c> only. Only the ACB's tables are read, never the <c>.awb</c>'s
/// audio. Errors name the rule, never a local path.</summary>
public static class BgmCuesCommand
{
    /// <summary>The output folder under the repository root.</summary>
    public const string OutputFolder = "out/bgm-cues";

    /// <summary>The sheet's path inside <c>base.cpk</c>.</summary>
    public const string ArchivePath = "COMMON/sound/bgm.acb";

    // bgm.acb is 38 KB on build 548ddc95; this keeps a damaged size from asking for more.
    private const int MaxSize = 16 * 1024 * 1024;

    private const string Usage =
        "usage: bgm-cues [--game <folder> | --acb <file>]\n" +
        "  --game  the game's folder, holding base.cpk; by default the folder of METAPHOR_GAME_EXE.\n" +
        "  --acb   a bgm.acb already extracted (Metaphor.CpkExtract).\n" +
        "  Writes out/bgm-cues/bgm-cues.csv, bgm-cues.jsonl and summary.txt.";

    /// <summary>Runs the command; returns the exit code (0 done, 1 the sheet couldn't be read, 2 usage or a refused
    /// path).</summary>
    public static int Run(string[] args, Func<string, string?> environment, string currentDirectory, TextWriter output, TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);
        if (Parse(args) is not { } options)
        {
            error.WriteLine(Usage);
            return 2;
        }
        try
        {
            var root = OutputGuard.FindRepositoryRoot(currentDirectory);
            var folder = Path.GetFullPath(Path.Combine(root, OutputFolder));
            OutputGuard.EnsureInside(root, folder);
            byte[]? acb;
            if (options.Acb is { } file)
            {
                var path = Path.GetFullPath(file, currentDirectory);
                if (!File.Exists(path))
                {
                    error.WriteLine("the --acb file doesn't exist");
                    return 2;
                }
                acb = new FileInfo(path).Length > MaxSize ? null : File.ReadAllBytes(path);
            }
            else
            {
                var game = options.Game ?? (environment("METAPHOR_GAME_EXE") is { Length: > 0 } exe ? Path.GetDirectoryName(Path.GetFullPath(exe)) : null);
                var archive = game is null ? null : Path.Combine(Path.GetFullPath(game, currentDirectory), "base.cpk");
                if (archive is null || !File.Exists(archive))
                {
                    error.WriteLine("no base.cpk found: pass --game <folder> or --acb <file>, or set METAPHOR_GAME_EXE");
                    return 2;
                }
                using var stream = new FileStream(archive, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                acb = CpkArchive.ReadFile(stream, ArchivePath, MaxSize);
            }
            if (acb is null || AcbCueReader.Read(acb) is not { } cues)
            {
                error.WriteLine("bgm.acb couldn't be read as a cue sheet (missing, too large, compressed or not @UTF)");
                return 1;
            }
            Directory.CreateDirectory(folder);
            BgmCueWriter.Write(cues, folder);
            var summary = BgmCueWriter.Summary(cues);
            File.WriteAllText(Path.Combine(folder, "summary.txt"), summary);
            output.Write(summary);
            output.WriteLine("written to " + OutputFolder + "/");
            return 0;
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
    }

    private static (string? Game, string? Acb)? Parse(string[] args)
    {
        string? game = null, acb = null;
        for (var i = 0; i + 1 < args.Length; i += 2)
        {
            switch (args[i])
            {
                case "--game" when game is null:
                    game = args[i + 1];
                    break;
                case "--acb" when acb is null:
                    acb = args[i + 1];
                    break;
                default:
                    return null;
            }
        }
        return args.Length % 2 != 0 || (game is not null && acb is not null) ? null : (game, acb);
    }
}
