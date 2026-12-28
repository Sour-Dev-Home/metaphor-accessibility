using Metaphor.Core.Cues;
using Metaphor.Features.Field;

namespace Metaphor.NavSounds;

/// <summary>The enemy drone's three timbres (#2487, the maintainer's decision of 2026-12-28: "a consistent swell or hum",
/// held, never higher): a bowed string, a soft horn and a warm hum, all at <see cref="EnemyDrone.Hertz"/>, which the
/// mixer plays lower or higher for the second and third enemy. Each is a stack of harmonics, every one a whole number of
/// cycles over the loop, as is every slow drift, so the loop wraps with no click; nothing strikes, and nothing passes
/// <see cref="TopHertz"/>, so nothing is shrill. Our own synthesis, no samples (ADR 0030).</summary>
public static class EnemyDroneRecipes
{
    /// <summary>How long each loop lasts; every frequency is a multiple of 1/<see cref="Seconds"/> Hz.</summary>
    public const int Seconds = 4;

    /// <summary>The highest harmonic: the brightest version stays below the band where a held sound turns shrill.
    /// </summary>
    public const double TopHertz = 2400;

    /// <summary>The cello's and the horn's level, RMS against full scale: at <see cref="EnemyDrone.NearVolume"/> it is
    /// about as loud as the sonar's sounds are at full volume, as the mixer renders both (tests check it).</summary>
    public const double Level = 0.3;

    /// <summary>How much louder by RMS the hum is, so the three are about equally loud by the A-weighting curve (IEC
    /// 61672-1): it has the least in the upper band the ear hears best.</summary>
    public const double HumTrimDecibels = 2;

    // The slow swell: how much of the level it takes away at its lowest, once a loop.
    private const double SwellDepth = 0.15;

    /// <summary>The three files, centred (the mixer places them).</summary>
    public static IEnumerable<NavSound> All() => Enum.GetValues<SightZoneSound>()
        .Select(sound => new NavSound(SightZoneSounds.FileName(sound), Synth.Wav(Render(sound), 0)));

    /// <summary>One version's loop, mono.</summary>
    public static double[] Render(SightZoneSound sound) => sound switch
    {
        SightZoneSound.Horn => Scale(Swelled(Harmonics(HornLevel, 0.25, 0.3, 200)), 0),
        SightZoneSound.Hum => Scale(Swelled(Harmonics(HumLevel, 0.25, 0.5, 300)), HumTrimDecibels),
        _ => Scale(Swelled(Bowed()), 0),
    };

    // A cello's body: a string's falling harmonics lifted around 250, 450 and 1000 Hz.
    private static double CelloLevel(int n, double hertz) =>
        1.0 / n * (0.4 + (0.8 * Peak(hertz, 250, 120)) + (1.1 * Peak(hertz, 450, 200)) + (1.3 * Peak(hertz, 1000, 400)));

    // A horn played softly: strongest low down, with a round lift near 400 Hz and little left past 1 kHz.
    private static double HornLevel(int n, double hertz) =>
        (0.35 + Peak(hertz, 400, 220)) / (1 + ((hertz / 700) * (hertz / 700) * (hertz / 700)));

    // The hum: the note, its octave and a trace of the next two.
    private static double HumLevel(int n, double hertz) => n switch
    {
        1 => 1,
        2 => 0.7,
        3 => 0.4,
        4 => 0.15,
        _ => 0,
    };

    // The string, with the bow's breath: a little noise around the body's middle, quiet under the note.
    private static double[] Bowed()
    {
        var tone = Harmonics(CelloLevel, 0.25, 0.35, 100);
        var noise = new Synth.Noise(NavSoundSet.Seed + 2487);
        var bow = Synth.BandPassLoop([.. tone.Select(_ => noise.Next())], 800, 0.5);
        var level = 0.06 * Rms(tone) / Rms(bow);
        return [.. tone.Select((value, i) => value + (level * bow[i]))];
    }

    // Harmonics of the drone's pitch at the levels given, each with a quieter copy a hair above it (a slow chorus) and
    // its own random phase, so the wave has no spikes.
    private static double[] Harmonics(Func<int, double, double> levelOf, double spread, double copy, uint seed)
    {
        var phases = new Synth.Noise(NavSoundSet.Seed + seed);
        var partials = new List<(double Hertz, double Level, double Phase)>();
        for (var n = 1; n * EnemyDrone.Hertz <= TopHertz; n++)
        {
            var hertz = n * EnemyDrone.Hertz;
            var level = levelOf(n, hertz);
            if (level > 0)
            {
                partials.Add((hertz, level, phases.Next()));
                partials.Add((hertz + (spread * (1 + (n / 4))), level * copy * 0.5, phases.Next()));
            }
        }
        var samples = new double[Seconds * Synth.SampleRate];
        for (var i = 0; i < samples.Length; i++)
        {
            var seconds = i / (double)Synth.SampleRate;
            foreach (var (hertz, level, phase) in partials)
            {
                samples[i] += level * Synth.Sin((hertz * seconds) + phase);
            }
        }
        return samples;
    }

    private static double[] Swelled(double[] samples) =>
        [.. samples.Select((value, i) => value * (1 - (SwellDepth * (1 + Synth.Sin(i / (double)samples.Length)) / 2)))];

    // A smooth bump of 1 at the centre, a quarter at one width off.
    private static double Peak(double hertz, double centre, double width)
    {
        var off = (hertz - centre) / width;
        return 1 / ((1 + (off * off)) * (1 + (off * off)));
    }

    private static double[] Scale(double[] samples, double decibels)
    {
        var scale = Level * Math.Pow(10, decibels / 20) / Rms(samples);
        return [.. samples.Select(value => value * scale)];
    }

    private static double Rms(double[] samples) => Math.Sqrt(samples.Sum(value => value * value) / samples.Length);
}
