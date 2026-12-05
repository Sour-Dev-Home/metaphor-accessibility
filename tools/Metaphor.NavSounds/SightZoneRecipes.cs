using Metaphor.Features.Field;

namespace Metaphor.NavSounds;

/// <summary>Three smoother candidates for the sight-zone warning (#693), after the sizzle tracked well but sounded like
/// "an awful crackling" (by ear 2026-12-01c). Each keeps clear of the wall noise's band (<see cref="WallNoise.LowHertz"/>
/// to <see cref="WallNoise.HighHertz"/>) and the sonar's pitches, loops with no seam (every frequency and envelope a
/// whole number of cycles over the loop, or silent at its ends), and is scaled to the sizzle's RMS, so switching keeps
/// the level the warning's volume curve was set for; and the hum, the default since, the same way but louder.</summary>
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

    /// <summary>The three candidate files and the hum, centred (the mixer places them).</summary>
    public static IEnumerable<NavSound> All(double[] sizzle)
    {
        var rms = Rms(sizzle);
        yield return new(SightZoneSounds.FileName(SightZoneSound.Pulse), Synth.Wav(Scale(Pulse(), rms), 0));
        yield return new(SightZoneSounds.FileName(SightZoneSound.Thump), Synth.Wav(Scale(Thump(), rms), 0));
        yield return new(SightZoneSounds.FileName(SightZoneSound.Swell), Synth.Wav(Scale(Swell(), rms), 0));
        var louder = Math.Pow(10, (SightZoneSounds.HumLouderDecibels + HumTrimDecibels) / 20);
        yield return new(SightZoneSounds.FileName(SightZoneSound.Hum), Synth.Wav(Scale(Hum(), rms * louder), 0));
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

    /// <summary>A muted double thump like a slow heartbeat, once a second: a sine falling from about 95 Hz to
    /// <see cref="ThumpHertz"/> under a soft attack and a quick decay, with no overtone so it stays under the wall
    /// band (small speakers may barely carry it); the second beat 0.28 s after the first, at 70%. A 1 s loop, silent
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
            samples[i] += level * envelope * Synth.Sin(phase);
        }
    }

    private static double[] Scale(double[] samples, double rms)
    {
        var scale = rms / Rms(samples);
        return samples.Select(value => value * scale).ToArray();
    }

    private static double Rms(double[] samples) => Math.Sqrt(samples.Sum(value => value * value) / samples.Length);
}
