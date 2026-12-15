// Dev-mode recordings (#1872, ADR 0035), offline.
//   Metaphor.Replay <recording-mark-N.mrec> [--mod-folder <folder>] [--said]
//     Replays a recording into the composed mod and runs the determinism check: the replay must say what the recording
//     says was said, word for word. Prints the check's line; with --said, each line the replay said. Both scrubbed.
//     A read the recording has no value for (an F8 file holds only the last three minutes, and a replay can ask for a
//     read the live run didn't make) is counted, named and gone past, never answered with a made-up value; the check
//     then fails as "not proven" and the exit code is 1 (#1983). ADR 0035 ("Replay and the determinism check") says
//     what a replay of such a file can and can't prove.
//   Metaphor.Replay cut <recording-mark-N.mrec> <fixture.jsonl>
//     Cuts a recording to a committable fixture: numbers, ids and positions, no game text.
//   Metaphor.Replay bench [seconds]
//     Measures the recorder's cost a frame and its buffer over a synthetic load.
//   Metaphor.Replay diff <recording-mark-N.mrec> [--text] [--replay]
//     The screen against the speech (#1916): per screen and focus, what was drawn and never said, and numbers said that
//     no pane showed, with entry times. Values are hashed, for an issue; --text shows them, on this machine only. With
//     --replay, the diff again against what the mod as built now says on the same recording.
// Exit 0 on success or a passing check, 1 when the check fails, 2 on a usage error.

using System.Globalization;
using Metaphor.Core.Logging;
using Metaphor.Core.Recording;
using Metaphor.Replay;

const string Usage = "usage: Metaphor.Replay <recording.mrec> [--mod-folder <folder>] [--said]"
    + " | cut <recording.mrec> <fixture.jsonl> | bench [seconds] | diff <recording.mrec> [--text] [--replay]";

if (args is ["bench", ..])
{
    var seconds = args.Length > 1 && int.TryParse(args[1], CultureInfo.InvariantCulture, out var given) ? given : 180;
    Console.Out.WriteLine(RecordingBenchmark.Run(new RecordingLoad(), Math.Max(seconds, 2)));
    return 0;
}
if (args is ["cut", var from, var to] && File.Exists(from))
{
    if (string.Equals(Path.GetFullPath(from), Path.GetFullPath(to), StringComparison.OrdinalIgnoreCase))
    {
        Console.Error.WriteLine("cut: the fixture would overwrite the recording");
        return 2;
    }
    if (Load(from) is not { } raw)
    {
        return 2;
    }
    File.WriteAllText(to, RecordingCutter.Cut(raw));
    Console.Out.WriteLine($"cut {raw.Count} entries to {to}");
    return 0;
}
if (args is ["diff", var recording, ..] && File.Exists(recording)
    && args.Skip(2).All(arg => arg is "--text" or "--replay"))
{
    if (Load(recording) is not { } recorded)
    {
        return 2;
    }
    var diffScrubber = new LogScrubber(LogScrubber.PathsToRedact(
        "", "", null, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), Environment.UserName));
    var shown = args.Contains("--text");
    var diffLines = ScreenDiff.Lines(ScreenDiff.Of(recorded), diffScrubber, shown);
    if (args.Contains("--replay"))
    {
        // The same recording against what the current mod says on it, so a fix can be checked offline (#1916).
        var replayed = Replayer.Run(recorded);
        diffLines = [.. diffLines, .. ScreenDiff.Lines(ScreenDiff.Of(recorded, replayed), diffScrubber, shown, "screen-diff (replay)")];
        if (replayed.StoppedOn is not null)
        {
            diffLines = [.. diffLines, diffScrubber.Scrub(string.Create(
                CultureInfo.InvariantCulture, $"replay stopped at entry {replayed.StoppedAt} of {recorded.Count}"))];
        }
        if (replayed.UnmatchedCount > 0)
        {
            diffLines = [.. diffLines, diffScrubber.Scrub(string.Create(
                CultureInfo.InvariantCulture,
                $"replay went past {replayed.UnmatchedCount} unmatched reads ({replayed.Unmatched!.Count} different)"))];
        }
    }
    foreach (var line in diffLines)
    {
        Console.Out.WriteLine(line);
    }
    return 0;
}
if (args.Length < 1 || !File.Exists(args[0]))
{
    Console.Error.WriteLine(Usage);
    return 2;
}
var options = new ReplayOptions();
for (var i = 1; i < args.Length; i++)
{
    if (args[i] == "--mod-folder" && i + 1 < args.Length)
    {
        options = options with { ModFolder = args[++i] };
    }
}
if (Load(args[0]) is not { } entries)
{
    return 2;
}
// What is printed passes the report log's scrubber: the folders, the user name and memory dumps. A typed name was
// recorded as its stand-in, so the replay never reads one.
var scrubber = new LogScrubber(LogScrubber.PathsToRedact(
    options.ModFolder, "", null, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), Environment.UserName));
var result = Replayer.Run(entries, options);
var report = DeterminismReport.Of(result);
foreach (var line in ReplayPrinting.Lines(result, report, scrubber, said: args.Contains("--said")))
{
    Console.Out.WriteLine(line);
}
return report.Passed ? 0 : 1;

static IReadOnlyList<RecordEntry>? Load(string path)
{
    try
    {
        using var stream = File.OpenRead(path);
        return RecordingFile.Read(stream);
    }
    catch (InvalidDataException refused)
    {
        Console.Error.WriteLine(refused.Message);
        return null;
    }
}
