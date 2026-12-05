namespace Metaphor.Features.Field;

/// <summary>The sonar's shared beat grid (#1085, testing as <see cref="FieldFeature.SonarGrid"/>): every sounding voice
/// owns one slot of a round, people first, then objects, then exits, each kind's voices in channel order. Slots are
/// packed densely, one spacing apart or as long as the sound if that is longer, so no two sonar sounds ever play at
/// once and a round is only as long as the voices in it. Exits keep their slot and sound in every
/// <see cref="SonarLimits.Every"/>th round (every round with the sampled sounds, #636), on the same clock,
/// so they never drift against the others.</summary>
public static class SonarGrid
{
    /// <summary>One voice the grid places: its channel index, its kind and how long its sound lasts.</summary>
    public readonly record struct Voice(int Channel, SonarKind Kind, int SoundMilliseconds);

    /// <summary>Where a voice sounds: <paramref name="Offset"/> into a loop of <paramref name="Loop"/> milliseconds.
    /// </summary>
    public readonly record struct Place(int Offset, int Loop);

    /// <summary>Each of <paramref name="voices"/>' place, by channel. A round is at least two spacings, so a lone sound
    /// still rests at least a spacing before it comes round again.</summary>
    public static IReadOnlyDictionary<int, Place> Plan(IReadOnlyList<Voice> voices, SonarLimits limits)
    {
        ArgumentNullException.ThrowIfNull(voices);
        var spacing = Math.Max(1, limits.SpacingMilliseconds);
        var ordered = voices.OrderBy(v => v.Kind).ThenBy(v => v.Channel).ToList();
        var offsets = new Dictionary<int, int>();
        var at = 0;
        foreach (var voice in ordered)
        {
            offsets[voice.Channel] = at;
            at += Math.Max(spacing, voice.SoundMilliseconds);
        }
        // Rounded up to whole tens of milliseconds, a whole number of frames, so every loop keeps the same clock.
        var round = (Math.Max(at, 2 * spacing) + 9) / 10 * 10;
        return ordered.ToDictionary(
            v => v.Channel, v => new Place(offsets[v.Channel], round * limits.Every(v.Kind)));
    }
}
