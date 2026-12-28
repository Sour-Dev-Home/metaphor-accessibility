namespace Metaphor.Core.Cues;

/// <summary>What a <see cref="CueMixer"/> voice plays, one buffer at a time, on <see cref="CuePlayer"/>'s thread.
/// </summary>
internal interface IMixerSource
{
    /// <summary>Fills <paramref name="frames"/> from the start and returns how many frames it wrote; 0 once
    /// finished.</summary>
    int Render(Span<short> frames);
}

/// <summary>A one-shot cue's interleaved stereo frames, played once through.</summary>
internal sealed class OneShotSource(short[] frames) : IMixerSource
{
    private int position;

    public int Render(Span<short> buffer)
    {
        var count = Math.Min(buffer.Length, frames.Length - position);
        frames.AsSpan(position, count).CopyTo(buffer);
        position += count;
        return count / 2;
    }
}

/// <summary>A held voice, shaped by its <see cref="StereoStage"/>.</summary>
internal interface IHeldSource : IMixerSource
{
    StereoStage Stage { get; }

    /// <summary>Glides to silence over the next buffer, or the tone's own glide, then finishes.</summary>
    void FadeOut();
}

/// <summary>A recorded sound (#841), its gains, pitch and filters gliding as a held tone's do: once through or
/// looping.</summary>
internal sealed class SampledSource(CueSample sample, bool loops) : IHeldSource
{
    private double position;

    public CueSample Sample => sample;

    public double Pitch { get; set; } = 1;

    public StereoStage Stage { get; } = new();

    public void FadeOut() => Stage.FadeOut();

    public int Render(Span<short> buffer)
    {
        var samples = sample.Samples;
        if (Stage.Finished || (!loops && position >= samples.Length))
        {
            return 0;
        }
        var maxFrames = buffer.Length / 2;
        var pitch = Pitch;
        var count = loops
            ? maxFrames
            : Math.Min(maxFrames, pitch == 1
                ? samples.Length - (int)position
                : Math.Max(1, (int)Math.Ceiling((samples.Length - position) / pitch)));
        Stage.BeginBuffer();
        var written = 0;
        for (var i = 0; i < count; i++)
        {
            if (!loops && position >= samples.Length)
            {
                break;
            }
            double wave;
            if (pitch == 1)
            {
                var idx = (int)position;
                wave = samples[idx];
                position = loops && idx + 1 == samples.Length ? 0 : idx + 1;
            }
            else
            {
                var idx = (int)position;
                var frac = position - idx;
                var next = idx + 1 < samples.Length ? idx + 1 : (loops ? 0 : idx);
                wave = samples[idx] + ((samples[next] - samples[idx]) * frac);
                position += pitch;
                if (loops && position >= samples.Length)
                {
                    position %= samples.Length;
                }
            }
            Stage.WriteSample(buffer, i, count, wave);
            written++;
        }
        Stage.EndBuffer(buffer, written);
        return written;
    }
}

/// <summary>A held sine or broadband wave whose pitch changes keep its phase.</summary>
internal sealed class WaveSource : IHeldSource
{
    private double phase;
    private double hertz;
    private int partials = 1;

    public StereoStage Stage { get; } = new();

    public void Target(double hertz, int partials)
    {
        this.hertz = hertz;
        this.partials = partials;
    }

    public void FadeOut() => Stage.FadeOut();

    public int Render(Span<short> buffer)
    {
        if (Stage.Finished)
        {
            return 0;
        }
        var count = buffer.Length / 2;
        var step = 2 * Math.PI * hertz / CueWave.SampleRate;
        Stage.BeginBuffer();
        for (var i = 0; i < count; i++)
        {
            Stage.WriteSample(buffer, i, count, CueWave.Broadband(phase, partials));
            phase += step;
        }
        Stage.EndBuffer(buffer, count);
        phase %= 2 * Math.PI;
        return count;
    }
}
