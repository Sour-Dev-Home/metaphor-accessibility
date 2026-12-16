// Dev-mode recordings (#1872, ADR 0035), offline.
//   Metaphor.Replay <recording-mark-N.mrec> [--said] [--save-baseline | --baseline] [--mod-folder <folder>]
//                   [--archive <base.cpk>]
//     Replays a recording into the composed mod and runs the determinism check: the replay must say what the recording
//     says was said, word for word. Prints the check's line and every line that differs; with --said, each line the
//     replay said. All scrubbed. A read the recording has no value for is counted, named and gone past, never answered
//     with a made-up value; the check then fails as "not proven" (#1983). A member added to a recorded type since is
//     taken as unread and named (#2100); so does the check then.
//     To check a fix on an F8 file (#1991): --save-baseline on the build that made the recording, then --baseline on
//     the branch, which lists only what the two builds say differently. ADR 0035 ("Replay and the determinism check")
//     says what each proves.
//     The mod's data files are this build's own, or --mod-folder's; the game's archive is the one beside
//     METAPHOR_GAME_EXE, or --archive's. A replay without either never passes.
//   Metaphor.Replay cut <recording-mark-N.mrec> <fixture.jsonl>
//     Cuts a recording to a committable fixture: numbers, ids and positions, no game text.
//   Metaphor.Replay bench [seconds]
//     Measures the recorder's cost a frame and its buffer over a synthetic load.
//   Metaphor.Replay diff <recording-mark-N.mrec> [--text] [--replay] [--all] [--numbers]
//     The screen against the speech (#1916, #2028), with entry times: what was drawn and never said on each focus (a
//     cursor with a screen class, or a view's focused read; it ends when every pane drawn on it is gone), text drawn
//     with no focus open (an area map, an objective box), cursor events with no screen class, and a count of busy panes
//     (a dialogue box, a button prompt row) that draw too many texts to list. Each distinct text is listed once, at its
//     first time; --all lists every one. Said text counts from 2 s before a focus to its end. Cursor events written
//     damaged are skipped and counted. Numbers the mod said that no pane showed are not checked unless --numbers: the
//     game's own digits (HP, MAG, level, damage) don't reach the recorded panes. Values are hashed, for an issue; --text
//     shows them, on this machine only. With --replay, the diff again against what the mod as built now says on the same
//     recording, as what it now says that the recording left unspoken and the reverse; it also names the reads the
//     recording lacks, whose speech is then not in the diff (old recordings lack reads newer builds ask for).
// Exit 0 on success or a passing check, 1 when the check fails or a replay stopped, went past a read the recording lacks
// or had no archive or data, 2 on a usage error.

using System.Globalization;
using System.Text;
using Metaphor.Core;
using Metaphor.Core.Logging;
using Metaphor.Core.Recording;
using Metaphor.Replay;

const string Usage = "usage: Metaphor.Replay <recording.mrec> [--said] [--save-baseline | --baseline] [--mod-folder <folder>] [--archive <base.cpk>]"
    + " | cut <recording.mrec> <fixture.jsonl> | bench [seconds] | diff <recording.mrec> [--text] [--replay] [--all] [--numbers]";

// The game's dashes and quotes as they are, not the nearest letter of the console's code page.
Console.OutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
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
    && args.Skip(2).All(arg => arg is "--text" or "--replay" or "--all" or "--numbers"))
{
    if (Load(recording) is not { } recorded)
    {
        return 2;
    }
    var diffScrubber = new LogScrubber(LogScrubber.PathsToRedact(
        "", "", null, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), Environment.UserName));
    var shown = args.Contains("--text");
    var diffOptions = new ScreenDiffOptions(args.Contains("--all"), args.Contains("--numbers"));
    var recordedDiff = ScreenDiff.Of(recorded, diffOptions);
    var diffLines = ScreenDiff.Lines(recordedDiff, diffScrubber, shown);
    var proven = true;
    if (args.Contains("--replay"))
    {
        using var diffInputs = new ReplayInputs(null, null, Environment.GetEnvironmentVariable, Game(recorded));
        // The same recording against what the current mod says on it, so a fix can be checked offline (#1916).
        var replayed = Replayer.Run(recorded, diffInputs.Options);
        var against = DeterminismReport.Of(replayed);
        proven = against.Passed && diffInputs.Missing.Count == 0;
        var (fixedNow, newNow) = ScreenDiff.Changes(recordedDiff, ScreenDiff.Of(recorded, replayed, diffOptions));
        diffLines = [
            .. diffLines,
            .. ScreenDiff.Lines(fixedNow, diffScrubber, shown, "screen-diff (replay), said now that the recording left unspoken", brief: true),
            .. ScreenDiff.Lines(newNow, diffScrubber, shown, "screen-diff (replay), unspoken now that the recording said", brief: true),
        ];
        // A replay without a read the recording lacks (an old recording, a newer build) can't say what the mod would:
        // its gaps may be those reads, not gaps.
        // The names alone: a read's arguments are the game's own values.
        diffLines = [.. diffLines, .. (replayed.Unmatched ?? []).GroupBy(read => read.Read.Split('[', 2)[0]).Select(group => diffScrubber.Scrub(
            string.Create(CultureInfo.InvariantCulture, $"replay lacks the recorded read {group.Key} ({group.Sum(read => read.Count)} times): what the mod says from it is not in this diff")))];
        diffLines = [.. diffLines, .. ReplayPrinting.Filled(replayed)];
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
        if (against.Differences.Count > 0 || replayed.Faults is { Count: > 0 })
        {
            // No text: this output can go in an issue.
            diffLines = [.. diffLines, string.Create(
                CultureInfo.InvariantCulture,
                $"replay differs from the live run in {against.Differences.Count} lines, with {replayed.Faults?.Sum(fault => fault.Count) ?? 0} exceptions: run the replay itself to see them")];
        }
        diffLines = [.. diffLines, .. diffInputs.Missing.Select(missing => "replay without " + missing)];
    }
    foreach (var line in diffLines)
    {
        Console.Out.WriteLine(line);
    }
    return proven ? 0 : 1;
}
if (args.Length < 1 || !File.Exists(args[0]))
{
    Console.Error.WriteLine(Usage);
    return 2;
}
string? modFolder = null;
string? archive = null;
var saveBaseline = args.Contains("--save-baseline");
var useBaseline = args.Contains("--baseline");
if (saveBaseline && useBaseline)
{
    Console.Error.WriteLine(Usage);
    return 2;
}
for (var i = 1; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--mod-folder" when i + 1 < args.Length:
            modFolder = args[++i];
            break;
        case "--archive" when i + 1 < args.Length:
            archive = args[++i];
            break;
        case "--said" or "--save-baseline" or "--baseline":
            break;
        default:
            Console.Error.WriteLine(Usage);
            return 2;
    }
}
if (Load(args[0]) is not { } entries)
{
    return 2;
}
string hash;
using (var file = File.OpenRead(args[0]))
{
    hash = ReplayBaseline.Hash(file);
}
var baseline = useBaseline && File.Exists(ReplayBaseline.PathFor(args[0]))
    ? ReplayBaseline.Load(ReplayBaseline.PathFor(args[0])) : null;
using var inputs = new ReplayInputs(modFolder, archive, Environment.GetEnvironmentVariable, Game(entries));
// What is printed passes the report log's scrubber: the folders, the user name and memory dumps. A typed name was
// recorded as its stand-in, so the replay never reads one.
var scrubber = new LogScrubber(LogScrubber.PathsToRedact(
    inputs.Options.ModFolder, "", null, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), Environment.UserName));
var result = Replayer.Run(entries, inputs.Options);
var report = DeterminismReport.Of(result);
var revision = SourceRevision.Of(typeof(Replayer).Assembly);
var build = revision.HasCommit ? revision.CommitSha[..8] + (revision.HasUncommittedChanges ? "-dirty" : "") : "an unknown build";
var made = Header(entries, "mod") is { Length: >= 8 } commit ? commit[..8] : "an unknown build";
List<string> lines = [$"recorded by {made}, replayed by {build}", .. inputs.Missing.Select(missing => "replay without " + missing)];
var passed = report.Passed;
if (useBaseline)
{
    if (baseline is null || baseline.Recording != hash)
    {
        Console.Error.WriteLine("no baseline of this recording: run --save-baseline on the build that made it first");
        return 2;
    }
    (passed, var changed) = baseline.Compare(result);
    lines.AddRange(changed);
    if (args.Contains("--said"))
    {
        lines.InsertRange(0, result.Said);
    }
    lines = [.. lines.Concat(ReplayPrinting.Filled(result)).Select(scrubber.Scrub)];
}
else
{
    lines = [.. lines.Select(scrubber.Scrub), .. ReplayPrinting.Lines(result, report, scrubber, said: args.Contains("--said"))];
}
if (saveBaseline)
{
    if (result.StoppedOn is not null || inputs.Missing.Count > 0)
    {
        Console.Error.WriteLine("no baseline saved: the replay stopped early or ran without the archive or data");
        return 1;
    }
    ReplayBaseline.Of(result, hash, build).Save(ReplayBaseline.PathFor(args[0]));
    lines.Add("baseline saved beside the recording");
}
foreach (var line in lines)
{
    Console.Out.WriteLine(line);
}
return passed && inputs.Missing.Count == 0 ? 0 : 1;

static string? Header(IReadOnlyList<RecordEntry> entries, string name) =>
    entries.LastOrDefault(entry => entry.Kind == RecordKind.Header && entry.Name == name).Value is { } value
        ? RecordJson.Read<string>(value) : null;

static string? Game(IReadOnlyList<RecordEntry> entries) => Header(entries, "game");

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
