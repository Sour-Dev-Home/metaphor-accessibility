namespace Metaphor.Core.Features;

/// <summary>Whether the game plays a voice now, the hook layer's voice controller read, for a feature that must not talk
/// over one (#2495), with a line up or not. A line's voice starts after the line shows, so this never says that one is
/// about to start, and the controller has missed voices (docs/findings/event-start-and-voice-end-signals.md).
/// </summary>
public sealed class VoicePlayingNow(Func<bool> read)
{
    /// <summary>Whether a voice plays; true when it can't be read, the quiet choice.</summary>
    public bool Read() => read();
}
