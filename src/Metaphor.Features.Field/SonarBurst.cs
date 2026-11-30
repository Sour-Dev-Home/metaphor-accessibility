using Metaphor.Core.Cues;

namespace Metaphor.Features.Field;

/// <summary>Shapes one sonar voice's loop (#1110): a single sound of the player's chosen length, faded in and out,
/// started <c>offset</c> into a loop and silent for the rest, so voices on different offsets never start together.
/// </summary>
public static class SonarBurst
{
    private const float FallbackGain = 0.4f;

    /// <summary>The loop for a voice: <paramref name="source"/>'s first <paramref name="soundMilliseconds"/> (a sine at
    /// <paramref name="hertz"/> when null, the synthesized fallback), faded over a quarter of its length at each end,
    /// placed <paramref name="offsetMilliseconds"/> in a loop of <paramref name="loopMilliseconds"/>, then turned so it
    /// starts at <paramref name="phaseMilliseconds"/> of the loop: playing from that moment keeps the sound on the
    /// loop's own clock, however late the voice began. Unless <paramref name="faded"/> the sound keeps its own envelope
    /// (#1085's set 3, whose files are shaped whole).</summary>
    public static CueSample Make(
        string name, CueSample? source, double hertz, int loopMilliseconds, int soundMilliseconds,
        int offsetMilliseconds, long phaseMilliseconds, bool faded = true)
    {
        var loop = Frames(Math.Max(1, loopMilliseconds));
        var sound = Math.Min(loop, Frames(Math.Max(1, soundMilliseconds)));
        var offset = Math.Clamp(Frames(Math.Max(0, offsetMilliseconds)), 0, loop - sound);
        var fade = Math.Max(1, sound / 4);
        var shaped = new float[loop];
        for (var i = 0; i < sound; i++)
        {
            // A file shorter than the sound (#1085's 500 ms notes under a longer field.sonarLength) ends in silence
            // rather than striking again.
            var raw = source is { Samples.Length: > 0 } file
                ? (i < file.Samples.Length ? file.Samples[i] : 0)
                : FallbackGain * (float)Math.Sin(2 * Math.PI * hertz * i / CueWave.SampleRate);
            var edge = Math.Min(Math.Min(i, sound - 1 - i), fade) / (double)fade;
            var envelope = (float)Math.Sin(Math.Clamp(edge, 0, 1) * Math.PI / 2);
            shaped[offset + i] = faded ? raw * envelope * envelope : raw;
        }
        var phase = (int)(((phaseMilliseconds % loopMilliseconds) + loopMilliseconds) % loopMilliseconds);
        var turn = Frames(phase) % loop;
        var turned = new float[loop];
        for (var i = 0; i < loop; i++)
        {
            turned[i] = shaped[(i + turn) % loop];
        }
        return CueSample.FromSamples(name, turned);
    }

    private static int Frames(int milliseconds) => (int)((long)milliseconds * CueWave.SampleRate / 1000);
}
