using Metaphor.Core.Logging;

namespace Metaphor.Features.Dialogue;

/// <summary>Debug builds only (#1586): each person heard in the dialogue window as a <c>talk</c> event for the field's
/// trail, which writes where the player is; a speaker heard again within <see cref="RepeatMilliseconds"/> is not
/// written again, since the game closes the window between lines. A name the player typed (<paramref name="typed"/>)
/// is written as <see cref="LogScrubber.Name"/>, never as typed. Whether the speaker gives a quest isn't read, so it
/// isn't logged. Speaks nothing; safe from any game thread.</summary>
public sealed class TalkLog(PlaythroughEvents events, Func<string, bool> typed, Func<long> milliseconds)
{
    /// <summary>How long after a speaker's last line they count as the same conversation.</summary>
    public const long RepeatMilliseconds = 60_000;

    private readonly PlaythroughEvents events = events ?? throw new ArgumentNullException(nameof(events));
    private readonly Func<string, bool> typed = typed ?? throw new ArgumentNullException(nameof(typed));
    private readonly Func<long> milliseconds = milliseconds ?? throw new ArgumentNullException(nameof(milliseconds));
    private readonly Lock gate = new();
    private readonly Dictionary<string, long> lastHeard = new(StringComparer.Ordinal);

    /// <summary>A line was shown with <paramref name="speaker"/> (empty when none): a <c>talk</c> event unless they
    /// spoke within <see cref="RepeatMilliseconds"/>.</summary>
    public void Heard(string speaker)
    {
        ArgumentNullException.ThrowIfNull(speaker);
        if (speaker.Length == 0)
        {
            return;
        }
        var who = typed(speaker) ? LogScrubber.Name : speaker;
        var now = milliseconds();
        lock (gate)
        {
            var again = lastHeard.TryGetValue(who, out var last) && now - last < RepeatMilliseconds;
            lastHeard[who] = now;
            if (again)
            {
                return;
            }
        }
        events.Raise(new("talk", who));
    }
}
