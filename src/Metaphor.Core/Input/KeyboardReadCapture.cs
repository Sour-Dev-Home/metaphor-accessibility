using System.Globalization;

namespace Metaphor.Core.Input;

/// <summary>One name entry keyboard read for <see cref="KeyboardReadCapture"/>: the key list the original filled, whether
/// the mod injected Enter on it, and the fixed-key mask and key list read back after the mod's write, as the read
/// returns them (whether the game reads the state again later is [NEEDS VERIFICATION]). <paramref name="Caller"/> is
/// the read's caller as the hook layer words it.</summary>
public readonly record struct KeyboardReadSample(
    IReadOnlyList<int> Before, bool Injected, int Mask, IReadOnlyList<int> After, string Caller);

/// <summary>The capture build's name entry keyboard reads (#1106): an injected Enter (A on name entry) reaches the game
/// as mask <c>0x400</c> and code <c>0x0D</c> for one read and is ignored, while a real Enter, held over several reads,
/// works. These lines let a by-ear session compare the two: the injected read and the
/// <see cref="Following"/> reads after it, every read a real Enter is held and the one after its release, each with
/// its place in its frame, the time since the previous read and the list the game got; how many reads each frame holds,
/// when that changes; and each caller, once per place in a frame. A read more than <see cref="FrameGapMicroseconds"/>
/// after the previous one starts a new frame, a guess at the frame boundary that the timings in the log can check. Key
/// codes other than Enter's are never logged, as they may spell the name (#585). Dev mode only: only the hook layer's
/// keyboard capture, made in dev mode, calls this type (<c>Rules.DebugOnlyTypes</c> in the architecture tests). Called from one thread at a time
/// for a given instance.</summary>
public sealed class KeyboardReadCapture
{
    /// <summary>How many reads after an injected Enter are logged.</summary>
    public const int Following = 5;

    /// <summary>The longest gap between two reads of one frame: half a frame at 60 frames a second.</summary>
    public const long FrameGapMicroseconds = 8_000;

    /// <summary>The most reads one frame counts: at a frame rate past the gap's, frames would never end, so the count,
    /// and the callers kept, stop growing here.</summary>
    public const int MaxReadsInFrame = 8;

    private const int EnterCode = 0x0D;

    private readonly HashSet<string> callers = [];
    private long? last;
    private int inFrame;
    private int reportedReads;
    private int followingLeft;
    private bool realHeld;

    /// <summary>The list as the game got it: <c>0d</c> for Enter, <c>xx</c> for any other key, <c>-</c> for none.</summary>
    public static string After(IReadOnlyList<int> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        return keys.Count == 0 ? "-" : string.Join(',', keys.Select(key => key == EnterCode ? "0d" : "xx"));
    }

    /// <summary>Forgets every read, for when name entry closes, so the next visit starts fresh.</summary>
    public void Reset()
    {
        callers.Clear();
        last = null;
        inFrame = 0;
        reportedReads = 0;
        followingLeft = 0;
        realHeld = false;
    }

    /// <summary>Takes one name entry read at <paramref name="microseconds"/> on a steady clock, and returns the lines
    /// to log for it, none for most reads.</summary>
    public IReadOnlyList<string> Read(long microseconds, KeyboardReadSample sample)
    {
        ArgumentNullException.ThrowIfNull(sample.Before);
        var lines = new List<string>();
        var gap = last is { } previous ? microseconds - previous : 0;
        last = microseconds;
        if (inFrame == 0 || gap > FrameGapMicroseconds || inFrame == MaxReadsInFrame)
        {
            if (inFrame != 0 && inFrame != reportedReads)
            {
                lines.Add(Text($"kbd-frame reads={inFrame}"));
                reportedReads = inFrame;
            }
            inFrame = 0;
        }
        inFrame++;
        if (callers.Add(Text($"{inFrame} {sample.Caller}")))
        {
            lines.Add(Text($"kbd-caller n={inFrame} caller={sample.Caller}"));
        }

        var real = !sample.Injected && sample.Before.Contains(EnterCode);
        string? kind;
        if (sample.Injected)
        {
            kind = "inject";
            followingLeft = Following;
        }
        else if (followingLeft > 0)
        {
            kind = Text($"after-inject{Following - followingLeft + 1}");
            followingLeft--;
        }
        else
        {
            kind = real ? "real" : realHeld ? "real-release" : null;
        }
        realHeld = real;
        if (kind is not null)
        {
            lines.Add(Text(
                $"kbd-read {kind} n={inFrame} dt={gap}us mask=0x{sample.Mask:x8} after={After(sample.After)} caller={sample.Caller}"));
        }
        return lines;
    }

    private static string Text(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
