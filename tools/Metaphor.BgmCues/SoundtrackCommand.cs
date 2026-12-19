using System.Globalization;
using System.Text;
using Metaphor.CpkExtract;

namespace Metaphor.BgmCues;

/// <summary>The <c>soundtrack</c> command (#1615): applies <c>data/music/bgm-soundtrack-map.json</c>'s matches to
/// <c>data/music/bgm-tempo.json</c>, from a local soundtrack analysis export and the cue table's loop points in
/// <c>out/bgm-cues/bgm-cues.csv</c> (the default command's output). <c>--check</c> writes nothing and fails when the
/// table in the repository differs from what the inputs give, so a stale table shows.</summary>
public static class SoundtrackCommand
{
    /// <summary>The tempo table, under the repository root.</summary>
    public const string TablePath = "data/music/bgm-tempo.json";

    /// <summary>The hand-made matches, under the repository root.</summary>
    public const string MapPath = "data/music/bgm-soundtrack-map.json";

    private const string Usage =
        "usage: bgm-cues soundtrack --analysis <soundtrack-analysis.json> [--cues <bgm-cues.csv>] [--check]\n" +
        "  --analysis  the #1159 soundtrack analysis export (kept outside the repository).\n" +
        "  --cues      the cue table; by default out/bgm-cues/bgm-cues.csv.\n" +
        "  --check     write nothing; exit 1 when " + TablePath + " is out of date.";

    /// <summary>Runs the command; returns 0 done (or up to date), 1 out of date or unreadable, 2 usage.</summary>
    public static int Run(IReadOnlyList<string> args, string currentDirectory, TextWriter output, TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);
        string? analysis = null, cues = null;
        var check = false;
        for (var i = 0; i < args.Count; i++)
        {
            switch (args[i])
            {
                case "--analysis" when i + 1 < args.Count && analysis is null:
                    analysis = args[++i];
                    break;
                case "--cues" when i + 1 < args.Count && cues is null:
                    cues = args[++i];
                    break;
                case "--check" when !check:
                    check = true;
                    break;
                default:
                    error.WriteLine(Usage);
                    return 2;
            }
        }
        if (analysis is null)
        {
            error.WriteLine(Usage);
            return 2;
        }
        try
        {
            var root = OutputGuard.FindRepositoryRoot(currentDirectory);
            var table = Path.GetFullPath(Path.Combine(root, TablePath));
            OutputGuard.EnsureInside(root, table);
            var cueTable = Path.GetFullPath(cues ?? Path.Combine(root, BgmCuesCommand.OutputFolder, "bgm-cues.csv"), currentDirectory);
            IReadOnlyDictionary<int, SoundtrackTrack> tracks;
            using (var stream = File.OpenRead(Path.GetFullPath(analysis, currentDirectory)))
            {
                tracks = SoundtrackKeys.ParseAnalysis(stream);
            }
            IReadOnlyList<SoundtrackMatch> matches;
            using (var stream = File.OpenRead(Path.Combine(root, MapPath)))
            {
                matches = SoundtrackKeys.ParseMatches(stream);
            }
            var before = File.ReadAllText(table);
            var (header, rows) = SoundtrackKeys.ParseTable(new MemoryStream(Encoding.UTF8.GetBytes(before)));
            var loops = Loops(File.ReadLines(cueTable));
            var applied = SoundtrackKeys.Apply(rows, matches, tracks, loops);
            Report(matches, tracks, loops, applied, output);
            var after = SoundtrackKeys.Write(header, applied);
            if (check)
            {
                var same = before.ReplaceLineEndings("\n") == after;
                output.WriteLine(same ? TablePath + " is up to date" : TablePath + " is out of date: rerun without --check");
                return same ? 0 : 1;
            }
            File.WriteAllText(table, after, new UTF8Encoding(false));
            output.WriteLine("written to " + TablePath);
            return 0;
        }
        catch (RefusedPathException refused)
        {
            error.WriteLine("refused: " + refused.Message);
            return 2;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            // Only the exception's kind: its message can hold a local path.
            error.WriteLine($"could not read or write a file ({e.GetType().Name})");
            return 1;
        }
    }

    /// <summary>The loop points by cue id from the cue table's CSV; a row without both is left out.</summary>
    public static IReadOnlyDictionary<int, (double LoopStartS, double LoopEndS)> Loops(IEnumerable<string> csv)
    {
        ArgumentNullException.ThrowIfNull(csv);
        var loops = new Dictionary<int, (double, double)>();
        int id = -1, start = -1, end = -1;
        foreach (var line in csv)
        {
            var cells = line.Split(',');
            if (id < 0)
            {
                id = System.Array.IndexOf(cells, "cue_id");
                start = System.Array.IndexOf(cells, "loop_start_s");
                end = System.Array.IndexOf(cells, "loop_end_s");
                if (id < 0 || start < 0 || end < 0)
                {
                    return loops;
                }
                continue;
            }
            if (cells.Length > Math.Max(id, Math.Max(start, end)) &&
                int.TryParse(cells[id], NumberStyles.Integer, CultureInfo.InvariantCulture, out var cue) &&
                double.TryParse(cells[start], NumberStyles.Float, CultureInfo.InvariantCulture, out var from) &&
                double.TryParse(cells[end], NumberStyles.Float, CultureInfo.InvariantCulture, out var to))
            {
                loops[cue] = (from, to);
            }
        }
        return loops;
    }

    // The evidence per match, for the finding: the tempo, whether the track agrees, and how well its keys repeat.
    private static void Report(
        IEnumerable<SoundtrackMatch> matches, IReadOnlyDictionary<int, SoundtrackTrack> tracks,
        IReadOnlyDictionary<int, (double LoopStartS, double LoopEndS)> loops, IReadOnlyList<TempoRow> rows, TextWriter output)
    {
        foreach (var match in matches.OrderBy(m => m.Cue))
        {
            var row = rows.FirstOrDefault(r => r.Cue == match.Cue);
            if (!tracks.TryGetValue(match.Track, out var track) || !loops.TryGetValue(match.Cue, out var loop))
            {
                output.WriteLine($"cue {match.Cue}: track {match.Track} or its loop not found");
                continue;
            }
            var repeat = SoundtrackKeys.LoopRepeat(track, loop.LoopStartS, loop.LoopEndS);
            var rank = SoundtrackKeys.LoopRepeatRank(track, loop.LoopStartS, loop.LoopEndS);
            var tempos = string.Join("/", SoundtrackKeys.WholeBarTempos(loop.LoopEndS - loop.LoopStartS, SoundtrackKeys.BeatsPerBar));
            output.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"cue {match.Cue} -> track {match.Track} ({match.Match}): whole-bar tempos {tempos}; " +
                $"row {(row is null ? "none" : $"{row.Bpm} BPM from {row.TempoFrom}, sync {row.Sync}, {row.Keys?.Count ?? 0} keys")}; " +
                $"tonic repeats a loop later {(repeat is { } r ? r.ToString("0.00", CultureInfo.InvariantCulture) : "n/a")}, " +
                $"above {(rank is { } k ? k.ToString("0.00", CultureInfo.InvariantCulture) : "n/a")} of other loop lengths"));
        }
    }
}
