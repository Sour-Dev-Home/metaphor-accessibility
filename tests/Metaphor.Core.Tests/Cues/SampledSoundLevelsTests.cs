using Metaphor.Core.Cues;

namespace Metaphor.Core.Tests.Cues;

/// <summary>Sound set 3's sampled levels after the maintainer's 2026-12-05 by-ear pass (#636): the bump 3 dB louder,
/// the exit sonar as loud as people and objects, and a softer, longer person sample.</summary>
[Trait("Category", "Unit")]
public sealed class SampledSoundLevelsTests
{
    /// <summary>#1655's bump, measured with <see cref="Loudness"/> before the by-ear pass.</summary>
    private const double FirstBumpLufs = -23.2;

    [Fact]
    public void TheBumpIsThreeDecibelsLouderThanItsFirstCut()
    {
        Assert.InRange(Loudness(Load("sampled-bump.wav")) - FirstBumpLufs, 2.5, 3.5);
    }

    [Fact]
    public void TheExitSonarIsAsLoudAsPeopleAndObjects()
    {
        // By ear the first exit sample was quiet: 7 LU under objects. Kept within 3 LU of each.
        var exits = Loudness(Load("sampled-sonar-exits.wav"));

        Assert.InRange(exits - Loudness(Load("sampled-sonar-people.wav")), -3, 3);
        Assert.InRange(exits - Loudness(Load("sampled-sonar-objects.wav")), -3, 3);
    }

    [Fact]
    public void ThePersonSampleIsSoftAndLong()
    {
        // By ear the first person sample (98 ms, 1.4 ms attack) was too sharp and too short.
        var people = Load("sampled-sonar-people.wav");

        Assert.InRange(people.Length * 1000.0 / CueWave.SampleRate, 350, 500);
        Assert.True(AttackMilliseconds(people) >= 8, $"attack {AttackMilliseconds(people):F1} ms");
    }

    private static float[] Load(string name)
    {
        var path = Path.Combine(SampledSoundsTests.Sounds, name);
        var sample = CueSample.Parse(name, File.ReadAllBytes(path), out var problem);
        Assert.True(sample is not null, $"{name}: {problem}");
        return sample!.Samples.ToArray();
    }

    /// <summary>Milliseconds from the first sample above 1% of the peak to the first at 90% of it.</summary>
    private static double AttackMilliseconds(float[] samples)
    {
        var peak = samples.Max(Math.Abs);
        var start = Array.FindIndex(samples, s => Math.Abs(s) >= 0.01f * peak);
        var top = Array.FindIndex(samples, s => Math.Abs(s) >= 0.9f * peak);
        return (top - start) * 1000.0 / CueWave.SampleRate;
    }

    /// <summary>The loudest momentary loudness (ITU-R BS.1770 K-weighting, 400 ms windows every 10 ms, no gating) of a
    /// sound followed by silence, in LUFS: how loud a short blip sounds, close to FFmpeg's <c>ebur128</c> M.</summary>
    internal static double Loudness(float[] samples)
    {
        var rate = (double)CueWave.SampleRate;
        var window = (int)(rate * 0.4);
        var padded = new double[samples.Length + window];
        for (var i = 0; i < samples.Length; i++)
        {
            padded[i] = samples[i];
        }
        var weighted = Biquad(Biquad(padded, Shelf(rate)), HighPass(rate));
        var sum = 0.0;
        var best = 0.0;
        for (var i = 0; i < weighted.Length; i++)
        {
            sum += weighted[i] * weighted[i];
            if (i >= window)
            {
                sum -= weighted[i - window] * weighted[i - window];
            }
            if (i >= window - 1 && (i + 1) % (int)(rate / 100) == 0)
            {
                best = Math.Max(best, sum / window);
            }
        }
        return -0.691 + 10 * Math.Log10(Math.Max(best, 1e-12));
    }

    // The K-weighting stages as RBJ biquads at the sample rate: a +4 dB shelf above 1.5 kHz and a 38 Hz high-pass.
    // These are pyloudnorm's approximate parameters (https://github.com/csteinmetz1/pyloudnorm, MIT, master at
    // b8d67bfd, pyloudnorm/meter.py lines 209-210, values only, no code copied), within about 0.1 LU of BS.1770's stages; the tests compare
    // sounds with each other, so that is close enough.
    private static double[] Shelf(double rate)
    {
        var a = Math.Pow(10, 4.0 / 40);
        var w = 2 * Math.PI * 1500 / rate;
        var alpha = Math.Sin(w) / (2 / Math.Sqrt(2));
        var cos = Math.Cos(w);
        var root = 2 * Math.Sqrt(a) * alpha;
        return [a * ((a + 1) + (a - 1) * cos + root), -2 * a * ((a - 1) + (a + 1) * cos),
            a * ((a + 1) + (a - 1) * cos - root), (a + 1) - (a - 1) * cos + root, 2 * ((a - 1) - (a + 1) * cos),
            (a + 1) - (a - 1) * cos - root];
    }

    private static double[] HighPass(double rate)
    {
        var w = 2 * Math.PI * 38 / rate;
        var alpha = Math.Sin(w) / (2 * 0.5);
        var cos = Math.Cos(w);
        return [(1 + cos) / 2, -(1 + cos), (1 + cos) / 2, 1 + alpha, -2 * cos, 1 - alpha];
    }

    private static double[] Biquad(double[] x, double[] c)
    {
        var y = new double[x.Length];
        double x1 = 0, x2 = 0, y1 = 0, y2 = 0;
        for (var i = 0; i < x.Length; i++)
        {
            y[i] = (c[0] * x[i] + c[1] * x1 + c[2] * x2 - c[4] * y1 - c[5] * y2) / c[3];
            (x2, x1, y2, y1) = (x1, x[i], y1, y[i]);
        }
        return y;
    }
}
