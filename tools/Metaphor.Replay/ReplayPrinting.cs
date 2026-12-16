using System.Globalization;
using Metaphor.Core.Logging;

namespace Metaphor.Replay;

/// <summary>What the replay tool prints (#1872): with <c>--said</c> each line the replay said, then every
/// line that differs (#1991), then the determinism check's summary, which quotes the first of them, then each read the
/// recording lacked (#1983). The replay's speech is made from a scrubbed recording, but a line can still hold a folder
/// or a name the replay read, so every line passes the report log's scrubber.</summary>
public static class ReplayPrinting
{
    // A recording can lack thousands of different reads; the summary has the total.
    private const int MostUnmatchedShown = 10;

    /// <summary>The lines to print for <paramref name="result"/> and its <paramref name="report"/>, each scrubbed.
    /// </summary>
    public static IReadOnlyList<string> Lines(ReplayResult result, DeterminismReport report, LogScrubber scrubber, bool said)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(report);
        ArgumentNullException.ThrowIfNull(scrubber);
        var unmatched = (result.Unmatched ?? []).Take(MostUnmatchedShown).Select(read => string.Create(
            CultureInfo.InvariantCulture, $"unmatched read: {DeterminismReport.Brief(read.Read)} x{read.Count}, first at entry {read.FirstAt}"));
        // Past the first ones, the reads by name only: one asked with many arguments must not hide another (#2008).
        string[] rest = [.. (result.Unmatched ?? []).Skip(MostUnmatchedShown)
            .Select(read => WithoutArguments(read.Read)).Distinct(StringComparer.Ordinal)];
        if (rest.Length > 0)
        {
            unmatched = unmatched.Append("unmatched reads, the rest by name: " + string.Join(", ", rest));
        }
        var faults = (result.Faults ?? []).Select(fault => string.Create(
            CultureInfo.InvariantCulture, $"exception: {fault.Read} x{fault.Count}, first at entry {fault.FirstAt}"));
        return [.. (said ? result.Said : []).Concat(report.Differences).Append(report.Summary).Concat(unmatched).Concat(Filled(result)).Concat(faults).Select(line => scrubber.Scrub(line))];
    }

    /// <summary>A line for each member newer than the recording that was taken as unread (#2100).</summary>
    public static IEnumerable<string> Filled(ReplayResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return (result.Filled ?? []).Select(filled => string.Create(
            CultureInfo.InvariantCulture, $"newer than the recording, taken as unread: {filled.Member}, first at entry {filled.FirstAt}"));
    }

    // What follows the arguments, such as "(can't be read back)", stays.
    private static string WithoutArguments(string read) =>
        read.IndexOf('[', StringComparison.Ordinal) is >= 0 and var from && read.LastIndexOf(']') is var to && to > from
            ? read.Remove(from, to - from + 1) : read;
}
