using Metaphor.Features.Field;

namespace Metaphor.NavSounds;

/// <summary>The walls' pad (#1085, #903): a third wall voice beside the tones and the noise hum, a soft, breathy,
/// harmonically rich loop per direction. Each is a fundamental in the noise hum's band (<see cref="WallNoise.LowHertz"/>
/// to <see cref="WallNoise.HighHertz"/>), its harmonics up to <see cref="TopHertz"/> falling as 1/n^1.5 and each
/// doubled by a slightly detuned copy (a slow chorus, faster on the higher partials), under a breath of band-passed air
/// around 2.4 kHz. The air and the upper partials are what the behind muffle (a one-pole low-pass at
/// <see cref="Metaphor.Core.Cues.CueWave.MuffleHertz"/>) takes away, so a wall behind sounds duller than one ahead.
/// Every frequency is a whole number of cycles over the loop, so it wraps with no click; each loop is scaled to the
/// tones' reference RMS (<see cref="WallNoise.Rms"/>), so switching to the tones keeps the level.</summary>
public static class WallPadRecipes
{
    /// <summary>How long each loop lasts; every frequency is a multiple of 1/<see cref="Seconds"/> Hz.</summary>
    public const int Seconds = 4;

    /// <summary>The highest partial.</summary>
    public const double TopHertz = 5000;

    /// <summary>The breath's band centre.</summary>
    public const double BreathHertz = 2400;

    // The breath's RMS against the partials' (an amplitude ratio).
    private const double BreathLevel = 0.35;

    // How much of the level the loop's one slow swell takes away at its lowest.
    private const double SwellDepth = 0.12;

    /// <summary>A direction's fundamental: ahead A3, the sides E3 (to the nearest quarter hertz) and behind A2, an
    /// open fifth and octave like the tones' C4, G3, C3, so any two walls together stay consonant.</summary>
    public static double Hertz(WallDirection direction) => direction switch
    {
        WallDirection.Ahead => 220,
        WallDirection.Behind => 110,
        _ => 164.75,
    };

    /// <summary>The four pad files, one per direction, centred (the mixer places them).</summary>
    public static IEnumerable<NavSound> All() => Enum.GetValues<WallDirection>()
        .Select(direction => new NavSound(NavSamples.PadFileName(direction), Synth.Wav(Render(direction), 0)));

    /// <summary>A direction's loop, mono, at <see cref="WallNoise.Rms"/>.</summary>
    public static double[] Render(WallDirection direction)
    {
        var hertz = Hertz(direction);
        var total = Seconds * Synth.SampleRate;
        var seed = NavSoundSet.Seed + 90 + (uint)direction;
        var phases = new Synth.Noise(seed);
        var partials = new List<(double Hertz, double Level, double Phase)>();
        for (var n = 1; n * hertz <= TopHertz; n++)
        {
            var level = 1 / (n * Math.Sqrt(n));
            // Each partial and a copy a whole number of quarter hertz above it: they beat slowly low down, faster higher.
            var spread = Math.Ceiling(n / 3.0) / Seconds;
            partials.Add((n * hertz, level, phases.Next()));
            partials.Add((n * hertz + spread, level * 0.7, phases.Next()));
        }
        var tone = new double[total];
        for (var i = 0; i < total; i++)
        {
            var seconds = i / (double)Synth.SampleRate;
            var sum = 0.0;
            foreach (var (partial, level, phase) in partials)
            {
                sum += level * Synth.Sin((partial * seconds) + phase);
            }
            tone[i] = sum;
        }
        var breath = Synth.FilteredNoise(Seconds, seed + 1000, BreathHertz, 0.9, 0, 0, 1);
        var toneScale = 1 / Rms(tone);
        var breathScale = BreathLevel / Rms(breath);
        var mix = new double[total];
        for (var i = 0; i < total; i++)
        {
            var swell = 1 - (SwellDepth * (1 + Synth.Sin(i / (double)total)) / 2);
            mix[i] = swell * ((tone[i] * toneScale) + (breath[i] * breathScale));
        }
        var scale = WallNoise.Rms / Rms(mix);
        return mix.Select(value => value * scale).ToArray();
    }

    private static double Rms(double[] samples) => Math.Sqrt(samples.Sum(value => value * value) / samples.Length);
}
