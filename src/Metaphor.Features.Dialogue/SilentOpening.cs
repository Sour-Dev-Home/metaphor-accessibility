using Metaphor.Core.Announcements;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Dialogue;

/// <summary>Says an in-engine scene's summary by itself in a silent opening (#2495, ADR 0031: never over voice). Nothing
/// in the game tells ahead of time that a voice is about to start: a line shows some 30 to 340 ms before its voice
/// (docs/findings/in-engine-scene-start-and-end-reads-logged.md), too late to finish a sentence. So the card decides: its
/// summary's <see cref="SceneEntry.Room"/> is the length of the opening's silence, and the summary is said only when a
/// screen reader should finish it in that (<see cref="SpeakingEstimate"/> and its margin) from the moment it starts; a
/// summary that doesn't fit, or a card that doesn't say, stays quiet. Once started, the first line the window shows or
/// a voice stops it, while it is still the last thing the mod said: a line queued behind it, such as "Autosaving", leaves
/// it to end by itself, since a screen reader's stop would cut both. Its lock is held while it says and stops, so a line never slips in between. Thread-safe.</summary>
[FeatureSetting<DialogueFeature>(DialogueFeature.SceneDescriptions)]
public sealed class SilentOpening
{
    private readonly Lock gate = new();
    private readonly Func<long> milliseconds;
    private readonly Func<bool> voicePlaying;
    private readonly Action stop;
    private string scene = "";
    private long length;
    // The last moment it may start and still end in the silence, while it waits; when it should have ended, once said.
    private long? startBy;
    private long? endsBy;

    /// <param name="milliseconds">The clock, in milliseconds.</param>
    /// <param name="voicePlaying">Whether the game plays a voice now.</param>
    /// <param name="announcer">Where the summary is said.</param>
    /// <param name="stop">Stops the summary, if it is still the last thing said.</param>
    public SilentOpening(Func<long> milliseconds, Func<bool> voicePlaying, IAnnouncer announcer, Action stop)
    {
        ArgumentNullException.ThrowIfNull(milliseconds);
        ArgumentNullException.ThrowIfNull(voicePlaying);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(stop);
        this.milliseconds = milliseconds;
        this.voicePlaying = voicePlaying;
        Announcer = announcer;
        this.stop = stop;
    }

    /// <summary>Where the summary is said.</summary>
    public IAnnouncer Announcer { get; }

    /// <summary>The capture probe's line for what became of the opening (<see cref="SceneProbe.Opening"/>). None when
    /// omitted.</summary>
    public Action<string>? Probe { get; init; }

    /// <summary>A scene opened now: its summary, <paramref name="text"/> as it is said, waits to be said if it fits
    /// <paramref name="room"/> seconds.</summary>
    public void Plan(string scene, string text, double room)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(text);
        lock (gate)
        {
            this.scene = scene;
            length = (long)(SpeakingEstimate.Of(text) + SpeakingEstimate.Margin).TotalMilliseconds;
            endsBy = null;
            // A bounded room, so a wrong number in a card can't overflow.
            var silence = (long)(Math.Min(room, 600) * 1000);
            startBy = text.Length > 0 && silence >= length ? milliseconds() + silence - length : null;
            if (startBy is null)
            {
                Tell("no-room");
            }
        }
    }

    /// <summary>On each input read: <paramref name="say"/>s the waiting summary once no voice plays, or stops the one
    /// being said when a voice starts. True when it was likely cut short.</summary>
    public bool Poll(Action say)
    {
        ArgumentNullException.ThrowIfNull(say);
        lock (gate)
        {
            if (startBy is null && endsBy is null)
            {
                return false;
            }
            var now = milliseconds();
            var voice = voicePlaying();
            if (startBy is { } latest)
            {
                if (now > latest)
                {
                    startBy = null;
                    Tell("voice");
                }
                else if (!voice)
                {
                    startBy = null;
                    endsBy = now + length;
                    say();
                    Tell("said");
                }
                return false;
            }
            return voice && Cut(now);
        }
    }

    /// <summary>A line shows, so its voice may follow, or the scene is over: a waiting summary won't be said here, and one
    /// being said is stopped. True when it was likely cut short.</summary>
    public bool Over()
    {
        lock (gate)
        {
            if (startBy is not null)
            {
                startBy = null;
                Tell("voice");
            }
            return Cut(milliseconds());
        }
    }

    /// <summary>The player asked for the description: what they hear now is theirs, and isn't stopped for a line.</summary>
    public void Asked()
    {
        lock (gate)
        {
            startBy = endsBy = null;
        }
    }

    // Under the gate: stops the summary once. The stop doesn't wait on the estimate, as a slower voice may still be
    // speaking; the estimate only tells whether the player likely missed some of it.
    private bool Cut(long now)
    {
        if (endsBy is not { } end)
        {
            return false;
        }
        endsBy = null;
        stop();
        if (now >= end)
        {
            return false;
        }
        Tell("cut");
        return true;
    }

    private void Tell(string summary) => Probe?.Invoke(SceneProbe.Opening(scene, summary));
}
