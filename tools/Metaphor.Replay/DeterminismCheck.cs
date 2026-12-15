using System.Globalization;

namespace Metaphor.Replay;

/// <summary>The determinism check on a saved recording (#1872): the replay must say what the recording says was
/// said, word for word and in order. A mismatch is a recorder bug: something the mod heard or read wasn't recorded.
/// A replay that went past reads the recording lacks (#1983) doesn't pass, even when every line matched: what the
/// mod did on those reads is unproven.</summary>
/// <param name="Passed">Whether the replay said every recorded line and nothing else, ran to the end and asked for
/// no read the recording lacks.</param>
/// <param name="Line">The first line that differs, counted from 0, or null when none does.</param>
/// <param name="Summary">One line for the report: the outcome, and the first difference.</param>
public sealed record DeterminismReport(bool Passed, int? Line, string Summary)
{
    /// <summary>Checks <paramref name="result"/>.</summary>
    public static DeterminismReport Of(ReplayResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        var (said, recorded) = (result.Said, result.Recorded);
        // A replay that stopped is compared as far as it got; the stop is reported, not counted as a difference.
        var compared = result.StoppedOn is null ? Math.Max(said.Count, recorded.Count) : said.Count;
        for (var i = 0; i < compared; i++)
        {
            var expected = i < recorded.Count ? recorded[i] : null;
            var got = i < said.Count ? said[i] : null;
            if (!string.Equals(expected, got, StringComparison.Ordinal))
            {
                return new(false, i, string.Create(CultureInfo.InvariantCulture,
                    $"determinism: recorder bug at line {i + 1}: recorded {Quote(expected)}, replay said {Quote(got)}{Stopped(result)}{Unmatched(result)}"));
            }
        }
        if (result.StoppedOn is not null)
        {
            return new(false, said.Count, string.Create(CultureInfo.InvariantCulture,
                $"determinism: stopped after {said.Count} matching lines{Stopped(result)}{Unmatched(result)}"));
        }
        return result.UnmatchedCount > 0
            ? new(false, null, string.Create(CultureInfo.InvariantCulture,
                $"determinism: not proven, {said.Count} lines matched{Unmatched(result)}"))
            : new(true, null, string.Create(CultureInfo.InvariantCulture, $"determinism: pass, {said.Count} lines"));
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

    /// <summary>A read's name with its arguments, cut to a line: a view's arguments are the whole view.</summary>
    public static string Brief(string read)
    {
        ArgumentNullException.ThrowIfNull(read);
        return read.Length > MostCharacters ? read[..MostCharacters] + "..." : read;
    }

    private const int MostCharacters = 120;

    private static string Quote(string? line) => line is null ? "nothing" : "\"" + line + "\"";

    private static string Stopped(ReplayResult result) => result.StoppedOn is { } on
        ? string.Create(CultureInfo.InvariantCulture, $"; the replay stopped at entry {result.StoppedAt} on {on}")
        : "";
}
