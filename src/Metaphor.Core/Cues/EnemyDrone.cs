namespace Metaphor.Core.Cues;

/// <summary>The held drone a field enemy makes (#2487, the maintainer's decision of 2026-12-28 after the 0.4 s pulse
/// could not be heard): its pitches, volumes and throb, in one place so the field and the settings menu's "Hear the
/// sounds" preview play the same sound at the same level (#2067). An enemy that can't see the player holds a steady
/// drone; one that can is louder and throbs at the same pitch. Nothing in it rises in pitch when the enemy sees the
/// player: higher was grating (by ear 2026-12-28).</summary>
public static class EnemyDrone
{
    /// <summary>The drone's pitch: G3, the pitch the sound files are made at.</summary>
    public const double Hertz = 196;

    /// <summary>Each slot's pitch as a share of <see cref="Hertz"/>, so enemies together stay apart: G3, D3 and B3. They
    /// stand 3 to 4 to 5, so the partials they share land exactly on each other and nothing beats slowly, and the
    /// closest two are 49 Hz apart.</summary>
    public static IReadOnlyList<double> PitchRatios { get; } = [1, 0.75, 1.25];

    /// <summary>The volume of an enemy that can't see the player, beside them. The files are made so that this
    /// lies between the sonar's nearest sounds at full volume, as "Hear the sounds" plays them, and at their default 70 in
    /// the field, by the A-weighting curve and at the same sound cue volume.</summary>
    public const int NearVolume = 70;

    /// <summary>The volume of an enemy that can't see the player, at the edge of the range: 10 dB under
    /// <see cref="NearVolume"/> (gain is the volume's square, <see cref="CueWave.Peak"/>).</summary>
    public const int FarVolume = 40;

    /// <summary>The volume of an enemy that sees the player, wherever it is: 6 dB over <see cref="NearVolume"/>.
    /// </summary>
    public const int SeenVolume = 100;

    /// <summary>How many times a second a seen enemy's drone throbs (<see cref="CueWave.Throb"/>).</summary>
    public const double ThrobHertz = 3;

    /// <summary>How slowly a held drone moves to a new level or side: the field is read ten times a second, so without
    /// it a held sound would step.</summary>
    public const int GlideMilliseconds = 80;

    /// <summary>How long each half of <see cref="Preview"/> lasts.</summary>
    public const int PreviewHalfMilliseconds = 2000;

    /// <summary>The drone played with the sound files off or missing: a plain warm tone made in code, a loop of one
    /// second.</summary>
    public static CueSample Tone { get; } = MakeTone();

    /// <summary>What "Hear the sounds" plays (<paramref name="drone"/>, or <see cref="Tone"/> when null), once through at
    /// <see cref="SeenVolume"/>: first as an enemy beside the player that can't see them, then as one that can, louder
    /// and throbbing.</summary>
    public static CueSample Preview(CueSample? drone)
    {
        var source = (drone ?? Tone).Samples;
        var half = Frames(PreviewHalfMilliseconds);
        var fade = Frames(GlideMilliseconds);
        var unseen = (double)NearVolume * NearVolume / (SeenVolume * SeenVolume);
        var samples = new float[2 * half];
        for (var i = 0; i < samples.Length; i++)
        {
            var edge = Math.Min(1, Math.Min(i, samples.Length - 1 - i) / (double)fade);
            var seen = Math.Clamp((i - half) / (double)fade, 0, 1);
            var throb = i < half ? 1 : CueWave.Throb(ThrobHertz * (i - half) / CueWave.SampleRate);
            samples[i] = (float)(source[i % source.Length] * edge * (unseen + ((1 - unseen) * seen)) * throb);
        }
        return CueSample.FromSamples($"{(drone ?? Tone).Name} (preview)", samples);
    }

    private static int Frames(int milliseconds) => milliseconds * CueWave.SampleRate / 1000;

    private static CueSample MakeTone()
    {
        double[] levels = [0.36, 0.28, 0.16, 0.06];
        var samples = new float[CueWave.SampleRate];
        for (var i = 0; i < samples.Length; i++)
        {
            for (var n = 0; n < levels.Length; n++)
            {
                samples[i] += (float)(levels[n] * Math.Sin(2 * Math.PI * Hertz * (n + 1) * i / CueWave.SampleRate));
            }
        }
        return CueSample.FromSamples("enemy-drone-tone", samples);
    }
}
