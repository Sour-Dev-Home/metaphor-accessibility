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
        var faults = (result.Faults ?? []).Select(fault => string.Create(
            CultureInfo.InvariantCulture, $"exception: {fault.Read} x{fault.Count}, first at entry {fault.FirstAt}"));
        return [.. (said ? result.Said : []).Concat(report.Differences).Append(report.Summary).Concat(unmatched).Concat(faults).Select(line => scrubber.Scrub(line))];
    }
}
