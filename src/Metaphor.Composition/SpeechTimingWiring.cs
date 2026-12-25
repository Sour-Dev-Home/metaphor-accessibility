using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using Metaphor.Core.Announcements;
using Metaphor.Core.Cues;
using Metaphor.Core.Logging;

namespace Metaphor.Composition;

/// <summary>Opens the speech timing log (#1462) in the mod's folder, in every build, cleaned by the mod log's scrubber,
/// so a name the player typed is written as <see cref="LogScrubber.Name"/> from the moment the mod reads it (#824). Its
/// poll also plays the warning that lines aren't being spoken (#2502), whether or not the log opened.</summary>
internal static class SpeechTimingWiring
{
    public static SpeechTiming Open(string modFolder, ISpeechProgress progress, ModLog? modLog, ICuePlayer cues)
    {
        var scrubber = modLog?.Scrubber ?? LogScrubber.None();
        var timing = SpeechTiming.Open(modFolder, progress, scrubber.Scrub, MillisecondsSinceStart());
        // NVDA only, the reader EstimatesEnd is about: its sleep mode is the case seen, and the sessions the rule was
        // set from all spoke through it. Whether the others are heard speaking as reliably is [NEEDS VERIFICATION].
        timing.UnspokenApplies = () => progress.EstimatesEnd;
        timing.Unspoken = () => cues.Play(Cue.LinesNotSpoken);
        return timing;
    }

    // The report log's clock (#763), so a timing line can be found beside the report log's lines.
    [SuppressMessage("Design", "CA1031", Justification = "A clock for a log must never stop the mod.")]
    private static long MillisecondsSinceStart()
    {
        try
        {
            using var process = Process.GetCurrentProcess();
            return (long)(DateTime.Now - process.StartTime).TotalMilliseconds;
        }
        catch (Exception)
        {
            return 0;
        }
    }
}
