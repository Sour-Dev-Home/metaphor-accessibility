using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;

namespace Metaphor.Replay;

/// <summary>What one build's replay of a recording said (#1991), kept to hold another build's against. Both replays start
/// with the same things unknown from before the recording's window, so a line that changes between them comes from the
/// code, where a line that differs from the live run may only need what came before the window. The file holds game text,
/// so it is written beside the recording under a name the checks refuse to commit.</summary>
/// <param name="Recording">The recording file's SHA-256.</param>
/// <param name="Build">The commit of the build that replayed it, with <c>-dirty</c> for uncommitted changes.</param>
/// <param name="Said">Each line it said, marked when it interrupted.</param>
/// <param name="SaidAfter">The entry each was said on.</param>
/// <param name="Unmatched">Each read it asked that the recording lacks, and each fault, with how often.</param>
/// <param name="Recorded">How many lines the live run said.</param>
/// <param name="Matched">How many of those this replay said too.</param>
public sealed record ReplayBaseline(
    string Recording, string Build, IReadOnlyList<string> Said, IReadOnlyList<int> SaidAfter,
    IReadOnlyDictionary<string, int> Unmatched, int Recorded, int Matched)
{
    /// <summary>Where <paramref name="recording"/>'s baseline is kept: beside it, as <c>.baseline.mrec</c>.</summary>
    public static string PathFor(string recording) => Path.ChangeExtension(recording, ".baseline.mrec");

    /// <summary>The baseline of <paramref name="result"/>, a replay that ran to the end.</summary>
    public static ReplayBaseline Of(ReplayResult result, string recording, string build)
    {
        ArgumentNullException.ThrowIfNull(result);
        return new(
            recording, build, result.SaidMarked, result.SaidAfter ?? [], Asked(result).ToDictionary(read => read.Read, read => read.Count),
            result.Recorded.Count, DeterminismReport.Matched(result));
    }

    /// <summary>The SHA-256 of <paramref name="recording"/>, as <see cref="Recording"/> holds it.</summary>
    public static string Hash(Stream recording) => Convert.ToHexStringLower(SHA256.HashData(recording));

    /// <summary>Writes the baseline to <paramref name="path"/>.</summary>
    public void Save(string path) => File.WriteAllText(path, JsonSerializer.Serialize(this));

    /// <summary>The baseline at <paramref name="path"/>, or null when it isn't one.</summary>
    public static ReplayBaseline? Load(string path)
    {
        try
        {
            var read = JsonSerializer.Deserialize<ReplayBaseline>(File.ReadAllText(path));
            return read is { Recording: not null, Build: not null, Said: not null, SaidAfter: not null, Unmatched: not null } ? read : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static IEnumerable<UnmatchedRead> Asked(ReplayResult result) => [.. result.Unmatched ?? [], .. result.Faults ?? []];

    // Each line both said, but on another entry.
    private IEnumerable<string> Moved(ReplayResult result, IReadOnlyList<string> said, IReadOnlyList<LineChange> changes)
    {
        if (result.SaidAfter is not { } after || after.Count != said.Count || SaidAfter.Count != Said.Count)
        {
            return [];
        }
        var before = Enumerable.Range(0, Said.Count).Except(changes.Select(change => change.Before ?? -1));
        var now = Enumerable.Range(0, said.Count).Except(changes.Select(change => change.After ?? -1));
        return before.Zip(now).Where(pair => SaidAfter[pair.First] != after[pair.Second]).Select(pair => string.Create(
            CultureInfo.InvariantCulture,
            $"said at another time, entry {after[pair.Second]}, was {SaidAfter[pair.First]}: \"{said[pair.Second]}\""));
    }

    /// <summary>Holds <paramref name="result"/> against this baseline: each line only one of them said, or both at
    /// different entries, and each read or fault <paramref name="result"/> has more of. Passed means this build says exactly what that one said.</summary>
    public (bool Passed, IReadOnlyList<string> Lines) Compare(ReplayResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        var said = result.SaidMarked;
        var changes = LineDiff.Of(Said, said);
        var moved = Moved(result, said, changes).ToList();
        var reads = Asked(result).Where(read => read.Count > Unmatched.GetValueOrDefault(read.Read)).ToList();
        var passed = changes.Count == 0 && moved.Count == 0 && reads.Count == 0 && result.StoppedOn is null;
        return (passed,
        [
            .. changes.Select(change => change.Before is { } before
                ? $"no longer said: \"{Said[before]}\""
                : $"now said{At(result, change.After!.Value)}: \"{said[change.After!.Value]}\""),
            .. moved,
            .. reads.Select(read => $"unmatched read or exception more often than before: {DeterminismReport.Brief(read.Read)} x{read.Count}, was {Unmatched.GetValueOrDefault(read.Read)}"),
            string.Create(CultureInfo.InvariantCulture,
                $"against {Build}: {(passed ? "same lines" : "changed")}, {changes.Count(change => change.After is not null)} now said, {changes.Count(change => change.Before is not null)} no longer said, {moved.Count} at another time, {reads.Count} more unmatched{(result.StoppedOn is { } on ? $"; stopped at entry {result.StoppedAt} on {on}" : "")}"),
            string.Create(CultureInfo.InvariantCulture,
                $"against the live run, {Build} matched {Matched} of {Recorded} lines: the other {Recorded - Matched} aren't confirmed by this comparison"),
            "cues aren't compared: a change to tones or sounds shows nothing here",
        ]);
    }

    private static string At(ReplayResult result, int line) => result.SaidAfter is { } after && line < after.Count
        ? string.Create(CultureInfo.InvariantCulture, $" at entry {after[line]}") : "";
}
