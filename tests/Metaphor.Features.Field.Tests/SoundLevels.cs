using Metaphor.Core.Cues;
using Metaphor.Core.Tests.Cues;

namespace Metaphor.Features.Field.Tests;

/// <summary>Renders held tones through the real <see cref="CueMixer"/> and measures how loud what reaches the device is
/// (#2487), so a sound too quiet to hear fails a test.</summary>
internal static class SoundLevels
{
    /// <summary>The window a level is measured over: 50 ms.</summary>
    public const int Window = CueWave.SampleRate / 20;

    /// <summary>The device's interleaved frames for <paramref name="tones"/> held together for
    /// <paramref name="slots"/> buffers at the sound cue volume <paramref name="master"/>.</summary>
    public static short[] Render(int slots, int master, params (ToneChannel Channel, HeldTone Tone)[] tones)
    {
        var device = new FakeWaveDevice();
        using var mixer = new CueMixer(device, problem => throw new InvalidOperationException(problem));
        foreach (var (channel, tone) in tones)
        {
            mixer.Hold(channel, tone, master, restart: true);
        }
        mixer.Pump();
        var stream = device.Opened.Single();
        for (var i = CueMixer.Slots; i < slots; i++)
        {
            stream.Finish(1);
            mixer.Pump();
        }
        return stream.Frames;
    }

    /// <summary>The loudest 50 ms of <paramref name="frames"/>, both ears' power averaged, in decibels against full scale,
    /// weighted as the ear hears low and middle pitches (<see cref="AWeighting"/>).</summary>
    public static double Weighted(short[] frames)
    {
        var (at, level) = Loudest(frames);
        double all = 0, heard = 0;
        for (var ear = 0; ear < 2; ear++)
        {
            for (var bin = 1; bin < 400; bin++)
            {
                double re = 0, im = 0;
                for (var i = 0; i < Window; i++)
                {
                    var angle = 2 * Math.PI * bin * i / Window;
                    var value = frames[(2 * (at + i)) + ear] * (0.5 - (0.5 * Math.Cos(2 * Math.PI * i / Window)));
                    re += value * Math.Cos(angle);
                    im += value * Math.Sin(angle);
                }
                var power = (re * re) + (im * im);
                all += power;
                heard += power * Math.Pow(10, AWeighting(bin * (double)CueWave.SampleRate / Window) / 10);
            }
        }
        return level + (10 * Math.Log10(heard / all));
    }

    /// <summary>The loudest 50 ms of <paramref name="frames"/>, unweighted: where it starts and its level.</summary>
    public static (int At, double Decibels) Loudest(short[] frames)
    {
        var best = 0.0;
        var at = 0;
        for (var start = 0; start + Window <= frames.Length / 2; start += Window / 5)
        {
            var energy = 0.0;
            for (var i = 2 * start; i < 2 * (start + Window); i++)
            {
                energy += (double)frames[i] * frames[i];
            }
            if (energy > best)
            {
                (best, at) = (energy, start);
            }
        }
        return (at, 10 * Math.Log10(best / (2 * Window) / (32768.0 * 32768)));
    }

    /// <summary>The share of <paramref name="samples"/>' power above <paramref name="hertz"/>, over its first second.
    /// </summary>
    public static double PowerAbove(float[] samples, double hertz)
    {
        // By Parseval: the power of all less that of the 1 Hz bins up to the pitch.
        var second = samples.AsSpan(0, CueWave.SampleRate).ToArray();
        var total = second.Sum(value => (double)value * value);
        var below = 0.0;
        for (var bin = 0; bin <= (int)hertz; bin++)
        {
            var turn = 2 * Math.PI * bin / second.Length;
            double previous = 0, before = 0;
            foreach (var value in second)
            {
                (previous, before) = (value + (2 * Math.Cos(turn) * previous) - before, previous);
            }
            var power = (previous * previous) + (before * before) - (2 * Math.Cos(turn) * previous * before);
            below += (bin == 0 ? 1 : 2) * power / second.Length;
        }
        return Math.Max(0, 1 - (below / total));
    }

    /// <summary>IEC 61672-1's A-weighting at <paramref name="hertz"/>, in decibels.</summary>
    public static double AWeighting(double hertz)
    {
        var f2 = hertz * hertz;
        var middle = Math.Sqrt((f2 + (107.7 * 107.7)) * (f2 + (737.9 * 737.9)));
        var r = 12194.0 * 12194 * f2 * f2 / ((f2 + (20.6 * 20.6)) * middle * (f2 + (12194.0 * 12194)));
        return (20 * Math.Log10(r)) + 2.0;
    }
}
