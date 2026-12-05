using Metaphor.Core.Cues;

namespace Metaphor.NavSounds;

/// <summary>One partial of a struck bar: <paramref name="Ratio"/> times the note's pitch, at <paramref name="Level"/>
/// of its strike, its level falling to about a third every <paramref name="DecayMilliseconds"/>.</summary>
public readonly record struct Overtone(double Ratio, double Level, double DecayMilliseconds);

/// <summary>One struck note: its pitch, when it is struck and how hard (1 is full).</summary>
public readonly record struct Strike(double Hertz, int StartMilliseconds, double Level = 1);

/// <summary>A pitch bend: from <paramref name="StartMilliseconds"/> to <paramref name="EndMilliseconds"/> every
/// ringing note glides smoothly to <paramref name="Ratio"/> of its pitch, and stays there.</summary>
public readonly record struct Bend(int StartMilliseconds, int EndMilliseconds, double Ratio);

/// <summary>The designed cues' synthesis voices (#1085, ADR 0030): a soft mallet (marimba), a bell (glockenspiel) and a
/// low plucked string (Karplus-Strong). Like <see cref="Synth"/>, only IEEE additions, multiplications and divisions,
/// <see cref="Synth.Sin"/> and seeded noise, so the same recipe gives the same bytes on every machine. Each sound starts
/// and ends at silence, with a raised-cosine attack and release, and is scaled so its loudest sample is exactly the
/// recipe's peak.</summary>
public static class Voices
{
    /// <summary>A marimba bar under a soft yarn mallet: the tuned overtones at 4 and about 10 times the fundamental,
    /// quieter and shorter-lived the higher they are, so the note is warm and round.</summary>
    public static IReadOnlyList<Overtone> Marimba { get; } = [new(1, 1, 260), new(4, 0.16, 70), new(9.9, 0.035, 30)];

    /// <summary>A glockenspiel bar: a free bar's inharmonic partials, about 1 : 2.76 : 5.40 : 8.93, the higher ones
    /// fading first so the strike shimmers and the note rings on.</summary>
    public static IReadOnlyList<Overtone> Glockenspiel { get; } =
        [new(1, 1, 380), new(2.756, 0.32, 160), new(5.404, 0.12, 80), new(8.933, 0.04, 45)];

    /// <summary>A soft mallet: <paramref name="strikes"/> on a marimba bar, <paramref name="milliseconds"/> long.
    /// </summary>
    public static double[] Mallet(
        int milliseconds, IReadOnlyList<Strike> strikes, double peak, int attackMilliseconds, int releaseMilliseconds,
        Bend? bend = null) =>
        Struck(milliseconds, strikes, Marimba, peak, attackMilliseconds, releaseMilliseconds, bend);

    /// <summary>A bell: <paramref name="strikes"/> on a glockenspiel bar, <paramref name="milliseconds"/> long.</summary>
    public static double[] Bell(
        int milliseconds, IReadOnlyList<Strike> strikes, double peak, int attackMilliseconds, int releaseMilliseconds) =>
        Struck(milliseconds, strikes, Glockenspiel, peak, attackMilliseconds, releaseMilliseconds, bend: null);

    /// <summary>Struck notes as sums of decaying sine <paramref name="partials"/>, each partial above
    /// <see cref="CueWave.BroadbandHertz"/> left out, every note bent by <paramref name="bend"/> when there is one.
    /// </summary>
    public static double[] Struck(
        int milliseconds, IReadOnlyList<Strike> strikes, IReadOnlyList<Overtone> partials, double peak,
        int attackMilliseconds, int releaseMilliseconds, Bend? bend)
    {
        ArgumentNullException.ThrowIfNull(strikes);
        ArgumentNullException.ThrowIfNull(partials);
        var length = Frames(milliseconds);
        var mix = new double[length];
        var attack = Math.Max(1, Frames(attackMilliseconds));
        var bends = new double[length];
        for (var i = 0; i < length; i++)
        {
            bends[i] = BendAt(bend, i);
        }
        foreach (var strike in strikes)
        {
            var start = Math.Clamp(Frames(strike.StartMilliseconds), 0, length);
            foreach (var partial in partials)
            {
                var hertz = strike.Hertz * partial.Ratio;
                if (hertz > CueWave.BroadbandHertz)
                {
                    continue;
                }
                var level = strike.Level * partial.Level;
                var keep = Keep(partial.DecayMilliseconds);
                var phase = 0.0;
                for (var i = start; i < length; i++)
                {
                    var n = i - start;
                    var rise = n < attack ? Square(Synth.Sin(n / (4.0 * attack))) : 1;
                    mix[i] += level * rise * Synth.Sin(phase);
                    phase += hertz * bends[i] / Synth.SampleRate;
                    level *= keep;
                }
            }
        }
        return Finish(mix, attackMilliseconds: 0, releaseMilliseconds, peak);
    }

    /// <summary>A low plucked string, Karplus-Strong: a delay line one period of <paramref name="hertz"/> long, filled
    /// with seeded noise low-passed by <paramref name="brightness"/> (0 to 1; lower is a softer, woodier pluck), then
    /// averaged and scaled by <paramref name="sustain"/> each pass, so the upper harmonics die first.</summary>
    public static double[] Pluck(
        double hertz, int milliseconds, double peak, uint seed, double brightness, double sustain,
        int attackMilliseconds, int releaseMilliseconds)
    {
        var period = Math.Max(2, (int)Math.Round(Synth.SampleRate / hertz));
        var line = new double[period];
        var noise = new Synth.Noise(seed);
        var low = 0.0;
        // Two passes of the low-pass, the first to settle it, so the line starts without a step.
        for (var pass = 0; pass < 2; pass++)
        {
            for (var k = 0; k < period; k++)
            {
                low += brightness * (noise.Next() - low);
                line[k] = low;
            }
        }
        var mean = 0.0;
        for (var k = 0; k < period; k++)
        {
            mean += line[k];
        }
        mean /= period;
        for (var k = 0; k < period; k++)
        {
            line[k] -= mean;
        }
        var samples = new double[Frames(milliseconds)];
        var at = 0;
        for (var i = 0; i < samples.Length; i++)
        {
            var next = (at + 1) % period;
            samples[i] = line[at];
            line[at] = sustain * 0.5 * (line[at] + line[next]);
            at = next;
        }
        return Finish(samples, attackMilliseconds, releaseMilliseconds, peak);
    }

    /// <summary>A bell-like hum (#1085 set 3): steady sine <paramref name="partials"/> on <paramref name="hertz"/> (their
    /// decay times unused) under one swell, rising from silence to full and back over <paramref name="milliseconds"/>
    /// (a raised sine), with a tremolo of <paramref name="tremoloHertz"/> taking up to <paramref name="tremoloDepth"/>
    /// (0 to 1) off the level.</summary>
    public static double[] Hum(
        double hertz, int milliseconds, IReadOnlyList<Overtone> partials, double peak, double tremoloHertz,
        double tremoloDepth)
    {
        ArgumentNullException.ThrowIfNull(partials);
        var length = Frames(milliseconds);
        var mix = new double[length];
        for (var i = 0; i < length; i++)
        {
            var seconds = i / (double)Synth.SampleRate;
            var tone = 0.0;
            foreach (var partial in partials)
            {
                if (hertz * partial.Ratio <= CueWave.BroadbandHertz)
                {
                    tone += partial.Level * Synth.Sin(hertz * partial.Ratio * seconds);
                }
            }
            var swell = Square(Synth.Sin(i / (2.0 * Math.Max(1, length - 1))));
            var tremolo = 1 - (tremoloDepth * Square(Synth.Sin(tremoloHertz * seconds / 2)));
            mix[i] = tone * swell * tremolo;
        }
        return Finish(mix, attackMilliseconds: 0, releaseMilliseconds: 0, peak);
    }

    /// <summary>A pitchless hiss (#1159): seeded noise through two band-passes at <paramref name="centerHertz"/>
    /// (<paramref name="damping"/> each, smaller is narrower), under <see cref="Hum"/>'s tremolo, faded in over
    /// <paramref name="attackMilliseconds"/> and out over <paramref name="releaseMilliseconds"/>, so it carries a
    /// rhythm but no key.</summary>
    public static double[] Hiss(
        double centerHertz, double damping, int milliseconds, uint seed, double peak, double tremoloHertz,
        double tremoloDepth, int attackMilliseconds, int releaseMilliseconds)
    {
        var length = Frames(milliseconds);
        var noise = new Synth.Noise(seed);
        var raw = new double[length];
        for (var i = 0; i < length; i++)
        {
            raw[i] = noise.Next();
        }
        var band = Synth.BandPassLoop(Synth.BandPassLoop(raw, centerHertz, damping), centerHertz, damping);
        for (var i = 0; i < length; i++)
        {
            var seconds = i / (double)Synth.SampleRate;
            band[i] *= 1 - (tremoloDepth * Square(Synth.Sin(tremoloHertz * seconds / 2)));
        }
        return Finish(band, attackMilliseconds, releaseMilliseconds, peak);
    }

    /// <summary>The number of samples in <paramref name="milliseconds"/>.</summary>
    public static int Frames(int milliseconds) => (int)((long)milliseconds * Synth.SampleRate / 1000);

    // Fades the ends with raised cosines, silences the first and last sample, and scales the loudest sample to peak.
    private static double[] Finish(double[] samples, int attackMilliseconds, int releaseMilliseconds, double peak)
    {
        var length = samples.Length;
        var attack = Math.Min(length, Frames(attackMilliseconds));
        var release = Math.Min(length, Math.Max(1, Frames(releaseMilliseconds)));
        for (var i = 0; i < attack; i++)
        {
            samples[i] *= Square(Synth.Sin(i / (4.0 * attack)));
        }
        for (var i = length - release; i < length; i++)
        {
            samples[i] *= Square(Synth.Sin((length - 1 - i) / (4.0 * release)));
        }
        if (length > 0)
        {
            samples[0] = 0;
            samples[^1] = 0;
        }
        var loudest = 0.0;
        foreach (var sample in samples)
        {
            loudest = Math.Max(loudest, Math.Abs(sample));
        }
        var scale = loudest > 0 ? Math.Clamp(peak, 0, 1) / loudest : 0;
        for (var i = 0; i < length; i++)
        {
            samples[i] *= scale;
        }
        return samples;
    }

    private static double BendAt(Bend? bend, int frame)
    {
        if (bend is not { } b)
        {
            return 1;
        }
        var start = Frames(b.StartMilliseconds);
        var span = Math.Max(1, Frames(b.EndMilliseconds) - start);
        var t = Math.Clamp((frame - start) / (double)span, 0, 1);
        return 1 + ((b.Ratio - 1) * Square(Synth.Sin(t / 4)));
    }

    // The level kept each sample so it falls by e every decay time, to first order (no Math.Exp, for byte identity).
    private static double Keep(double decayMilliseconds) => 1 - (1000.0 / (Math.Max(1, decayMilliseconds) * Synth.SampleRate));

    private static double Square(double x) => x * x;
}
