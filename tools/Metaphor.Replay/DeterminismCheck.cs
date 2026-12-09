using System.Globalization;

namespace Metaphor.Replay;

/// <summary>The determinism check on a saved recording (#1872): the replay must say what the recording says was
/// said, word for word and in order. A mismatch is a recorder bug: something the mod heard or read wasn't recorded.
/// </summary>
/// <param name="Passed">Whether the replay said every recorded line and nothing else.</param>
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
                    $"determinism: recorder bug at line {i + 1}: recorded {Quote(expected)}, replay said {Quote(got)}{Stopped(result)}"));
            }
        }
        return result.StoppedOn is null
            ? new(true, null, string.Create(CultureInfo.InvariantCulture, $"determinism: pass, {said.Count} lines"))
            : new(false, said.Count, string.Create(CultureInfo.InvariantCulture,
                $"determinism: stopped after {said.Count} matching lines{Stopped(result)}"));
    }

    private static string Quote(string? line) => line is null ? "nothing" : "\"" + line + "\"";

    private static string Stopped(ReplayResult result) => result.StoppedOn is { } on
        ? string.Create(CultureInfo.InvariantCulture, $"; the replay stopped at entry {result.StoppedAt} on {on}")
        : "";
}
