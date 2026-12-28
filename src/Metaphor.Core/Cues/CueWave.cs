namespace Metaphor.Core.Cues;

/// <summary>Turns a cue's notes into sound (ADR 0019): 16-bit PCM, each note faded in and out so it starts and stops
/// without a click, placed left to right by equal-power panning.</summary>
public static class CueWave
{
    /// <summary>Samples per second.</summary>
    public const int SampleRate = 44100;

    /// <summary>The peak at volume 100, as a fraction of full scale, leaving headroom below clipping.</summary>
    public const double MaxPeak = 0.8;

    /// <summary>The cutoff of the muffle a cue behind the listener gets (#903): a one-pole low-pass at this frequency
    /// takes the high band, where front and back differ, down by about 6 dB per octave above it. The mod's own choice
    /// until a by-ear check tunes it.</summary>
    public const double MuffleHertz = 1200;

    /// <summary>The highest partial a broadband held tone carries (#839): about where the outer ear's height and
    /// front/back filtering ends (docs/raw-sources/elevation-cues-advice-check-2026-11-24.md).</summary>
    public const double BroadbandHertz = 12000;

    /// <summary>The most partials a broadband held tone sums, so a low tone stays cheap.</summary>
    public const int MaxPartials = 48;

    /// <summary>The far ear's gain floor at full lateral pan when head-shadow stereo is on (#1035), so a sound fully on
    /// one side leaves the far ear quieter rather than dead silent.</summary>
    public const double HeadShadowFloor = 0.22;

    /// <summary>The far ear's interaural time delay at full lateral pan, in seconds (#1035): 0.6 ms, about a human
    /// head's acoustic path difference.</summary>
    public const double MaxItdSeconds = 0.0006;

    /// <summary>The far ear's low-pass cutoff at full lateral pan when head-shadow stereo is on (#1035).</summary>
    public const double HeadShadowMinHertz = 1800;

    /// <summary>How much of its level a throbbing tone (<see cref="HeldTone.ThrobHertz"/>) loses at its quietest: down to
    /// 0.35 of it, about 9 dB, so it never falls silent.</summary>
    public const double ThrobDepth = 0.65;

    // The bound of the partial sums of sin(nx)/n, the Wilbraham-Gibbs constant Si(π), so a broadband tone scaled by it
    // never peaks above its sine.
    private const double SawBound = 1.8519370519824662;

    // Each note's fade in and fade out.
    private const int RampMilliseconds = 5;

    /// <summary>The coefficient of a one-pole low-pass with its cutoff at <paramref name="hertz"/>:
    /// <c>1 - e^(-2π·hertz/rate)</c>, 1 (no filtering) at or above half the sample rate.</summary>
    public static double LowPassCoefficient(double hertz) =>
        hertz >= SampleRate / 2.0 ? 1 : 1 - Math.Exp(-2 * Math.PI * Math.Max(hertz, 0) / SampleRate);

    /// <summary>One step of a one-pole low-pass: <paramref name="state"/> moves toward <paramref name="input"/> by
    /// <paramref name="coefficient"/> of the way and is returned. At 1 the input passes exactly.</summary>
    public static double LowPass(double input, double coefficient, ref double state)
    {
        state = coefficient >= 1 ? input : state + (coefficient * (input - state));
        return state;
    }

    /// <summary>A throb's gain <paramref name="turns"/> whole throbs in: 1 at the start of each, down to 1 -
    /// <see cref="ThrobDepth"/> halfway and back, smoothly.</summary>
    public static double Throb(double turns) => 1 - (ThrobDepth * (1 - Math.Cos(2 * Math.PI * turns)) / 2);

    /// <summary>How many partials a broadband tone at <paramref name="hertz"/> sums: every harmonic up to
    /// <see cref="BroadbandHertz"/>, at most <see cref="MaxPartials"/>, and at least the fundamental.</summary>
    public static int Partials(double hertz) =>
        hertz <= 0 ? 1 : Math.Clamp((int)(BroadbandHertz / hertz), 1, MaxPartials);

    /// <summary>A broadband wave at <paramref name="phase"/> (radians): the sum of <paramref name="partials"/>
    /// harmonics, each at 1/n of the fundamental, a band-limited sawtooth scaled so it never peaks above 1. One
    /// partial is the plain sine.</summary>
    public static double Broadband(double phase, int partials)
    {
        if (partials <= 1)
        {
            return Math.Sin(phase);
        }
        // sin(nx) by the recurrence sin(nx) = 2cos(x)sin((n-1)x) - sin((n-2)x): one sine and one cosine per sample.
        var twiceCos = 2 * Math.Cos(phase);
        var previous = 0.0;
        var current = Math.Sin(phase);
        var sum = current;
        for (var n = 2; n <= partials; n++)
        {
            var next = (twiceCos * current) - previous;
            previous = current;
            current = next;
            sum += current / n;
        }
        return sum / SawBound;
    }

    /// <summary>The peak sample at <paramref name="volume"/> (0 to 100). It follows the volume's square, so equal
    /// steps of the setting sound like roughly equal steps of loudness; 50 is a quarter of 100's peak.</summary>
    public static double Peak(int volume)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(volume, 0);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(volume, 100);
        return short.MaxValue * MaxPeak * (volume / 100.0) * (volume / 100.0);
    }

    /// <summary>The left and right gains for <paramref name="pan"/>, from -1 (left) through 0 (centre) to +1 (right):
    /// the cosine and sine of a quarter turn scaled by the pan, so their squares always sum to 1 and a sound keeps its
    /// loudness as it moves. A pan outside the range is clamped; one that isn't a number is the centre.</summary>
    public static (double Left, double Right) PanGains(double pan)
    {
        var clamped = double.IsNaN(pan) ? 0 : Math.Clamp(pan, -1, 1);
        var angle = (clamped + 1) * Math.PI / 4;
        return (Math.Cos(angle), Math.Sin(angle));
    }

    /// <summary>Equal-power left and right gains for <paramref name="pan"/> whose far ear stops at
    /// <see cref="HeadShadowFloor"/> instead of silence (#1035). The idea of a quieter, slightly delayed and low-passed
    /// far ear when HRTF is off comes from Unseen Desire 0.1.9 (heavenay.com/unseenDesire, Haru, GPL-3.0 per its docs,
    /// source not published; 0.1.9 release notes, no code read; CREDITS.md).</summary>
    public static (double Left, double Right) HeadShadowPanGains(double pan)
    {
        var clamped = double.IsNaN(pan) ? 0 : Math.Clamp(pan, -1, 1);
        var margin = Math.Asin(HeadShadowFloor);
        var angle = margin + ((clamped + 1) * ((Math.PI / 2) - (2 * margin)) / 2);
        return (Math.Cos(angle), Math.Sin(angle));
    }

    /// <summary>How many samples the far ear lags behind the near ear at <paramref name="pan"/> (#1035): 0 in the
    /// centre, up to <see cref="MaxItdSeconds"/> at full pan.</summary>
    public static double HeadShadowDelaySamples(double pan)
    {
        var clamped = double.IsNaN(pan) ? 0 : Math.Clamp(pan, -1, 1);
        return Math.Abs(clamped) * MaxItdSeconds * SampleRate;
    }

    /// <summary>The far ear's low-pass cutoff in hertz at <paramref name="pan"/> (#1035): open in the centre, falling
    /// to <see cref="HeadShadowMinHertz"/> at full pan.</summary>
    public static double HeadShadowCutoffHertz(double pan)
    {
        var clamped = double.IsNaN(pan) ? 0 : Math.Clamp(pan, -1, 1);
        var nyquist = SampleRate / 2.0;
        return nyquist * Math.Pow(HeadShadowMinHertz / nyquist, Math.Abs(clamped));
    }

    /// <summary>The cue's mono samples at <paramref name="volume"/> (0 to 100).</summary>
    public static short[] Samples(CueTone tone, int volume)
    {
        ArgumentNullException.ThrowIfNull(tone);
        var peak = Peak(volume);
        var lengths = tone.Steps.Select(step => step.Milliseconds * SampleRate / 1000).ToArray();
        var samples = new short[lengths.Sum()];
        var start = 0;
        for (var s = 0; s < lengths.Length; s++)
        {
            var length = lengths[s];
            var ramp = Math.Min(RampMilliseconds * SampleRate / 1000, length / 2);
            for (var i = 0; i < length; i++)
            {
                var edge = Math.Min(i, length - 1 - i);
                // A raised cosine: 0 at the note's first and last sample, 1 from the ramp's end on.
                var envelope = edge >= ramp ? 1.0 : 0.5 * (1 - Math.Cos(Math.PI * edge / ramp));
                var wave = Math.Sin(2 * Math.PI * tone.Steps[s].Hertz * i / SampleRate);
                samples[start + i] = (short)Math.Round(peak * envelope * wave);
            }
            start += length;
        }
        return samples;
    }

    /// <summary>Mono <paramref name="samples"/> placed at <paramref name="pan"/> as interleaved left and right
    /// frames.</summary>
    public static short[] Stereo(ReadOnlySpan<short> samples, double pan) => Stereo(samples, pan, headShadow: false);

    /// <summary>Mono <paramref name="samples"/> placed at <paramref name="pan"/> as interleaved left and right frames;
    /// with <paramref name="headShadow"/> (#1035), the far ear keeps <see cref="HeadShadowFloor"/>, lags by
    /// <see cref="HeadShadowDelaySamples"/> and passes through <see cref="LowPass"/> at
    /// <see cref="HeadShadowCutoffHertz"/>.</summary>
    public static short[] Stereo(ReadOnlySpan<short> samples, double pan, bool headShadow)
    {
        if (!headShadow)
        {
            var (left, right) = PanGains(pan);
            var frames = new short[samples.Length * 2];
            for (var i = 0; i < samples.Length; i++)
            {
                frames[2 * i] = (short)Math.Round(samples[i] * left);
                frames[(2 * i) + 1] = (short)Math.Round(samples[i] * right);
            }
            return frames;
        }
        var clamped = double.IsNaN(pan) ? 0 : Math.Clamp(pan, -1, 1);
        var (shadowLeft, shadowRight) = HeadShadowPanGains(clamped);
        var delay = (int)Math.Round(HeadShadowDelaySamples(clamped));
        var coeff = LowPassCoefficient(HeadShadowCutoffHertz(clamped));
        var leftDelayed = clamped > 0;
        var rightDelayed = clamped < 0;
        var total = samples.Length + delay;
        var shaded = new short[total * 2];
        var state = 0.0;
        for (var i = 0; i < total; i++)
        {
            var leftIndex = leftDelayed ? i - delay : i;
            var rightIndex = rightDelayed ? i - delay : i;
            double leftWave = leftIndex >= 0 && leftIndex < samples.Length ? samples[leftIndex] : 0;
            double rightWave = rightIndex >= 0 && rightIndex < samples.Length ? samples[rightIndex] : 0;
            if (leftDelayed)
            {
                leftWave = LowPass(leftWave, coeff, ref state);
            }
            else if (rightDelayed)
            {
                rightWave = LowPass(rightWave, coeff, ref state);
            }
            shaded[2 * i] = (short)Math.Round(leftWave * shadowLeft);
            shaded[(2 * i) + 1] = (short)Math.Round(rightWave * shadowRight);
        }
        return shaded;
    }
}
