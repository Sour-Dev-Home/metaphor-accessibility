namespace Metaphor.Core.Cues;

/// <summary>The pulse a field enemy makes (#693, #2487): its length, shape, rates and volumes, in one place so the field,
/// the scan pulse and the settings menu's "Hear the sounds" play the same sound at the same level (#2067). The marimba
/// could not be heard on 2026-12-28; the maintainer then approved a louder one by ear, and these numbers and the files'
/// levels (<c>tools/Metaphor.NavSounds</c>) give that through the mixer. Seeing the player changes the level and the rate,
/// never the pitch: higher was grating (by ear 2026-12-28).</summary>
public static class EnemyPulse
{
    /// <summary>The fallback tone with no sound file: E4.</summary>
    public const double Hertz = 330;

    /// <summary>How long one pulse lasts: the part of the chosen sound that is played.</summary>
    public const int Milliseconds = 400;

    /// <summary>How long a pulse takes to fade in: only enough not to click, so a struck note keeps its attack.</summary>
    public const int FadeInMilliseconds = 3;

    /// <summary>How long a pulse takes to fade out at its end.</summary>
    public const int FadeOutMilliseconds = 120;

    /// <summary>How often an enemy that can't see the player pulses.</summary>
    public const int QuietEveryMilliseconds = 1200;

    /// <summary>How often an enemy that sees the player pulses.</summary>
    public const int SeenEveryMilliseconds = 700;

    /// <summary>The volume of an enemy that can't see the player, beside them: 6 dB under <see cref="SeenVolume"/> (gain is
    /// the volume's square, <see cref="CueWave.Peak"/>).</summary>
    public const int NearVolume = 71;

    /// <summary>The volume of an enemy that can't see the player, at the edge of the range: 11 dB under
    /// <see cref="NearVolume"/>.</summary>
    public const int FarVolume = 38;

    /// <summary>The volume of an enemy that sees the player, wherever it is.</summary>
    public const int SeenVolume = 100;

    /// <summary>The silence before a pulse played once: a voice fades in over its first buffer, which would blunt the
    /// attack.</summary>
    public const int LeadMilliseconds = 1000 * CueMixer.FramesPerSlot / CueWave.SampleRate;

    private const float ToneLevel = 0.4f;

    /// <summary>One pulse of <paramref name="source"/>, or of the fallback tone when null: its first
    /// <see cref="Milliseconds"/>, faded in and out, <paramref name="leadMilliseconds"/> of silence before it.</summary>
    public static CueSample Shaped(CueSample? source, int leadMilliseconds = 0)
    {
        var lead = Frames(leadMilliseconds);
        var length = Frames(Milliseconds);
        var samples = new float[lead + length];
        for (var i = 0; i < length; i++)
        {
            var raw = source is null
                ? ToneLevel * (float)Math.Sin(2 * Math.PI * Hertz * i / CueWave.SampleRate)
                : i < source.Samples.Length ? source.Samples[i] : 0;
            samples[lead + i] = raw * (float)(Fade(i, FadeInMilliseconds) * Fade(length - 1 - i, FadeOutMilliseconds));
        }
        return CueSample.FromSamples(source?.Name ?? "sight-zone-tone", samples);
    }

    /// <summary>What "Hear the sounds" plays for <paramref name="source"/>, once through at <see cref="SeenVolume"/>: two
    /// pulses of an enemy beside the player that can't see them, then three of one that can, each at its rate.</summary>
    public static CueSample Preview(CueSample? source)
    {
        var pulse = Shaped(source, LeadMilliseconds).Samples;
        const float quiet = (float)NearVolume * NearVolume / (SeenVolume * SeenVolume);
        const int seenAt = 2 * QuietEveryMilliseconds;
        (int At, float Gain)[] pulses =
        [
            (0, quiet), (QuietEveryMilliseconds, quiet),
            (seenAt, 1), (seenAt + SeenEveryMilliseconds, 1), (seenAt + (2 * SeenEveryMilliseconds), 1),
        ];
        var samples = new float[Frames(pulses[^1].At) + pulse.Length];
        foreach (var (at, gain) in pulses)
        {
            for (var i = 0; i < pulse.Length; i++)
            {
                samples[Frames(at) + i] = pulse[i] * gain;
            }
        }
        return CueSample.FromSamples($"{source?.Name ?? "sight-zone-tone"} (preview)", samples);
    }

    // A raised sine from 0 to 1 over the milliseconds from an end.
    private static double Fade(int fromEnd, int milliseconds)
    {
        var sine = Math.Sin(Math.Min(1, fromEnd / (double)Frames(milliseconds)) * Math.PI / 2);
        return sine * sine;
    }

    private static int Frames(int milliseconds) => milliseconds * CueWave.SampleRate / 1000;
}
