using Metaphor.Core.Cues;

namespace Metaphor.Features.Field;

/// <summary>The sonar's mix math (#928, #1110): the volume, low-pass cutoff and pitch a thing sounds at for its
/// distance and height, and each kind's fallback pitch. Pure functions, split from <c>Sonar.cs</c> (#1085).</summary>
public sealed partial class Sonar
{
    /// <summary>The volume at <see cref="Beacon.ArrivalDistance"/> or nearer on the curve route pings
    /// scale from; the sonar's own loudest volume is its setting (<see cref="SonarLimits.Loudest"/>, 70).
    /// </summary>
    public const int NearVolume = 85;

    /// <summary>The volume at the nearby list's radius.</summary>
    public const int FarVolume = 18;

    /// <summary>The low-pass cutoff at <see cref="Beacon.ArrivalDistance"/> or nearer: open across the broadband
    /// range.</summary>
    public const double NearCutoffHertz = CueWave.BroadbandHertz;

    /// <summary>The low-pass cutoff at the edge of the nearby list's radius (#928: farther means quieter and duller).
    /// </summary>
    public const double FarCutoffHertz = 1000;

    /// <summary>Playback pitch multiplier for a thing at or above <see cref="Nearby.HeightThreshold"/> (#928, from
    /// #650).</summary>
    public const double AbovePitch = 1.25;

    /// <summary>Playback pitch multiplier for a thing at or below <c>-HeightThreshold</c> (#928, from #650).</summary>
    public const double BelowPitch = 0.8;

    /// <summary>Low-pass ceiling for a thing well below the player (#928, from #650).</summary>
    public const double BelowCutoffHertz = 900;

    /// <summary>A kind's base pitch when playing synthesized tones: people E4, objects B5, exits E3 and pickups E6
    /// (#1584), separated across octaves so they stay distinct even without sample files.</summary>
    public static double Hertz(SonarKind kind) => kind switch
    {
        SonarKind.People => 330,
        SonarKind.Objects => 988,
        SonarKind.Pickups => 1319,
        _ => 165,
    };

    /// <summary>The volume for a ground <paramref name="distance"/> within <paramref name="maxRadius"/>:
    /// <see cref="NearVolume"/> at <see cref="Beacon.ArrivalDistance"/> or nearer, falling linearly to
    /// <see cref="FarVolume"/> at the radius.</summary>
    public static int Volume(double distance, double maxRadius = Nearby.Radius) =>
        NearVolume - (int)Math.Round((NearVolume - FarVolume) * Fraction(distance, maxRadius));

    /// <summary>The sonar's volume for a ground <paramref name="distance"/> (#1110): <paramref name="loudest"/> at
    /// <see cref="Beacon.ArrivalDistance"/> or nearer, falling to <paramref name="quietest"/> (never above
    /// <paramref name="loudest"/>) at the radius on a curve that drops fastest close by (#1085: the square of the
    /// distance left, so near and middle differ more than on a straight line).</summary>
    public static int Volume(double distance, double maxRadius, int loudest, int quietest)
    {
        var low = Math.Min(quietest, loudest);
        var left = 1 - Fraction(distance, maxRadius);
        return low + (int)Math.Round((loudest - low) * left * left);
    }

    /// <summary>The least volume the pickup voice falls to at the edge of its range (#2516), before its share and trim.
    /// The mod's choice: a held tone's amplitude goes with the square of its volume (<c>CueMixer.Gain</c>), so 35 of 70
    /// is 12 dB down, where the other kinds' 14 is 28 dB down.</summary>
    public const int PickupFarVolume = 35;

    /// <summary>The volume <paramref name="kind"/> sounds at for a ground <paramref name="distance"/> within
    /// <paramref name="range"/>: pickups fall in a straight line to <see cref="PickupFarVolume"/> or the quietest
    /// setting, whichever is louder (#2516), the rest as <see cref="Volume(double, double, int, int)"/>.</summary>
    public static int VolumeOf(SonarKind kind, double distance, double range, SonarLimits limits)
    {
        if (kind != SonarKind.Pickups)
        {
            return Volume(distance, range, limits.Loudest, limits.Quietest);
        }
        var low = Math.Min(Math.Max(PickupFarVolume, limits.Quietest), limits.Loudest);
        return limits.Loudest - (int)Math.Round((limits.Loudest - low) * Fraction(distance, range));
    }

    /// <summary>How far along a ground <paramref name="distance"/> is from <see cref="Beacon.ArrivalDistance"/> (0) to
    /// <paramref name="maxRadius"/> (1).</summary>
    public static double Fraction(double distance, double maxRadius = Nearby.Radius) =>
        Math.Clamp((distance - Beacon.ArrivalDistance) / Math.Max(1, maxRadius - Beacon.ArrivalDistance), 0, 1);

    /// <summary>The low-pass cutoff for a ground <paramref name="distance"/> within <paramref name="maxRadius"/> and a
    /// vertical offset <paramref name="height"/> (#928: farther is duller; above is brighter, below is duller).
    /// </summary>
    public static double CutoffHertz(double distance, double height = 0, double maxRadius = Nearby.Radius)
    {
        var cutoff = NearCutoffHertz * Math.Pow(FarCutoffHertz / NearCutoffHertz, Fraction(distance, maxRadius));
        if (height >= Nearby.HeightThreshold)
        {
            return Math.Min(NearCutoffHertz, cutoff * 1.6);
        }
        if (height <= -Nearby.HeightThreshold)
        {
            return Math.Min(cutoff, BelowCutoffHertz);
        }
        return cutoff;
    }

    /// <summary>The pitch multiplier for a vertical offset <paramref name="height"/> (#928, moved from #650): higher
    /// above <see cref="Nearby.HeightThreshold"/>, lower below <c>-HeightThreshold</c>, 1 on the same level.</summary>
    public static double PitchForHeight(double height) =>
        height >= Nearby.HeightThreshold ? AbovePitch : height <= -Nearby.HeightThreshold ? BelowPitch : 1.0;
}
