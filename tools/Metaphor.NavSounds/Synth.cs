using System.Buffers.Binary;
using Metaphor.Core.Cues;

namespace Metaphor.NavSounds;

/// <summary>A generated sound's tone colour (#839, #928). The broadband ones reach about 12 kHz, where the outer ear's
/// height and front/back cues lie and where the behind-muffle (#903) and head-shadow (#1035) cut
/// (docs/contributors/explanation/elevation-and-front-back-cues.md, step 1).</summary>
public enum Timbre
{
    /// <summary>A plain sine.</summary>
    Sine,

    /// <summary>Every harmonic at 1/n, a band-limited sawtooth: bright and buzzy.</summary>
    Bright,

    /// <summary>The odd harmonics at 1/n, a band-limited square: hollow, like a clarinet.</summary>
    Hollow,
}

/// <summary>The generator's synthesis (#839, #928): sines, warm pads, formant murmurs, filtered noise, thuds, noise
/// bursts and a WAV writer, built from IEEE additions, multiplications and divisions only, so the same parameters give
/// the same bytes on every machine. The runtime libraries' <c>Math.Sin</c> and <c>Math.Cos</c> may differ in the last
/// bit between platforms, so a Taylor series stands in for them; nothing reads the clock or an unseeded random source.
/// Each sound takes an explicit gain rather than relying on peak normalisation at load (#928).</summary>
public static class Synth
{
    /// <summary>Samples per second, as the cue player's.</summary>
    public const int SampleRate = CueWave.SampleRate;

    // Each note's fade in and out, as the cue player's.
    private const int RampMilliseconds = 5;

    // A struck note's burst of noise: how long it falls to nothing, and its level against the note's.
    private const int StrikeMilliseconds = 12;
    private const double StrikeLevel = 0.3;

    // The bound of the partial sums of sin(nx)/n, the Wilbraham-Gibbs constant Si(π); half of it bounds the odd
    // harmonics' sums (a square wave's).
    private const double SawBound = 1.8519370519824662;

    /// <summary>The sine of <paramref name="turns"/> whole turns (1 is 2π): folded into a quarter turn, then a Taylor
    /// series to the 15th power, within 1e-11 of the true value.</summary>
    public static double Sin(double turns)
    {
        var t = turns - Math.Floor(turns);
        if (t >= 0.5)
        {
            t -= 1;
        }
        if (t > 0.25)
        {
            t = 0.5 - t;
        }
        else if (t < -0.25)
        {
            t = -0.5 - t;
        }
        var x = 2 * Math.PI * t;
        var square = x * x;
        var term = x;
        var sum = x;
        for (var n = 1; n <= 7; n++)
        {
            term *= -square / ((2 * n) * ((2 * n) + 1));
            sum += term;
        }
        return sum;
    }

    /// <summary>The left and right gains for <paramref name="pan"/> from -1 to +1, equal power as
    /// <see cref="CueWave.PanGains"/>.</summary>
    public static (double Left, double Right) PanGains(double pan)
    {
        var clamped = Math.Clamp(pan, -1, 1);
        var quarter = (clamped + 1) / 8;
        return (Sin(quarter + 0.25), Sin(quarter));
    }

    /// <summary>Notes one after another (a 0 Hz note is a gap), each faded in and out, at <paramref name="volume"/> (0
    /// to 100) as the cue player scales it, as mono samples in -1 to 1 of full scale, in <paramref name="timbre"/>.
    /// With <paramref name="struck"/> each note starts with a short burst of noise from <paramref name="seed"/>, a
    /// strike that reaches the whole band.</summary>
    public static double[] Notes(
        IEnumerable<ToneStep> steps, int volume, Timbre timbre = Timbre.Sine, bool struck = false, uint seed = 1) =>
        NotesWithGain(steps, CueWave.Peak(volume) / short.MaxValue, timbre, struck, seed);

    /// <summary>Notes as <see cref="Notes"/>, scaled by an explicit per-sound <paramref name="gain"/> (0 to 1, #928).
    /// </summary>
    public static double[] NotesWithGain(
        IEnumerable<ToneStep> steps, double gain, Timbre timbre = Timbre.Sine, bool struck = false, uint seed = 1)
    {
        ArgumentNullException.ThrowIfNull(steps);
        var peak = Math.Clamp(gain, 0, 1);
        var random = new Noise(seed);
        var strike = StrikeMilliseconds * SampleRate / 1000;
        var samples = new List<double>();
        foreach (var step in steps)
        {
            var length = step.Milliseconds * SampleRate / 1000;
            var ramp = Math.Min(RampMilliseconds * SampleRate / 1000, length / 2);
            for (var i = 0; i < length; i++)
            {
                var edge = Math.Min(i, length - 1 - i);
                var envelope = edge >= ramp ? 1.0 : Square(Sin(edge / (4.0 * ramp)));
                var wave = Wave(timbre, step.Hertz, i);
                if (struck && i < strike)
                {
                    wave += StrikeLevel * (1 - ((double)i / strike)) * random.Next();
                }
                samples.Add(step.Hertz <= 0 ? 0 : Math.Clamp(peak * envelope * wave, -1, 1));
            }
        }
        return [.. samples];
    }

    /// <summary>A tone that loops without a seam: <paramref name="seconds"/> of a whole-number pitch in
    /// <paramref name="timbre"/>, whose partials are whole-number multiples of it, so every loop ends on a whole cycle,
    /// with no fade.</summary>
    public static double[] Loop(int hertz, int seconds, int volume, Timbre timbre = Timbre.Sine)
    {
        var peak = CueWave.Peak(volume) / short.MaxValue;
        var samples = new double[seconds * SampleRate];
        for (var i = 0; i < samples.Length; i++)
        {
            samples[i] = peak * Wave(timbre, hertz, i);
        }
        return samples;
    }

    /// <summary>A warm, pleasant pad loop (#928, for wall tones): fundamental, soft fifth and gently detuned chorus
    /// voices that complete whole cycles across <paramref name="seconds"/>, with softly rolled-off upper harmonics up
    /// to <see cref="CueWave.BroadbandHertz"/> so muffle and head-shadow filters still have high-band detail without
    /// harshness.</summary>
    public static double[] WarmPad(int hertz, int seconds, double gain, int detuneCycles = 1)
    {
        var peak = Math.Clamp(gain, 0, 1);
        var total = seconds * SampleRate;
        var samples = new double[total];
        var detune = (double)detuneCycles / seconds;
        for (var i = 0; i < total; i++)
        {
            var center = Sin(hertz * i / (double)SampleRate);
            var warmLeft = 0.35 * Sin((hertz + detune) * i / SampleRate);
            var warmRight = 0.35 * Sin((hertz - detune) * i / SampleRate);
            var fifth = 0.22 * Sin((hertz * 3 / 2) * i / (double)SampleRate);
            var upper = 0.0;
            for (var n = 2; n * hertz <= CueWave.BroadbandHertz && n <= 48; n++)
            {
                // Soft 1/(n*n) body plus a faint 0.12/n airy tail so 8-12 kHz remains audible to muffle/head-shadow.
                upper += ((0.55 / (n * n)) + (0.12 / n)) * Sin(n * hertz * i / (double)SampleRate);
            }
            samples[i] = Math.Clamp(peak * (center + warmLeft + warmRight + fifth + upper) / 2.35, -1, 1);
        }
        return samples;
    }

    /// <summary>A synthesized voice-like murmur that loops seamlessly over <paramref name="seconds"/> (#928, for
    /// nearby people; no recordings): two gently undulating glottal harmonic voices shaped through vowel formant
    /// resonators with a warm-up pass so the loop boundary has no click.</summary>
    public static double[] Murmur(
        int seconds, uint seed, int baseHertz, double gain, double firstFormant = 520, double secondFormant = 1180)
    {
        var peak = Math.Clamp(gain, 0, 1);
        var total = seconds * SampleRate;
        var raw = new double[total];
        var random = new Noise(seed);
        var secondVoiceHertz = baseHertz + (baseHertz / 4);
        for (var i = 0; i < total; i++)
        {
            var u = i / (double)total;
            // Whole cycles of syllabic undulation across the loop, so start and end match in level and phase.
            var syllableA = 0.55 + (0.45 * Sin(3 * u) * Sin(5 * u));
            var syllableB = 0.50 + (0.45 * Sin((4 * u) + 0.3) * Sin((7 * u) + 0.15));
            var vibratoA = 0.002 * Sin(9 * u);
            var vibratoB = 0.002 * Sin((11 * u) + 0.25);
            var glottalA = 0.0;
            var glottalB = 0.0;
            for (var n = 1; n * baseHertz <= CueWave.BroadbandHertz && n <= 40; n++)
            {
                var weight = 1.0 / (1.0 + (0.35 * (n - 1)));
                glottalA += weight * Sin((n * baseHertz * i / (double)SampleRate) + (n * vibratoA));
                if (n * secondVoiceHertz <= CueWave.BroadbandHertz)
                {
                    glottalB += weight * Sin((n * secondVoiceHertz * i / (double)SampleRate) + (n * vibratoB));
                }
            }
            var breath = 0.06 * random.Next();
            raw[i] = ((syllableA * glottalA) + (0.65 * syllableB * glottalB)) / 6.5 + breath;
        }
        // Shape through three vowel formant band-pass resonators (warmth, presence, consonant air) with warm-up.
        var f1 = BandPassLoop(raw, firstFormant, 0.14);
        var f2 = BandPassLoop(raw, secondFormant, 0.18);
        var f3 = BandPassLoop(raw, 2550, 0.22);
        var samples = new double[total];
        for (var i = 0; i < total; i++)
        {
            var voiced = (0.62 * f1[i]) + (0.42 * f2[i]) + (0.20 * f3[i]) + (0.08 * raw[i]);
            samples[i] = Math.Clamp(peak * voiced * 2.1, -1, 1);
        }
        return samples;
    }

    /// <summary>Filtered noise that loops seamlessly over <paramref name="seconds"/> (#928): seeded noise shaped by a
    /// resonant band-pass filter with a warm-up pass, optionally blended with a soft warm tone at
    /// <paramref name="toneHertz"/> (<paramref name="toneShare"/> from 0 to 1) so pitch and height cues stay clear.
    /// </summary>
    public static double[] FilteredNoise(
        int seconds, uint seed, double centerHertz, double bandwidth, int toneHertz, double toneShare, double gain)
    {
        var peak = Math.Clamp(gain, 0, 1);
        var share = Math.Clamp(toneShare, 0, 1);
        var total = seconds * SampleRate;
        var noise = new Noise(seed);
        var raw = new double[total];
        for (var i = 0; i < total; i++)
        {
            // Gentle breathing swell over whole cycles of the loop.
            var swell = 0.78 + (0.22 * Sin(2.0 * i / total));
            raw[i] = swell * noise.Next();
        }
        var band = BandPassLoop(raw, centerHertz, bandwidth);
        var air = BandPassLoop(raw, Math.Min(9000, centerHertz * 3), 0.35);
        var samples = new double[total];
        for (var i = 0; i < total; i++)
        {
            var filtered = ((0.8 * band[i]) + (0.25 * air[i])) * 2.4;
            var tone = toneHertz > 0
                ? (0.7 * Sin(toneHertz * i / (double)SampleRate)) +
                  (0.3 * Sin(2 * toneHertz * i / (double)SampleRate))
                : 0;
            var mixed = ((1 - share) * filtered) + (share * tone);
            samples[i] = Math.Clamp(peak * mixed, -1, 1);
        }
        return samples;
    }

    /// <summary>A short low percussive thud (#929, for bumping into an obstacle): a downward-sweeping low sine body
    /// plus a brief low-passed impact transient, decaying smoothly with zero click at start or end.</summary>
    public static double[] Thud(int milliseconds, double startHertz, double endHertz, uint seed, double gain)
    {
        var peak = Math.Clamp(gain, 0, 1);
        var length = milliseconds * SampleRate / 1000;
        var attack = Math.Max(1, Math.Min(3 * SampleRate / 1000, length / 6));
        var samples = new double[length];
        var noise = new Noise(seed);
        var phase = 0.0;
        var impactState = 0.0;
        for (var i = 0; i < length; i++)
        {
            var t = i / (double)Math.Max(1, length - 1);
            var hertz = startHertz + ((endHertz - startHertz) * (1 - ((1 - t) * (1 - t))));
            var decay = (1 - t) * (1 - t) * (1 - t);
            var rise = i < attack ? Square(Sin(i / (4.0 * attack))) : 1.0;
            impactState += 0.12 * (noise.Next() - impactState);
            var impact = t < 0.2 ? (1 - (t / 0.2)) * impactState * 0.55 : 0;
            var body = Sin(phase) + (0.25 * Sin(2 * phase));
            samples[i] = Math.Clamp(peak * rise * ((decay * body * 0.85) + impact), -1, 1);
            phase += hertz / SampleRate;
        }
        samples[0] = 0;
        if (length > 1)
        {
            samples[^1] = 0;
        }
        return samples;
    }

    /// <summary>Sample <paramref name="i"/> of a wave at <paramref name="hertz"/> in <paramref name="timbre"/>, from -1
    /// to 1: a sine, or the sum of its harmonics up to <see cref="CueWave.BroadbandHertz"/>, each at 1/n, scaled by the
    /// bound of its partial sums so it never peaks above the sine (#839).</summary>
    public static double Wave(Timbre timbre, double hertz, int i)
    {
        if (hertz <= 0)
        {
            return 0;
        }
        if (timbre == Timbre.Sine)
        {
            return Sin(hertz * i / SampleRate);
        }
        var step = timbre == Timbre.Hollow ? 2 : 1;
        var sum = 0.0;
        for (var n = 1; n * hertz <= CueWave.BroadbandHertz || n == 1; n += step)
        {
            sum += Sin(n * hertz * i / SampleRate) / n;
        }
        return sum / (timbre == Timbre.Hollow ? SawBound / 2 : SawBound);
    }

    /// <summary>One second of short bursts, looping without a seam: each burst <paramref name="burstMilliseconds"/>
    /// of seeded noise, ring-modulated by <paramref name="hertz"/> when above 0, fading out across the burst. The gap
    /// between burst starts is <paramref name="gapMilliseconds"/>, and with <paramref name="jitter"/> each gap is
    /// stretched or shrunk by up to that share, from the same seeded noise.</summary>
    public static double[] Bursts(
        uint seed, int burstMilliseconds, double gapMilliseconds, double jitter, double hertz, int volume)
    {
        var peak = CueWave.Peak(volume) / short.MaxValue;
        var random = new Noise(seed);
        var samples = new double[SampleRate];
        var burst = burstMilliseconds * SampleRate / 1000;
        var start = 0.0;
        while (start < samples.Length - burst)
        {
            var at = (int)start;
            for (var i = 0; i < burst; i++)
            {
                var fade = 1 - ((double)i / burst);
                var carrier = hertz > 0 ? Sin(hertz * (at + i) / SampleRate) : 1;
                samples[at + i] = peak * fade * carrier * random.Next();
            }
            var stretch = 1 + (jitter * random.Next());
            start += gapMilliseconds * SampleRate / 1000 * stretch;
        }
        return samples;
    }

    /// <summary>Mono <paramref name="samples"/> placed at <paramref name="pan"/>, as a 16-bit stereo WAV file.</summary>
    public static byte[] Wav(IReadOnlyList<double> samples, double pan)
    {
        ArgumentNullException.ThrowIfNull(samples);
        var (left, right) = PanGains(pan);
        const int channels = 2;
        const int bytesPerSample = 2;
        var data = samples.Count * channels * bytesPerSample;
        var file = new byte[44 + data];
        var span = file.AsSpan();
        "RIFF"u8.CopyTo(span);
        BinaryPrimitives.WriteInt32LittleEndian(span[4..], 36 + data);
        "WAVE"u8.CopyTo(span[8..]);
        "fmt "u8.CopyTo(span[12..]);
        BinaryPrimitives.WriteInt32LittleEndian(span[16..], 16);
        BinaryPrimitives.WriteInt16LittleEndian(span[20..], 1);
        BinaryPrimitives.WriteInt16LittleEndian(span[22..], channels);
        BinaryPrimitives.WriteInt32LittleEndian(span[24..], SampleRate);
        BinaryPrimitives.WriteInt32LittleEndian(span[28..], SampleRate * channels * bytesPerSample);
        BinaryPrimitives.WriteInt16LittleEndian(span[32..], channels * bytesPerSample);
        BinaryPrimitives.WriteInt16LittleEndian(span[34..], bytesPerSample * 8);
        "data"u8.CopyTo(span[36..]);
        BinaryPrimitives.WriteInt32LittleEndian(span[40..], data);
        for (var i = 0; i < samples.Count; i++)
        {
            BinaryPrimitives.WriteInt16LittleEndian(span[(44 + (i * 4))..], Pcm(samples[i] * left));
            BinaryPrimitives.WriteInt16LittleEndian(span[(46 + (i * 4))..], Pcm(samples[i] * right));
        }
        return file;
    }

    // Chamberlin state-variable band-pass run over a periodic buffer with a warm-up pass, so sample N-1 wraps to 0
    // seamlessly with no transient click. Uses only Synth.Sin and IEEE arithmetic for cross-platform byte identity.
    internal static double[] BandPassLoop(double[] periodic, double centerHertz, double damping)
    {
        var f = 2 * Sin(Math.Clamp(centerHertz, 40, SampleRate * 0.4) / (2 * SampleRate));
        var q = Math.Clamp(damping, 0.05, 1.0);
        var low = 0.0;
        var band = 0.0;
        var warmUp = Math.Min(periodic.Length, SampleRate / 4);
        for (var i = periodic.Length - warmUp; i < periodic.Length; i++)
        {
            low += f * band;
            var high = periodic[i] - low - (q * band);
            band += f * high;
        }
        var output = new double[periodic.Length];
        for (var i = 0; i < periodic.Length; i++)
        {
            low += f * band;
            var high = periodic[i] - low - (q * band);
            band += f * high;
            output[i] = band * q;
        }
        return output;
    }

    private static double Square(double x) => x * x;

    private static short Pcm(double sample) =>
        (short)Math.Clamp(Math.Round(sample * short.MaxValue), short.MinValue, short.MaxValue);

    /// <summary>A seeded xorshift generator: the same seed gives the same values, from -1 to 1.</summary>
    internal sealed class Noise(uint seed)
    {
        private uint state = seed == 0 ? 0x9E3779B9u : seed;

        public double Next()
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            return (state / (double)uint.MaxValue * 2) - 1;
        }
    }
}
