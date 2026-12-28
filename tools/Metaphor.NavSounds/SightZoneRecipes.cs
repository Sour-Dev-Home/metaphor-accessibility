using Metaphor.Core.Cues;
using Metaphor.Features.Field;

namespace Metaphor.NavSounds;

/// <summary>Three smoother candidates for the sight-zone warning (#693), after the sizzle tracked well but sounded like
/// "an awful crackling" (by ear 2026-12-01c). Each keeps clear of the wall noise's band (<see cref="WallNoise.LowHertz"/>
/// to <see cref="WallNoise.HighHertz"/>) and the sonar's pitches, loops with no seam (every frequency and envelope a
/// whole number of cycles over the loop, or silent at its ends), and is scaled to the sizzle's RMS, so switching keeps
/// the level the warning's volume curve was set for; and the hum, the same way but louder.</summary>
public static class SightZoneRecipes
{
    /// <summary>The pulse's pitch: G4, a minor third over the sonar's people sound (330 Hz), above the wall band.
    /// </summary>
    public const double PulseHertz = 392;

    /// <summary>How many times a second the pulse swells.</summary>
    public const double PulseRate = 2.5;

    /// <summary>The thumps' pitch as they settle, below the wall band; each starts higher and falls to it.</summary>
    public const double ThumpHertz = 55;

    /// <summary>The swell's band centre.</summary>
    public const double SwellHertz = 700;

    /// <summary>How much louder than the pulse's RMS the marimba is (#2487): by ear on 2026-12-28 it could not be heard,
    /// and this with <see cref="EnemyPulse"/>'s volumes gives the level the maintainer then approved.</summary>
    public const double MarimbaLouderDecibels = 6;

    /// <summary>How much louder than the sizzle's RMS the swell is, so its played 0.4 s, the start of its slow rise, are
    /// as audible as the marimba's by the A-weighting curve (IEC 61672-1).</summary>
    public const double SwellLouderDecibels = 8;

    /// <summary>As <see cref="SwellLouderDecibels"/>, for the thump.</summary>
    public const double ThumpLouderDecibels = 0.5;

    /// <summary>The three candidate files and the hum, centred (the mixer places them).</summary>
    public static IEnumerable<NavSound> All(double[] sizzle)
    {
        var rms = Rms(sizzle);
        var pulse = Scale(Pulse(), rms);
        yield return new(SightZoneSounds.FileName(SightZoneSound.Pulse), Synth.Wav(pulse, 0));
        yield return new(SightZoneSounds.FileName(SightZoneSound.Marimba), Synth.Wav([.. Marimba(pulse).Select(value => value * Gain(MarimbaLouderDecibels))], 0));
        yield return new(SightZoneSounds.FileName(SightZoneSound.Thump), Synth.Wav(Scale(Thump(), rms * Gain(ThumpLouderDecibels)), 0));
        yield return new(SightZoneSounds.FileName(SightZoneSound.Swell), Synth.Wav(SoftStart(Scale(Swell(), rms * Gain(SwellLouderDecibels))), 0));
        var louder = Gain(SightZoneSounds.HumLouderDecibels + HumTrimDecibels);
        yield return new(SightZoneSounds.FileName(SightZoneSound.Hum), Synth.Wav(SoftStart(Scale(Hum(), rms * louder)), 0));
    }

    /// <summary>The hum's partials in hertz (#1159): E7 and A7, a fourth (the open fifth's inversion, the cues' A and
    /// E), in 2.5 to 4 kHz where the music is quietest rather than its busy 100 Hz to 1 kHz (maintainer-run analysis,
    /// 2026-12-05); clear of the strike cue's D7 (2349 Hz), the pickups' B6 (1976 Hz) and every other cue's
    /// fundamental; each a whole number of cycles over the 2 s loop.</summary>
    public static readonly double[] HumHertz = [2637, 3520];

    /// <summary>Each partial's level, as <see cref="HumHertz"/>.</summary>
    public static readonly double[] HumLevels = [1, 0.6];

    /// <summary>How much quieter by RMS the hum is than <see cref="SightZoneSounds.HumLouderDecibels"/> over the sizzle
    /// says (#1159): the A-weighting (IEC 61672-1) gap between #1600's A4/E5/A5 partials and <see cref="HumHertz"/>, so
    /// the move up keeps the loudness the warning's volume curve was set for.</summary>
    public const double HumTrimDecibels = -4.3;

    /// <summary>The default sight-zone sound since the swell still crackled (by ear 2026-12-03 and 2026-12-04): pure
    /// sines (<see cref="HumHertz"/>) and nothing else, no noise and no attack, so nothing in it crackles or aliases;
    /// each partial's level drifts between half and all of it at its own slow rate (once and twice over the 2 s loop),
    /// a gentle shimmer that never falls silent. Scaled <see cref="SightZoneSounds.HumLouderDecibels"/> plus
    /// <see cref="HumTrimDecibels"/> over the sizzle.</summary>
    public static double[] Hum()
    {
        var total = 2 * Synth.SampleRate;
        var samples = new double[total];
        for (var i = 0; i < total; i++)
        {
            var seconds = i / (double)Synth.SampleRate;
            var loop = i / (double)total;
            var sum = 0.0;
            for (var k = 0; k < HumHertz.Length; k++)
            {
                // A raised cosine from 0.5 to 1, k + 1 times a loop, each partial offset a third of a turn.
                var drift = 0.75 + (0.25 * Synth.Sin(((k + 1) * loop) + (k / 3.0) + 0.25));
                sum += HumLevels[k] * drift * Synth.Sin(HumHertz[k] * seconds);
            }
            samples[i] = sum;
        }
        return samples;
    }

    /// <summary>A soft G4 with two quiet overtones, swelling in and out <see cref="PulseRate"/> times a second on a
    /// smooth raised-cosine, silent between swells: a 2 s loop.</summary>
    public static double[] Pulse()
    {
        var total = 2 * Synth.SampleRate;
        var samples = new double[total];
        for (var i = 0; i < total; i++)
        {
            var seconds = i / (double)Synth.SampleRate;
            var tone = Synth.Sin(PulseHertz * seconds) + (0.2 * Synth.Sin(2 * PulseHertz * seconds)) +
                (0.06 * Synth.Sin(3 * PulseHertz * seconds));
            var rise = (1 - Synth.Sin((PulseRate * seconds) + 0.25)) / 2;
            samples[i] = tone * rise * Math.Sqrt(rise);
        }
        return samples;
    }

    /// <summary>The levels of the thump's tone and its overtones, at 2, 3 and more times its pitch.</summary>
    public static readonly double[] ThumpLevels = [1, 0.8, 0.8, 0.7, 0.6, 0.4];

    /// <summary>A muted double thump like a slow heartbeat, once a second: a sine falling from about 95 Hz to
    /// <see cref="ThumpHertz"/> under a soft attack and a quick decay, with overtones (<see cref="ThumpLevels"/>): alone,
    /// so low a sine was far too quiet to the ear and small speakers barely carried it (#2487); the second beat 0.28 s after the first, at 70%. A 1 s loop, silent
    /// at both ends.</summary>
    public static double[] Thump()
    {
        var total = Synth.SampleRate;
        var samples = new double[total];
        AddBeat(samples, 0.02, 1);
        AddBeat(samples, 0.30, 0.7);
        return samples;
    }

    /// <summary>The soft chord under the swell's breath, in hertz: D4, F#4, A4 and D5, a D major chord. Each is a whole
    /// number of cycles over the 2 s loop, and all sit above the wall noise's band; the mid-register chord is what makes
    /// it read as a sound, not noise (by ear 2026-12-01d: the unpitched swell "sounds too much like white noise").
    /// </summary>
    public static readonly double[] ChordHertz = [294, 370, 441, 588];

    private static readonly double[] ChordLevels = [1, 0.5, 0.7, 0.45];

    /// <summary>A breathy band of noise around <see cref="SwellHertz"/> over a soft chord (<see cref="ChordHertz"/>),
    /// the whole rising and falling once every 2 s, from a fifth of its height to all of it. The chord is about one and a
    /// half times the breath's strength, so the pitch carries it; the noise stays as the breath. Above the wall noise's band.
    /// </summary>
    public static double[] Swell()
    {
        var noise = Synth.FilteredNoise(2, NavSoundSet.Seed + 140, SwellHertz, 0.5, 0, 0, 0.2);
        var rms = Rms(noise);
        var samples = new double[noise.Length];
        for (var i = 0; i < noise.Length; i++)
        {
            var seconds = i / (double)Synth.SampleRate;
            var chord = 0.0;
            for (var note = 0; note < ChordHertz.Length; note++)
            {
                chord += ChordLevels[note] * Synth.Sin(ChordHertz[note] * seconds);
            }
            var rise = (1 - Synth.Sin((i / (double)noise.Length) + 0.25)) / 2;
            samples[i] = (noise[i] + (chord * rms * 1.5)) * (0.2 + (0.8 * rise));
        }
        return samples;
    }

    /// <summary>The first note's pitch in hertz: A3.</summary>
    public const double MarimbaHighHertz = 220;

    /// <summary>The second note's pitch in hertz: F#3, a minor third under the first.</summary>
    public const double MarimbaLowHertz = 185;

    /// <summary>How long after the first note the second is struck.</summary>
    public const double MarimbaSecondAt = 0.17;

    /// <summary>The default sight-zone sound (#2487, the maintainer's choice by ear 2026-12-21 among four trial timbres):
    /// two struck wooden bars falling a minor third, A3 then F#3, <see cref="MarimbaSecondAt"/> seconds apart. Each strike
    /// has a 1.4 ms rise and three partials (the bar's tone, one at 3.93 times its pitch and one at 9.5 times) that die
    /// away at their own rates, the higher the faster. It is the trial file's recipe, the one heard, ported as it was
    /// (our own synthesis, no samples). It fills the <see cref="SightZoneWarning.PulseMilliseconds"/> the mod plays and
    /// nothing after (a 2 ms rise and an 80 ms release on the whole, so it ends silent, with no click); scaled so its RMS
    /// over those milliseconds equals <paramref name="pulse"/>'s over the same, since it is the RMS of what is played
    /// that the warning's volume curve was set for, not of the whole 2 s file.</summary>
    public static double[] Marimba(double[] pulse)
    {
        var played = Frames(SightZoneWarning.PulseMilliseconds);
        var samples = new double[2 * Synth.SampleRate];
        for (var i = 0; i < played; i++)
        {
            var seconds = i / (double)Synth.SampleRate;
            samples[i] = (Strike(MarimbaHighHertz, 0, seconds) + Strike(MarimbaLowHertz, MarimbaSecondAt, seconds)) *
                MarimbaEnvelope(i, played);
        }
        var scale = Rms(pulse.AsSpan(0, played)) / Rms(samples.AsSpan(0, played));
        return samples.Select(value => value * scale).ToArray();
    }

    private static int Frames(int milliseconds) => milliseconds * Synth.SampleRate / 1000;

    // One struck bar: a fast rise, then the tone and two inharmonic partials decaying (at 9, 28 and 70 a second).
    private static double Strike(double hertz, double start, double seconds)
    {
        if (seconds < start)
        {
            return 0;
        }
        var u = seconds - start;
        var rise = 1 - Math.Exp(-u * 700);
        return rise * ((Synth.Sin(hertz * u) * Math.Exp(-u * 9)) +
            (0.35 * Synth.Sin(3.93 * hertz * u) * Math.Exp(-u * 28)) +
            (0.1 * Synth.Sin(9.5 * hertz * u) * Math.Exp(-u * 70)));
    }

    // A raised-sine rise over 2 ms and a raised-cosine release over 80 ms, to the last played sample.
    private static double MarimbaEnvelope(int i, int played)
    {
        var rise = Frames(2);
        var release = Frames(80);
        var envelope = 1.0;
        if (i < rise)
        {
            var sine = Math.Sin(i * (Math.PI / 2) / (rise - 1));
            envelope = sine * sine;
        }
        if (i >= played - release)
        {
            var cosine = Math.Cos((i - (played - release)) * (Math.PI / 2) / (release - 1));
            envelope *= cosine * cosine;
        }
        return envelope;
    }

    /// <summary>Fades in the first quarter of the played 0.4 s of a sound that has no attack of its own. The mod did this
    /// to every pulse until #2487, which cut the struck ones' attack.</summary>
    public static double[] SoftStart(double[] samples)
    {
        var rise = Frames(SightZoneWarning.PulseMilliseconds / 4);
        return [.. samples.Select((value, i) => i < rise ? value * Math.Pow(Math.Sin(i * (Math.PI / 2) / rise), 2) : value)];
    }

    private static double Gain(double decibels) => Math.Pow(10, decibels / 20);

    private static void AddBeat(double[] samples, double at, double level)
    {
        var start = (int)(at * Synth.SampleRate);
        var phase = 0.0;
        for (var i = start; i < samples.Length; i++)
        {
            var seconds = (i - start) / (double)Synth.SampleRate;
            var hertz = ThumpHertz + (40 * Math.Exp(-seconds / 0.04));
            phase += hertz / Synth.SampleRate;
            var envelope = (1 - Math.Exp(-seconds / 0.006)) * Math.Exp(-seconds / 0.08);
            for (var n = 0; n < ThumpLevels.Length; n++)
            {
                samples[i] += level * envelope * ThumpLevels[n] * Synth.Sin((n + 1) * phase);
            }
        }
    }

    private static double[] Scale(double[] samples, double rms)
    {
        var scale = rms / Rms(samples);
        return samples.Select(value => value * scale).ToArray();
    }

    private static double Rms(double[] samples) => Rms(samples.AsSpan());

    private static double Rms(ReadOnlySpan<double> samples)
    {
        var sum = 0.0;
        foreach (var value in samples)
        {
            sum += value * value;
        }
        return Math.Sqrt(sum / samples.Length);
    }
}
