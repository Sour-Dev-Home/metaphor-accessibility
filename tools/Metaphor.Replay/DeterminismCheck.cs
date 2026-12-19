using System.Globalization;

namespace Metaphor.Replay;

/// <summary>The determinism check on a saved recording (#1872): the replay must say what the recording says was
/// said, word for word and in order. On a recording made from the mod's start, a mismatch is a recorder bug: something
/// the mod heard or read wasn't recorded. On one that starts mid-run (an F8 file after three minutes of play), it may
/// also be something the mod knew from before (#1991); <see cref="ReplayBaseline"/> tells a code change apart.
/// A replay that went past reads the recording lacks (#1983) doesn't pass, even when every line matched: what the
/// mod did on those reads is unproven. Nor does one that took a member newer than the recording as unread (#2100).
/// </summary>
/// <param name="Passed">Whether the replay said every recorded line and nothing else, ran to the end and asked for
/// no read or member the recording lacks.</param>
/// <param name="Line">The first line that differs, counted from 0, or null when none does.</param>
/// <param name="Summary">One line for the report: the outcome, and the first difference.</param>
/// <param name="Differences">Every line only one of the two said, each with its entry.</param>
public sealed record DeterminismReport(bool Passed, int? Line, string Summary, IReadOnlyList<string> Differences)
{
    /// <summary>Checks <paramref name="result"/>.</summary>
    public static DeterminismReport Of(ReplayResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        var (said, recorded) = (result.SaidMarked, Reached(result));
        var changes = LineDiff.Of(recorded, said);
        if (changes.Count > 0)
        {
            var first = changes[0].Before ?? changes[0].After!.Value;
            var matched = recorded.Count - changes.Count(change => change.Before is not null);
            var kind = result.StartsMidRun ? "differs from the live run" : "recorder bug";
            return new(false, first, string.Create(CultureInfo.InvariantCulture,
                $"determinism: {kind} at line {first + 1}: recorded {Quote(recorded, first)}, replay said {Quote(said, first)}; {matched} of {recorded.Count} recorded lines matched, {recorded.Count - matched} not said, {said.Count - matched} said besides{Stopped(result)}{Unmatched(result)}{Filled(result)}{Faults(result)}"),
                [.. changes.Select(change => Difference(result, recorded, change))]);
        }
        if (result.StoppedOn is not null)
        {
            return new(false, said.Count, string.Create(CultureInfo.InvariantCulture,
                $"determinism: stopped after {said.Count} matching lines{Stopped(result)}{Unmatched(result)}{Filled(result)}{Faults(result)}"), []);
        }
        return result.UnmatchedCount > 0 || result.Filled is { Count: > 0 } || result.Faults is { Count: > 0 }
            ? new(false, null, string.Create(CultureInfo.InvariantCulture,
                $"determinism: not proven, {said.Count} lines matched{Unmatched(result)}{Filled(result)}{Faults(result)}"), [])
            : new(true, null, string.Create(CultureInfo.InvariantCulture, $"determinism: pass, {said.Count} lines"), []);
    }

    /// <summary>How many of the live run's lines the replay said too, in order.</summary>
    public static int Matched(ReplayResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return result.Recorded.Count - LineDiff.Of(result.RecordedMarked, result.SaidMarked).Count(change => change.Before is not null);
    }

    /// <summary>The reads the recording lacked, how many times and how many different ones, with the first.</summary>
    public static string Unmatched(ReplayResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return result.Unmatched is { Count: > 0 } reads
            ? string.Create(CultureInfo.InvariantCulture,
                $"; {result.UnmatchedCount} unmatched reads ({reads.Count} different), first at entry {reads[0].FirstAt}: {Brief(reads[0].Read)}")
            : "";
    }

    /// <summary>How many members the recording lacks were taken as unread (#2100).</summary>
    public static string Filled(ReplayResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return result.Filled is { Count: > 0 } filled
            ? string.Create(CultureInfo.InvariantCulture, $"; {filled.Count} members or reads newer than the recording taken as unread") : "";
    }

    /// <summary>The exceptions a feature threw, which the mod's events kept to themselves.</summary>
    public static string Faults(ReplayResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return result.Faults is { Count: > 0 } faults
            ? string.Create(CultureInfo.InvariantCulture,
                $"; {faults.Sum(fault => fault.Count)} exceptions in features ({faults.Count} different), first at entry {faults[0].FirstAt}: {faults[0].Read}")
            : "";
    }

    /// <summary>A read's name with its arguments, cut to a line: a view's arguments are the whole view.</summary>
    public static string Brief(string read)
    {
        ArgumentNullException.ThrowIfNull(read);
        return read.Length > MostCharacters ? read[..MostCharacters] + "..." : read;
    }

    private const int MostCharacters = 120;

    // The live run's lines a replay that stopped could have reached: all of them when it ran to the end. The stop is
    // reported, not counted as a difference.
    private static IReadOnlyList<string> Reached(ReplayResult result) => result.StoppedOn is null
        ? result.RecordedMarked
        : result.RecordedAt is { } at
            ? [.. result.RecordedMarked.Where((_, line) => at[line] < result.StoppedAt)]
            : [.. result.RecordedMarked.Take(result.Said.Count)];

    private static string Difference(ReplayResult result, IReadOnlyList<string> recorded, LineChange change) =>
        change.Before is { } before
            ? $"not said{At(result.RecordedAt, before)}: {Quote(recorded, before)}"
            : $"said besides{At(result.SaidAfter, change.After!.Value)}: {Quote(result.SaidMarked, change.After!.Value)}";

    private static string At(IReadOnlyList<int>? entries, int line) => entries is not null && line < entries.Count
        ? string.Create(CultureInfo.InvariantCulture, $" at entry {entries[line]}") : "";

    private static string Quote(IReadOnlyList<string> lines, int at) => at < lines.Count ? "\"" + lines[at] + "\"" : "nothing";

    private static string Stopped(ReplayResult result) => result.StoppedOn is { } on
        ? string.Create(CultureInfo.InvariantCulture, $"; the replay stopped at entry {result.StoppedAt} on {on}")
        : "";
}
