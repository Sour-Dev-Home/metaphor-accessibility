using Metaphor.Core.Cues;

namespace Metaphor.Features.Field;

/// <summary>How near a sonar thing or a wall is, in three steps (#904).</summary>
public enum DistanceTier
{
    /// <summary>The nearest third of the range: an insistent quick double ping.</summary>
    Close,

    /// <summary>The middle third: a two-tone ping.</summary>
    Medium,

    /// <summary>The farthest third: one soft ping.</summary>
    Far,
}

/// <summary>Distance in three tiers instead of a continuous volume (#904, <see cref="FieldFeature.DistanceTiers"/>):
/// the sonar and the wall tones each play a tier's own ping pattern at the tier's fixed volume, so the distance is
/// recognised by its rhythm, not judged by its loudness. The tiers split the range in thirds. Each pattern is a loop
/// that <c>tools/Metaphor.NavSounds</c> renders to <c>data/sounds/</c>, a bright one for the sonar
/// (<c>tier-*.wav</c>) and a hollow one an octave down for the walls (<c>wall-tier-*.wav</c>); the sonar's kind and
/// the wall's direction shift the loop's pitch (<see cref="SonarPitch"/>, <see cref="WallPitch"/>). With the sound
/// files off, the steady tones play at the tier's volume.
/// <para>The idea of distance tiers comes from Coswars (MERLIN), a blind-accessible shooter, from its public blog
/// pages (coswars.com, read 2026-11-24); idea only, no code involved (CREDITS.md).</para></summary>
public static class DistanceTiers
{
    /// <summary>The sonar's volume at each tier, within the sound cue volume: close is <see cref="Sonar.NearVolume"/>.
    /// </summary>
    public static int SonarVolume(DistanceTier tier) => tier switch
    {
        DistanceTier.Close => Sonar.NearVolume,
        DistanceTier.Medium => 55,
        _ => 30,
    };

    /// <summary>A wall's volume at each tier, as a share of <paramref name="wallVolume"/>: all of it close, 65% at
    /// medium, 35% far.</summary>
    public static int WallVolume(DistanceTier tier, int wallVolume) => wallVolume * tier switch
    {
        DistanceTier.Close => 100,
        DistanceTier.Medium => 65,
        _ => 35,
    } / 100;

    /// <summary>The tier for <paramref name="fraction"/> of the range, 0 at its near end and 1 at its far end.</summary>
    public static DistanceTier Of(double fraction) =>
        fraction < 1.0 / 3 ? DistanceTier.Close : fraction < 2.0 / 3 ? DistanceTier.Medium : DistanceTier.Far;

    /// <summary>The ping pattern a tier loops, for the generator: far one soft ping a second, medium a high then low
    /// ping a second, close a quick double ping every half second.</summary>
    public static IReadOnlyList<ToneStep> Steps(DistanceTier tier) => tier switch
    {
        DistanceTier.Close => [new(1175, 50), new(0, 60), new(1175, 50), new(0, 340)],
        DistanceTier.Medium => [new(988, 80), new(0, 40), new(740, 80), new(0, 800)],
        _ => [new(880, 70), new(0, 930)],
    };

    /// <summary>The sonar loop's pitch for a kind, keeping people, objects and exits apart: people as rendered,
    /// objects a fourth up, exits a fourth down.</summary>
    public static double SonarPitch(SonarKind kind) => kind switch
    {
        SonarKind.People => 1.0,
        SonarKind.Objects => 4.0 / 3,
        _ => 3.0 / 4,
    };

    /// <summary>The wall loop's pitch for a direction, as the steady pads keep ahead highest and behind lowest: ahead
    /// as rendered, the sides a tone down, behind a fourth down.</summary>
    public static double WallPitch(WallDirection direction) => direction switch
    {
        WallDirection.Ahead => 1.0,
        WallDirection.Behind => 3.0 / 4,
        _ => 8.0 / 9,
    };
}
