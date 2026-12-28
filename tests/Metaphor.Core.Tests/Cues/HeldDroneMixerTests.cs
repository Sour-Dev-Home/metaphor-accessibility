using Metaphor.Core.Cues;

namespace Metaphor.Core.Tests.Cues;

/// <summary>A held tone that glides and throbs in the mixer (#2487): the enemy drone moves to a new level, side and throb
/// with no step, throbs at the same pitch, and fades out instead of stopping; a tone that asks for neither is as it was.
/// </summary>
[Trait("Category", "Unit")]
public sealed class HeldDroneMixerTests
{
    private const double Hertz = 200;
    private const int Glide = EnemyDrone.GlideMilliseconds;

    private static readonly HeldTone Steady = new(Hertz, 0, 50, GlideMilliseconds: Glide);

    private readonly List<string> logged = [];

    // Holds each tone for its number of buffers, again before each one as the cue player does; null silences.
    private float[] Render(params (HeldTone? Tone, int Slots)[] steps)
    {
        var device = new FakeWaveDevice();
        using var mixer = new CueMixer(device, logged.Add);
        var first = true;
        foreach (var (tone, slots) in steps)
        {
            for (var i = 0; i < slots; i++)
            {
                if (tone is { } held)
                {
                    mixer.Hold(ToneChannel.SightZone, held, 100, first);
                }
                else
                {
                    mixer.Silence(ToneChannel.SightZone);
                }
                if (!first)
                {
                    device.Opened.Single().Finish(1);
                }
                mixer.Pump();
                first = false;
            }
        }
        Assert.Empty(logged);
        return [.. device.Opened.Single().Frames.Select(sample => (float)sample)];
    }

    private static float[] Ear(float[] frames, int ear) => [.. frames.Where((_, i) => i % 2 == ear)];

    // The peak of each buffer.
    private static float[] Peaks(float[] ear) => [.. ear.Chunk(CueMixer.FramesPerSlot).Select(slot => slot.Max(Math.Abs))];

    // The furthest the wave's slope turns between two samples: a click stands far over a sine's own.
    private static double Bend(float[] ear) =>
        Enumerable.Range(1, ear.Length - 2).Max(i => Math.Abs(ear[i + 1] - (2.0 * ear[i]) + ear[i - 1]));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ANewLevelSideAndThrobAreReachedOverManyBuffersWithNoClick(bool hrtf)
    {
        var from = Steady with { Pan = -0.9, Bearing = 1.4, Hrtf = hrtf };
        var to = Steady with { Pan = 0.9, Bearing = -1.4, Hrtf = hrtf, Volume = 100, ThrobHertz = 3 };
        var frames = Render((from, 40), (to, 60), (from, 60), (null, 40));

        var loudest = Render((to with { ThrobHertz = 0 }, 60));
        foreach (var ear in new[] { 0, 1 })
        {
            // No sharper than the loudest tone held still, but for rounding to whole samples.
            Assert.True(Bend(Ear(frames, ear)) < (Bend(Ear(loudest, 1)) * 1.2) + 4, $"ear {ear} clicks");
        }
    }

    [Fact]
    public void ALouderToneSwellsUpWithoutAStep()
    {
        var peaks = Peaks(Ear(Render((Steady, 60), (Steady with { Volume = 100 }, 40)), 0));

        var before = peaks[55];
        var after = peaks[^1];
        Assert.Equal(4, after / before, 1);
        // Halfway there after a glide, not at once, and never down on the way.
        var rise = peaks[59..];
        Assert.True(rise[2] < after * 0.8);
        Assert.All(rise.Zip(rise.Skip(1)), pair => Assert.True(pair.Second >= pair.First - 2));
    }

    [Fact]
    public void AThrobTurnsTheLevelDownAndUpAtTheSamePitch()
    {
        var steady = Ear(Render((Steady, 200)), 0)[^(CueWave.SampleRate * 2)..];
        var throbbing = Ear(Render((Steady with { ThrobHertz = 3 }, 200)), 0)[^(CueWave.SampleRate * 2)..];

        var peaks = Peaks(throbbing);
        Assert.Equal(steady.Max(), throbbing.Max(), steady.Max() * 0.02);
        Assert.Equal(1 - CueWave.ThrobDepth, peaks.Min() / peaks.Max(), 0.05);
        // Six throbs in two seconds.
        var middle = (peaks.Min() + peaks.Max()) / 2;
        Assert.InRange(peaks.Zip(peaks.Skip(1)).Count(pair => pair.First < middle && pair.Second >= middle), 5, 7);
        // The wave still crosses zero as often: the pitch hasn't moved.
        Assert.InRange(Crossings(throbbing) - Crossings(steady), -1, 1);
    }

    private static int Crossings(float[] ear) => ear.Zip(ear.Skip(1)).Count(pair => pair.First < 0 && pair.Second >= 0);

    [Fact]
    public void SilencedItFadesOutAndTheVoiceEnds()
    {
        var device = new FakeWaveDevice();
        using var mixer = new CueMixer(device, logged.Add);
        mixer.Hold(ToneChannel.SightZone, Steady, 100);
        mixer.Pump();
        var stream = device.Opened.Single();
        for (var i = 0; i < 60; i++)
        {
            stream.Finish(1);
            mixer.Pump();
        }
        var busy = true;
        var buffers = 0;
        while (busy)
        {
            mixer.Silence(ToneChannel.SightZone);
            stream.Finish(1);
            busy = mixer.Pump();
            Assert.True(++buffers < 60, "it never ends");
        }

        // Longer than one buffer, over within a second.
        Assert.True(buffers > CueMixer.Slots + 4, $"gone after {buffers} buffers");
    }

    [Fact]
    public void AToneWithNoGlideStillMovesWithinOneBuffer()
    {
        var peaks = Peaks(Ear(Render(
            (Steady with { GlideMilliseconds = 0 }, 20), (Steady with { GlideMilliseconds = 0, Volume = 100 }, 10)), 0));

        Assert.Equal(peaks[^1], peaks[CueMixer.Slots + 20], peaks[^1] * 0.01);
    }

    [Fact]
    public void ThePreviewIsSteadyThenLouderAndThrobbing()
    {
        var preview = EnemyDrone.Preview(null).Samples.ToArray();
        var peaks = Peaks(preview);
        var half = peaks.Length / 2;

        var unseen = peaks[10..(half - 5)];
        Assert.True(unseen.Max() / unseen.Min() < 1.05);
        // Played at the seen volume, so its first half is down by the square of the two volumes' ratio.
        var ratio = (double)EnemyDrone.SeenVolume / EnemyDrone.NearVolume;
        Assert.Equal(ratio * ratio, peaks[half..].Max() / unseen.Max(), 0.1);
        Assert.True(peaks[(half + 10)..^10].Min() < peaks[half..].Max() * 0.5);
        Assert.Equal(0, preview[0]);
        Assert.Equal(0, preview[^1]);
    }
}
