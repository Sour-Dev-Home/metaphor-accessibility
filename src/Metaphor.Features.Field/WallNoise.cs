using System.Numerics;
using Metaphor.Core.Cues;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>What the wall tones play (#1085 round 2): today's pitched tones, or an unpitched noise hum.</summary>
public enum WallSound
{
    /// <summary>A pitched tone per direction, all four sides: today's.</summary>
    Tone,

    /// <summary>A hum of band-passed noise with no pitch, on the nearest two walls only.</summary>
    Noise,

    /// <summary>A soft, harmonically rich pad from the sound files (<see cref="NavSamples.Pad"/>), on the nearest two
    /// walls only (#1085, #903): its high partials give the behind muffle something to cut.</summary>
    Pad,
}

/// <summary>The walls' noise hum (#1085 round 2): a seamless loop of noise band-passed to <see cref="LowHertz"/> to
/// <see cref="HighHertz"/>, made in code (ADR 0019, no samples per ADR 0030). With no pitch it can't clash with the
/// music's key. The band is the research's centre of about 110 to 220 Hz
/// (docs/contributors/explanation/sound-palette-research.md), [NEEDS VERIFICATION] by ear.
/// <para>Each loop is built in the frequency domain: every FFT bin inside the band gets the same magnitude and a random
/// phase, and an inverse FFT turns it into the waveform. Every component is a whole number of cycles over the loop, so
/// its end meets its start with no click. Each direction has its own seed, so two walls don't fuse into one sound in
/// the middle.</para></summary>
public static class WallNoise
{
    /// <summary>The band's low edge.</summary>
    public const double LowHertz = 110;

    /// <summary>The band's high edge.</summary>
    public const double HighHertz = 220;

    /// <summary>The loop's length in samples: 2^17, about 3 s at <see cref="CueWave.SampleRate"/>, long enough that
    /// the repeat isn't heard as a rhythm.</summary>
    public const int LoopSamples = 1 << 17;

    /// <summary>The wall tones' reference RMS level, that of the shipped <c>wall-ahead.wav</c> as the mixer reads it
    /// (folded to mono, about -16.7 dBFS; a test checks it). The tones and the pad (<c>WallPadRecipes</c>) sit at
    /// this level; the noise sits <see cref="BoostDecibels"/> above it.</summary>
    public const double Rms = 0.147;

    /// <summary>How much louder than <see cref="Rms"/> the noise loop is (#1085, maintainer, by ear 2026-12-01: noise won the A/B
    /// and was a little quiet at <c>wallVolume</c> 100, its maximum). The tones and the pad don't get it.</summary>
    public const double BoostDecibels = 2;

    /// <summary>The noise loop's RMS level: <see cref="Rms"/> raised by <see cref="BoostDecibels"/> (about -14.7
    /// dBFS).</summary>
    public static readonly double LoopRms = Rms * Math.Pow(10, BoostDecibels / 20);

    private static readonly Lazy<CueSample>[] Loops = Enum.GetValues<WallDirection>()
        .Select(direction => new Lazy<CueSample>(() =>
            CueSample.FromSamples($"wall-noise-{direction}", Generate(1085 + (int)direction))))
        .ToArray();

    /// <summary>The settings file's <c>field.wallSound</c>: tone, noise (the default) or pad.</summary>
    public static SettingChoice Choice { get; } = new(
        "field", "wallSound", ["tone", "noise", "pad"], ["tone", "noise", "pad"], (int)WallSound.Noise)
    {
        Spoken = "Wall sound",
        Description = "What the wall tones play (`wallTones`): tone, a pitched tone on all four sides; noise, an " +
            "unpitched hum of low band-passed noise on the nearest two walls only, so it can't clash with the " +
            "music; pad, a soft low chord-like voice on the nearest two walls, brighter than the noise so the " +
            "behind muffle (`behindMuffle`) dulls it clearly. Testing.",
        Order = 2105,
    };

    /// <summary>The wall sound <paramref name="settings"/> give.</summary>
    public static WallSound From(ModSettings settings) => (WallSound)Choice.From(settings);

    /// <summary>The noise loop a direction plays, made on first use.</summary>
    public static CueSample Loop(WallDirection direction) => Loops[(int)direction].Value;

    /// <summary>Makes every loop now, so the first noise probe doesn't build them on the thread that ticks the walls.
    /// </summary>
    public static void Warm()
    {
        foreach (var loop in Loops)
        {
            _ = loop.Value;
        }
    }

    /// <summary>One loop of <see cref="LoopSamples"/> samples of band-passed noise at <see cref="LoopRms"/>, from
    /// <paramref name="seed"/>: the same seed gives the same loop.</summary>
    public static float[] Generate(int seed)
    {
        var spectrum = new Complex[LoopSamples];
        var binHertz = (double)CueWave.SampleRate / LoopSamples;
        var state = (ulong)seed;
        for (var k = (int)Math.Ceiling(LowHertz / binHertz); k <= (int)Math.Floor(HighHertz / binHertz); k++)
        {
            spectrum[k] = Complex.FromPolarCoordinates(1, 2 * Math.PI * Next(ref state));
        }
        Fft(spectrum);
        // Only positive bins are set, so the real part is the band's signal (the negative half would mirror it).
        var wave = spectrum.Select(value => value.Real).ToArray();
        var scale = LoopRms / Math.Sqrt(wave.Average(value => value * value));
        return wave.Select(value => (float)(value * scale)).ToArray();
    }

    // A uniform number in [0, 1) from SplitMix64: seeded and repeatable, not for security.
    private static double Next(ref ulong state)
    {
        var z = state += 0x9E3779B97F4A7C15UL;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return ((z ^ (z >> 31)) >> 11) * (1.0 / (1UL << 53));
    }

    // An in-place iterative radix-2 FFT; its length is a power of two. The sign of the exponent doesn't matter here:
    // the phases are random, so forward and inverse give the same kind of signal.
    private static void Fft(Complex[] data)
    {
        var n = data.Length;
        for (int i = 1, j = 0; i < n; i++)
        {
            var bit = n >> 1;
            for (; (j & bit) != 0; bit >>= 1)
            {
                j ^= bit;
            }
            j ^= bit;
            if (i < j)
            {
                (data[i], data[j]) = (data[j], data[i]);
            }
        }
        for (var length = 2; length <= n; length <<= 1)
        {
            var step = Complex.FromPolarCoordinates(1, 2 * Math.PI / length);
            for (var start = 0; start < n; start += length)
            {
                var w = Complex.One;
                for (var k = 0; k < length / 2; k++)
                {
                    var even = data[start + k];
                    var odd = data[start + k + (length / 2)] * w;
                    data[start + k] = even + odd;
                    data[start + k + (length / 2)] = even - odd;
                    w *= step;
                }
            }
        }
    }
}
