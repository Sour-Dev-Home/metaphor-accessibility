using Metaphor.Core.Logging;

namespace Metaphor.Replay;

/// <summary>What the replay tool prints (#1872): with <c>--said</c> each line the replay said, then the determinism
/// check's summary, which quotes the first differing line. The replay's speech is made from a scrubbed recording, but a
/// line can still hold a folder or a name the replay read, so every line passes the report log's scrubber.</summary>
public static class ReplayPrinting
{
    /// <summary>The lines to print for <paramref name="result"/> and its <paramref name="report"/>, each scrubbed.
    /// </summary>
    public static IReadOnlyList<string> Lines(ReplayResult result, DeterminismReport report, LogScrubber scrubber, bool said)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(report);
        ArgumentNullException.ThrowIfNull(scrubber);
        return [.. (said ? result.Said : []).Append(report.Summary).Select(line => scrubber.Scrub(line))];
    }
}
