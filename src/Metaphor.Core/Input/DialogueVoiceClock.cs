using System.Buffers.Binary;
using Metaphor.Core.Messages;

namespace Metaphor.Core.Input;

/// <summary>One read of the game's lip-sync controller: its playing byte (<c>+0x50</c>) and the word at <c>+0x54</c> as
/// a float, read as the clip's length in seconds (docs/findings/event-start-and-voice-end-signals.md, section B; that it
/// is the length is [NEEDS VERIFICATION]).</summary>
public readonly record struct VoiceSample(bool Playing, float Seconds)
{
    /// <summary>The sample in the controller's <see cref="CaptureLines.VoiceControllerLength"/> bytes from
    /// <c>+0x50</c>, as the capture build's <c>capture voice</c> line logs them; null when fewer were read.</summary>
    public static VoiceSample? From(ReadOnlySpan<byte> controller) =>
        controller.Length < CaptureLines.VoiceControllerLength ? null
            : new(controller[0] != 0, BinaryPrimitives.ReadSingleLittleEndian(controller[4..]));
}

/// <summary>Whether the shown dialogue line's voice is still playing, for the dialogue hold probe (#1512), so its test
/// line waits for the voice. The playing byte drops only on an advance and never rose for event voices, so it is no end
/// signal (docs/findings/event-start-and-voice-end-signals.md); this times the voice instead: a voice starts when the
/// length word changes or the playing byte rises, and plays for that length. Only a voice started from
/// <see cref="StartSlackMilliseconds"/> before the line on counts, so the last line's voice, cut short by the advance,
/// doesn't hold an unvoiced line. Whether a line's voice starts after the line shows, and whether the same clip twice
/// in a row always lifts the byte again, is [NEEDS VERIFICATION]; the probe logs each wait for the by-ear check.
/// <see cref="Playing"/> samples, so it is called on every input read. Locked: pad and keyboard reads may come on
/// different threads.</summary>
public sealed class DialogueVoiceClock : ILineShownObserver
{
    /// <summary>How long before the line shows a voice may start and still be the line's.</summary>
    public const int StartSlackMilliseconds = 500;

    /// <summary>The longest length read as a clip's; the logged clips ran 1.5 to 13.1 s.</summary>
    public const float MaxSeconds = 60f;

    private readonly Func<long> milliseconds;
    private readonly Func<VoiceSample?> read;
    private readonly Lock gate = new();
    private VoiceSample? last;
    private long? started;
    private long length;
    private long lineAt = long.MinValue / 2;

    /// <param name="milliseconds">The clock.</param>
    /// <param name="read">Reads the controller, or null when it can't be read.</param>
    public DialogueVoiceClock(Func<long> milliseconds, Func<VoiceSample?> read)
    {
        ArgumentNullException.ThrowIfNull(milliseconds);
        ArgumentNullException.ThrowIfNull(read);
        this.milliseconds = milliseconds;
        this.read = read;
    }

    public void Observe(LineShown line)
    {
        lock (gate)
        {
            lineAt = milliseconds();
        }
    }

    /// <summary>Samples the controller; true while a voice started for the shown line has time left.</summary>
    public bool Playing()
    {
        lock (gate)
        {
            var now = milliseconds();
            var sample = read();
            if (sample is { } current && last is { } before &&
                ((current.Playing && !before.Playing) ||
                 BitConverter.SingleToInt32Bits(current.Seconds) != BitConverter.SingleToInt32Bits(before.Seconds)))
            {
                started = current.Seconds is > 0f and <= MaxSeconds ? now : null;
                length = started is null ? 0 : (long)(current.Seconds * 1000f);
            }
            if (sample is not null)
            {
                last = sample;
            }
            return started is { } start && start >= lineAt - StartSlackMilliseconds && now < start + length;
        }
    }
}
