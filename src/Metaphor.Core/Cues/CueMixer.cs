namespace Metaphor.Core.Cues;

/// <summary>The software voice mixer (ADR 0019, #928): a fixed set of voices summed into a single output stream, so
/// continuous sonar voices, wall tones, path-finding beeps and one-shot cues overlap on one <see cref="IWaveDevice"/>
/// handle while Windows mixes that stream with speech. <see cref="CueChannels"/> play one-shot cues; each
/// <see cref="ToneChannel"/> holds one tone or sample. Not thread-safe: <see cref="CuePlayer"/>'s thread owns it, and
/// <see cref="Pump"/> is called while anything plays.</summary>
/// <remarks>Initial waveOut streaming approach from BlindGuyNW's FF6ScreenReader (CREDITS.md); no code was taken from
/// it, and this is written from Microsoft's waveOut documentation. The head-shadow far ear (#1035) follows the idea in
/// Unseen Desire 0.1.9 (heavenay.com/unseenDesire, Haru, GPL-3.0 per its docs, source not published; 0.1.9 release
/// notes, no code read; CREDITS.md).</remarks>
public sealed class CueMixer : IDisposable
{
    /// <summary>How many one-shot cues can sound at once; another one is dropped.</summary>
    public const int CueChannels = 2;

    /// <summary>Buffers on the output stream.</summary>
    public const int Slots = 4;

    /// <summary>Frames per buffer: 20 ms, so at most 80 ms is queued and a held tone's change is heard within that.
    /// </summary>
    public const int FramesPerSlot = CueWave.SampleRate / 50;

    private static readonly int ToneChannels = Enum.GetValues<ToneChannel>().Length;

    private readonly IWaveDevice device;
    private readonly Action<string> log;
    private readonly Voice[] voices;
    private readonly short[] voiceScratch = new short[FramesPerSlot * 2];
    private readonly int[] mixScratch = new int[FramesPerSlot * 2];
    private readonly short[] outScratch = new short[FramesPerSlot * 2];
    private WaveSlots? stream;
    private bool failed;

    /// <param name="device">Where the mixer's output stream is opened, the first time anything plays.</param>
    /// <param name="log">Where the first failure to play is reported.</param>
    public CueMixer(IWaveDevice device, Action<string> log)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(log);
        this.device = device;
        this.log = log;
        voices = [.. Enumerable.Range(0, ChannelCount).Select(_ => new Voice())];
    }

    /// <summary>Every voice: the one-shot cue voices, then one per <see cref="ToneChannel"/>.</summary>
    public static int ChannelCount => CueChannels + ToneChannels;

    /// <summary>Starts <paramref name="frames"/> (interleaved stereo) on an idle cue voice. Returns false, dropping
    /// it, when every cue voice is busy.</summary>
    public bool Play(short[] frames)
    {
        ArgumentNullException.ThrowIfNull(frames);
        for (var i = 0; i < CueChannels; i++)
        {
            if (voices[i].Source is null)
            {
                voices[i].Source = new OneShot(frames);
                return true;
            }
        }
        return false;
    }

    /// <summary>Starts the tone on its voice, or moves the one already held there to it: the pitch changes without
    /// a break in the wave, and the loudness, position, filter and head-shadow glide over the next buffer.</summary>
    /// <param name="channel">The tone's channel.</param>
    /// <param name="tone">Its pitch, place and volume; values out of range are clamped.</param>
    /// <param name="masterVolume">The sound cue volume setting, 0 to 100.</param>
    /// <param name="restart">Whether this is a new hold: a tone's <see cref="HeldTone.Sample"/> that doesn't loop plays
    /// from its start on a new hold, and only then; one that loops starts only when it isn't the sound held already.
    /// </param>
    public void Hold(ToneChannel channel, HeldTone tone, int masterVolume, bool restart = false)
    {
        var voice = voices[CueChannels + (int)channel];
        var peak = CueWave.Peak(Math.Clamp(masterVolume, 0, 100)) * Gain(tone.Volume);
        if (tone.Sample is { } sample)
        {
            var playing = voice.Source as Sampled;
            if (playing is null || playing.Sample != sample || (restart && !tone.Loops))
            {
                if (!restart && !tone.Loops)
                {
                    // A sound that has played through stays finished until it is held anew.
                    return;
                }
                playing = new Sampled(sample, tone.Loops);
                voice.Source = playing;
            }
            playing.Pitch = double.IsNaN(tone.Pitch) ? 1 : Math.Clamp(tone.Pitch, 0.25, 4);
            playing.Stage.Target(peak, tone.Pan, tone.Muffled, tone.CutoffHertz, tone.HeadShadow);
            return;
        }
        var hertz = double.IsNaN(tone.Hertz)
            ? HeldTone.MinHertz
            : Math.Clamp(tone.Hertz, HeldTone.MinHertz, HeldTone.MaxHertz);
        if (voice.Source is not Held held)
        {
            held = new Held();
            voice.Source = held;
        }
        held.Target(hertz, tone.Broadband ? CueWave.Partials(hertz) : 1);
        held.Stage.Target(peak, tone.Pan, tone.Muffled, tone.CutoffHertz, tone.HeadShadow);
    }

    /// <summary>Fades the channel's tone out over one buffer, then leaves the voice idle.</summary>
    public void Silence(ToneChannel channel)
    {
        if (voices[CueChannels + (int)channel].Source is IHeld held)
        {
            held.FadeOut();
        }
    }

    /// <summary>Takes back the buffers that have played and refills them with the sum of active voices. Returns true
    /// while any voice has sound queued or still to come, so the caller knows to call again soon.</summary>
    public bool Pump()
    {
        try
        {
            Refill();
        }
#pragma warning disable CA1031 // A device failure (no device, a driver error) must never end the thread or reach the game.
        catch (Exception e)
#pragma warning restore CA1031
        {
            Fail(e);
            foreach (var voice in voices)
            {
                voice.Source = null;
            }
            Close();
        }
        return voices.Any(voice => voice.Source is not null) || stream is { Playing: true };
    }

    /// <summary>Stops every voice and closes the stream.</summary>
    public void Dispose()
    {
        foreach (var voice in voices)
        {
            voice.Source = null;
        }
        Close();
    }

    /// <summary>Reports a failure to play that happened outside the mixer, once, like the mixer's own.</summary>
    public void Report(Exception e) => Fail(e);

    private void Refill()
    {
        stream?.Reclaim();
        while (voices.Any(voice => voice.Source is not null))
        {
            stream ??= new WaveSlots(device.Open(Slots, FramesPerSlot), Slots);
            if (stream.FreeSlots == 0)
            {
                return;
            }
            Array.Clear(mixScratch);
            var maxFrames = 0;
            foreach (var voice in voices)
            {
                if (voice.Source is not { } source)
                {
                    continue;
                }
                var count = source.Render(voiceScratch);
                if (count == 0)
                {
                    voice.Source = null;
                    continue;
                }
                var samples = count * 2;
                for (var i = 0; i < samples; i++)
                {
                    mixScratch[i] += voiceScratch[i];
                }
                if (count > maxFrames)
                {
                    maxFrames = count;
                }
            }
            if (maxFrames == 0)
            {
                return;
            }
            var totalSamples = maxFrames * 2;
            for (var i = 0; i < totalSamples; i++)
            {
                outScratch[i] = Limit(mixScratch[i]);
            }
            stream.Write(outScratch.AsSpan(0, totalSamples));
        }
    }

    private void Close()
    {
        if (stream is not { } open)
        {
            return;
        }
        stream = null;
        try
        {
            if (!open.Close())
            {
                Fail(new InvalidOperationException("a buffer was still queued after reset; its memory is kept"));
            }
        }
#pragma warning disable CA1031 // As in Pump: a stream that won't close is dropped, its buffers kept.
        catch (Exception e)
#pragma warning restore CA1031
        {
            Fail(e);
        }
    }

    private void Fail(Exception e)
    {
        if (!failed)
        {
            failed = true;
            log($"sound cue failed to play ({e.Message}); later failures are not logged");
        }
    }

    /// <summary>Where the soft limiter starts bending the summed stream: one voice's peak at volume 100
    /// (<see cref="CueWave.Peak"/>), so a single sound passes unchanged and only overlapping ones are compressed.
    /// </summary>
    public static readonly double LimiterKnee = Math.Ceiling(CueWave.Peak(100));

    // The limiter's ceiling, one step inside full scale, so no sum ever reaches ±32767. It is a soft clipper: a very
    // loud overlap still flattens near the ceiling, but rounded rather than cut off square.
    private const double LimiterCeiling = short.MaxValue - 1;

    /// <summary>The summed sample <paramref name="mixed"/> through the soft limiter (#928 review): linear up to
    /// <see cref="LimiterKnee"/>, then a tanh curve that approaches but never passes the ceiling, so several loud
    /// voices in phase are squeezed instead of hard-clipped. Deterministic and allocation-free.</summary>
    public static short Limit(int mixed)
    {
        var magnitude = Math.Abs((double)mixed);
        if (magnitude <= LimiterKnee)
        {
            return (short)mixed;
        }
        var room = LimiterCeiling - LimiterKnee;
        var bent = LimiterKnee + (room * Math.Tanh((magnitude - LimiterKnee) / room));
        return (short)(mixed < 0 ? -(int)bent : (int)bent);
    }

    // A held tone's own volume, 0 to 100, on the same square curve as the setting.
    private static double Gain(int volume)
    {
        var clamped = Math.Clamp(volume, 0, 100) / 100.0;
        return clamped * clamped;
    }

    private sealed class Voice
    {
        public ISource? Source { get; set; }
    }

    private interface ISource
    {
        /// <summary>Fills <paramref name="frames"/> from the start and returns how many frames it wrote; 0 once
        /// finished.</summary>
        int Render(Span<short> frames);
    }

    private sealed class OneShot(short[] frames) : ISource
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

    private interface IHeld : ISource
    {
        /// <summary>Glides to silence over the next buffer, then finishes.</summary>
        void FadeOut();
    }

    // A recorded sound (#841), its gains, pitch and filters gliding as a held tone's do: once through or looping.
    private sealed class Sampled(CueSample sample, bool loops) : IHeld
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
            Stage.EndBuffer();
            return written;
        }
    }

    private sealed class Held : IHeld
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
            for (var i = 0; i < count; i++)
            {
                Stage.WriteSample(buffer, i, count, CueWave.Broadband(phase, partials));
                phase += step;
            }
            Stage.EndBuffer();
            phase %= 2 * Math.PI;
            return count;
        }
    }
}
