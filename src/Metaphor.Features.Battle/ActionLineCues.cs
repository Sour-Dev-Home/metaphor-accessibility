namespace Metaphor.Features.Battle;

/// <summary>The hit sounds before an action line (#636, the maintainer's decision of 2026-12-05): one per target, each
/// the target's placed hit cue (<see cref="PlacedHitCue"/>), the first at once and the rest
/// <see cref="SpacingMilliseconds"/> apart, at most <see cref="MostCues"/>, so an attack on every enemy stays under
/// half a second. Past the cap they are the first, middle and last target, so the sounds still span the field from
/// left to right. A new line drops the last line's sounds still waiting, as a sound heard late tells the wrong moment.
/// Safe to call from several threads.</summary>
/// <remarks>The mixer plays <see cref="Metaphor.Core.Cues.CueMixer.CueChannels"/> (2) cues at once and drops one with
/// none free. At this spacing the third sound starts at 0.3 s, after the first has ended: sound set 3's recorded hits
/// last 0.23 and 0.25 s (data/sounds), the notes 0.14 s at most (CueCatalogue).</remarks>
public sealed class ActionLineCues(TimeProvider time)
{
    /// <summary>The most hit sounds one action line plays.</summary>
    public const int MostCues = 3;

    /// <summary>The time between one target's hit sound and the next's.</summary>
    public const int SpacingMilliseconds = 150;

    private readonly Lock gate = new();
    private readonly List<ITimer> waiting = [];

    /// <summary>The targets that sound, from <paramref name="targets"/> in left-to-right order: all of them up to
    /// <see cref="MostCues"/>, else the first, the middle and the last.</summary>
    public static IReadOnlyList<T> Picked<T>(IReadOnlyList<T> targets)
    {
        ArgumentNullException.ThrowIfNull(targets);
        return targets.Count <= MostCues ? targets : [targets[0], targets[(targets.Count - 1) / 2], targets[^1]];
    }

    /// <summary>How long after the last hit sound starts the action's result sound starts (#2284): the hit sounds last
    /// 0.25 s at most (see the remarks), and 300 ms is the research's spacing for sounds told apart
    /// (docs/contributors/explanation/sound-vocabulary-scan-rumble-research.md#battle-earcons-2284).</summary>
    public const int ResultAfterMilliseconds = 300;

    /// <summary>When the result sound starts after the line's first hit sound, for <paramref name="hitSounds"/> hit
    /// sounds before it (all of them, before <see cref="Picked{T}"/> caps them): at once with none.</summary>
    public static int ResultDelay(int hitSounds) => hitSounds <= 0
        ? 0
        : (Math.Min(hitSounds, MostCues) - 1) * SpacingMilliseconds + ResultAfterMilliseconds;

    /// <summary>Plays <paramref name="cues"/>' picked sounds, the first now; any still waiting from before are
    /// dropped.</summary>
    public void Play(IReadOnlyList<Action> cues) => Play(cues, null);

    /// <summary>Plays <paramref name="cues"/>' picked sounds, the first now, then <paramref name="result"/>, the
    /// action's hit result sound (#2284), <see cref="ResultDelay"/> after the first; any still waiting from before are
    /// dropped.</summary>
    public void Play(IReadOnlyList<Action> cues, Action? result)
    {
        ArgumentNullException.ThrowIfNull(cues);
        var picked = Picked(cues);
        var resultAt = ResultDelay(cues.Count);
        lock (gate)
        {
            foreach (var timer in waiting)
            {
                timer.Dispose();
            }
            waiting.Clear();
            for (var i = 1; i < picked.Count; i++)
            {
                var cue = picked[i];
                // Kept here until the next line, so a timer is never collected before it fires.
                waiting.Add(time.CreateTimer(
                    _ => cue(), null, TimeSpan.FromMilliseconds(i * SpacingMilliseconds), Timeout.InfiniteTimeSpan));
            }
            if (result is not null && resultAt > 0)
            {
                waiting.Add(time.CreateTimer(
                    _ => result(), null, TimeSpan.FromMilliseconds(resultAt), Timeout.InfiniteTimeSpan));
            }
        }
        if (picked.Count > 0)
        {
            picked[0]();
        }
        if (result is not null && resultAt == 0)
        {
            result();
        }
    }
}
