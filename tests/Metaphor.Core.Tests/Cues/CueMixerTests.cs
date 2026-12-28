using Metaphor.Core.Cues;

namespace Metaphor.Core.Tests.Cues;

/// <summary>The software voice mixer (ADR 0019, #637, #928, #1035): active voices sum into a single output stream, a
/// held tone changes pitch, place, filter and loudness without a click, and head-shadow stereo keeps the far ear
/// quieter, delayed and duller.</summary>
[Trait("Category", "Unit")]
public sealed class CueMixerTests
{
    private readonly List<string> logged = [];

    [Fact]
    public void TwoCuesOverlapSummedIntoOneOutputStream()
    {
        var device = new FakeWaveDevice();
        using var mixer = new CueMixer(device, logged.Add);
        var ally = Rendered(Cue.AllyHit, pan: -1);
        var enemy = Rendered(Cue.EnemyHit, pan: 1);

        Assert.True(mixer.Play(ally));
        Assert.True(mixer.Play(enemy));
        mixer.Pump();

        // Both voices sum into a single device stream: left carries ally, right carries enemy.
        var output = Assert.Single(device.Opened);
        Assert.True(output.Queued > 0);
        var expected = Enumerable.Range(0, output.Frames.Length)
            .Select(i => CueMixer.Limit(ally[i] + enemy[i]))
            .ToArray();
        Assert.Equal(expected, output.Frames);
        Assert.Empty(logged);
    }

    // #2487: an enemy pulse changing rate mid-note, or a preview played again, cut the old sound off with a click.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AHeldSoundThatAnotherReplacesFadesOut(bool loops)
    {
        var device = new FakeWaveDevice();
        using var mixer = new CueMixer(device, logged.Add);
        var steady = CueSample.FromSamples("steady", [.. Enumerable.Repeat(0.5f, CueWave.SampleRate)]);
        var silence = CueSample.FromSamples("silence", new float[CueWave.SampleRate]);
        mixer.Hold(ToneChannel.SightZone, new HeldTone(330, 0, 100, steady, loops), 100, restart: true);
        mixer.Pump();
        mixer.Hold(ToneChannel.SightZone, new HeldTone(330, 0, 100, silence, loops), 100, restart: true);
        mixer.Hold(ToneChannel.SightZone, new HeldTone(330, 0, 100, silence, loops), 100, restart: true);
        var output = Assert.Single(device.Opened);
        output.Finish(2);
        mixer.Pump();

        var left = output.Frames.Where((_, i) => i % 2 == 0).ToArray();
        var held = left[(CueMixer.Slots * CueMixer.FramesPerSlot) - 1];
        Assert.True(held > 5000);
        Assert.Equal(0, left[^1]);
        Assert.True(left.Zip(left.Skip(1)).Max(pair => Math.Abs(pair.Second - pair.First)) < held / 100, "it is cut off");
    }

    // One replaced a buffer after it came, while the sound before it still fades, fades out too.
    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public void ASoundReplacedWhileAnotherStillFadesIsNotCutOff(int buffersApart, bool hrtf)
    {
        var device = new FakeWaveDevice();
        using var mixer = new CueMixer(device, logged.Add);
        var steps = CueWave.SampleRate / 100;
        CueSample Low(string name) => CueSample.FromSamples(
            name, [.. Enumerable.Range(0, steps * 100).Select(i => (float)(0.5 * Math.Sin(2 * Math.PI * i / steps)))]);
        void Play(CueSample sample, int buffers)
        {
            mixer.Hold(ToneChannel.SightZone, new HeldTone(100, 0, 100, sample, Loops: true, Hrtf: hrtf), 100, restart: true);
            for (var i = 0; i < buffers; i++)
            {
                mixer.Pump();
                device.Opened.Single().Finish(1);
            }
        }

        Play(Low("first"), 10);
        Play(Low("second"), buffersApart);
        Play(CueSample.FromSamples("silence", new float[CueWave.SampleRate]), 10);

        var left = device.Opened.Single().Frames.Where((_, i) => i % 2 == 0).Select(sample => (int)sample).ToArray();
        // A 100 Hz wave's own steepest step is 1.4% of its peak; a cut is a large part of it.
        Assert.True(left.Zip(left.Skip(1)).Max(pair => Math.Abs(pair.Second - pair.First)) < left.Max() * 0.05, "it is cut off");
        Assert.Equal(0, left[^1]);
    }

    [Fact]
    public void ACueIsDroppedWhileEveryCueChannelIsBusyAndPlaysOnceOneIsFree()
    {
        var device = new FakeWaveDevice();
        using var mixer = new CueMixer(device, logged.Add);
        var cue = Rendered(Cue.EnemyHit, pan: 0);
        for (var i = 0; i < CueMixer.CueChannels; i++)
        {
            Assert.True(mixer.Play(cue));
        }
        mixer.Pump();

        Assert.False(mixer.Play(cue));

        var output = Assert.Single(device.Opened);
        while (mixer.Pump() && output.Queued > 0)
        {
            output.Finish(CueMixer.Slots);
        }
        Assert.True(mixer.Play(cue));
        Assert.Single(device.Opened);
    }

    [Fact]
    public void ACueIsWrittenWholeAcrossSlotsAsTheyAreReleased()
    {
        var device = new FakeWaveDevice();
        using var mixer = new CueMixer(device, logged.Add);
        var cue = Rendered(Cue.AllyHit, pan: 0.5);
        mixer.Play(cue);

        while (mixer.Pump())
        {
            device.Opened[0].Finish(1);
        }

        Assert.Equal(cue, device.Opened[0].Frames);
        Assert.All(device.Opened[0].Buffers, buffer => Assert.InRange(buffer.Length, 2, CueMixer.FramesPerSlot * 2));
        Assert.Empty(device.Opened[0].Violations);
    }

    [Fact]
    public void AHeldToneMovesFromLeftToRightWithoutABreak()
    {
        var device = new FakeWaveDevice();
        using var mixer = new CueMixer(device, logged.Add);
        mixer.Hold(ToneChannel.Guidance, new HeldTone(440, -1, 100), 100);
        mixer.Pump();
        var output = device.Opened.Single();

        // Fully left: the right ear hears nothing.
        Assert.All(Right(output.Buffers[1]), sample => Assert.Equal(0, sample));
        Assert.True(Peak(Left(output.Buffers[1])) > 0.9 * CueWave.Peak(100));

        mixer.Hold(ToneChannel.Guidance, new HeldTone(440, 1, 100), 100);
        output.Finish(CueMixer.Slots);
        mixer.Pump();
        var glide = output.Buffers[CueMixer.Slots];
        var settled = output.Buffers[CueMixer.Slots + 1];

        // The first new buffer glides across; the next is fully right.
        Assert.True(Peak(Right(glide)) > 0);
        Assert.All(Left(settled), sample => Assert.Equal(0, sample));
        Assert.True(Peak(Right(settled)) > 0.9 * CueWave.Peak(100));
        AssertNoClick(output.Frames, 440);
    }

    [Fact]
    public void AHeldToneChangesPitchWithoutAClick()
    {
        var device = new FakeWaveDevice();
        using var mixer = new CueMixer(device, logged.Add);
        mixer.Hold(ToneChannel.Wall, new HeldTone(300, 0, 100), 100);
        mixer.Pump();
        var output = device.Opened.Single();

        mixer.Hold(ToneChannel.Wall, new HeldTone(900, 0, 100), 100);
        output.Finish(CueMixer.Slots);
        mixer.Pump();

        // 20 ms at 300 Hz is 6 cycles, 12 crossings; at 900 Hz, 18 cycles.
        Assert.InRange(Crossings(Left(output.Buffers[1])), 11, 13);
        Assert.InRange(Crossings(Left(output.Buffers[CueMixer.Slots])), 35, 37);
        AssertNoClick(output.Frames, 900);
    }

    [Fact]
    public void AHeldToneFadesInAndStopsWithAFadeOut()
    {
        var device = new FakeWaveDevice();
        using var mixer = new CueMixer(device, logged.Add);
        mixer.Hold(ToneChannel.Guidance, new HeldTone(440, 0, 100), 100);
        mixer.Pump();
        var output = device.Opened.Single();

        mixer.Silence(ToneChannel.Guidance);
        output.Finish(CueMixer.Slots);
        var busy = mixer.Pump();

        // One fading buffer after the stop, then nothing more.
        Assert.True(busy);
        Assert.Equal(CueMixer.Slots + 1, output.Buffers.Count);
        Assert.Equal(0, output.Frames[0]);
        Assert.InRange(Math.Abs((int)output.Frames[^1]), 0, 1);
        output.Finish(CueMixer.Slots);
        Assert.False(mixer.Pump());
        Assert.Equal(CueMixer.Slots + 1, output.Buffers.Count);
    }

    [Fact]
    public void AHeldToneIsScaledByItsVolumeAndTheSetting()
    {
        var device = new FakeWaveDevice();
        using var mixer = new CueMixer(device, logged.Add);
        mixer.Hold(ToneChannel.Guidance, new HeldTone(440, 0, 50), 50);
        mixer.Pump();

        var steady = device.Opened.Single().Buffers[1];
        var expected = CueWave.Peak(50) * 0.25 * Math.Sqrt(0.5);
        Assert.InRange(Peak(Left(steady)), expected * 0.95, expected + 1);
    }

    [Fact]
    public void EveryToneAndCueVoiceSumsIntoASingleOutputStreamWithoutClipping()
    {
        var device = new FakeWaveDevice();
        using var mixer = new CueMixer(device, logged.Add);
        var cue = Rendered(Cue.AllyHit, pan: 0);
        for (var i = 0; i < 10; i++)
        {
            mixer.Play(cue);
        }
        foreach (var channel in Enum.GetValues<ToneChannel>())
        {
            mixer.Hold(channel, new HeldTone(440, 0, 100), 100);
        }
        mixer.Pump();

        var output = Assert.Single(device.Opened);
        Assert.True(Peak(Left(output.Buffers[1])) > CueWave.Peak(100));
        Assert.All(output.Buffers, buffer => Assert.All(buffer, s => Assert.InRange(s, -32766, 32766)));
        Assert.Equal(CueMixer.CueChannels + Enum.GetValues<ToneChannel>().Length, CueMixer.ChannelCount);
    }

    [Fact]
    public void ThreeInPhaseSonarVoicesAtFullVolumeAreLimitedNotClipped()
    {
        // The worst case the review found: three people voices at 330 Hz, centred, full volume, starting in phase,
        // sum to about 3 × 0.8 × 32767 × √½ ≈ 55,600 before the limiter.
        var device = new FakeWaveDevice();
        using var mixer = new CueMixer(device, logged.Add);
        foreach (var channel in new[] { ToneChannel.Sonar, ToneChannel.SonarSecond, ToneChannel.SonarThird })
        {
            mixer.Hold(channel, new HeldTone(330, 0, 100), 100);
        }
        mixer.Pump();

        var output = Assert.Single(device.Opened);
        Assert.True(Peak(Left(output.Buffers[1])) > CueWave.Peak(100));
        Assert.All(output.Buffers, buffer => Assert.All(buffer, s => Assert.InRange(s, -32766, 32766)));
    }

    [Fact]
    public void TheLimiterPassesOneVoiceUnchangedAndSqueezesASumBelowFullScale()
    {
        Assert.Equal(0, CueMixer.Limit(0));
        Assert.Equal(-26000, CueMixer.Limit(-26000));
        Assert.Equal((short)CueWave.Peak(100), CueMixer.Limit((int)CueWave.Peak(100)));
        Assert.InRange(CueMixer.Limit(40000), 30000, 32766);
        Assert.InRange(CueMixer.Limit(-40000), -32766, -30000);
        Assert.Equal(32766, CueMixer.Limit(int.MaxValue / 2));
        Assert.True(CueMixer.Limit(40000) < CueMixer.Limit(50000));
    }

    [Fact]
    public void DisposingClosesEveryStreamAfterResettingIt()
    {
        var device = new FakeWaveDevice();
        var mixer = new CueMixer(device, logged.Add);
        mixer.Play(Rendered(Cue.AllyHit, pan: 0));
        mixer.Hold(ToneChannel.Guidance, new HeldTone(440, 0, 100), 100);
        mixer.Pump();

        mixer.Dispose();

        Assert.All(device.Opened, output =>
        {
            Assert.True(output.Closed);
            Assert.Equal("close", output.Events[^1]);
            Assert.Contains("reset", output.Events);
            Assert.Empty(output.Violations);
        });
    }

    [Fact]
    public void ADeviceThatFailsIsLoggedOnceAndTriedAgainLater()
    {
        var device = new FakeWaveDevice { FailuresLeft = 2 };
        using var mixer = new CueMixer(device, logged.Add);
        var cue = Rendered(Cue.AllyHit, pan: 0);

        mixer.Play(cue);
        Assert.False(mixer.Pump());
        mixer.Play(cue);
        Assert.False(mixer.Pump());
        mixer.Play(cue);
        Assert.True(mixer.Pump());

        Assert.Single(device.Opened);
        Assert.Equal(["sound cue failed to play (no device); later failures are not logged"], logged);
    }

    [Fact]
    public void AHeldSamplePlaysInPlaceOfTheSineAtItsOwnGainAndThenFinishes()
    {
        var device = new FakeWaveDevice();
        using var mixer = new CueMixer(device, logged.Add);
        // Two and a half buffers of a full-scale sample.
        var frames = (CueMixer.FramesPerSlot * 5) / 2;
        var sample = TestWav.Sample([.. Enumerable.Repeat(short.MaxValue, frames)]);

        mixer.Hold(ToneChannel.Sonar, new HeldTone(440, -1, 100, sample), 100, restart: true);
        mixer.Pump();
        var output = device.Opened.Single();

        // Fully left at the sine's peak once the fade-in buffer is past, and three writes: the last one the half left.
        Assert.Equal(3, output.Buffers.Count);
        Assert.All(Left(output.Buffers[1]), s => Assert.InRange(s, CueWave.Peak(100) - 1, CueWave.Peak(100) + 1));
        Assert.All(Right(output.Buffers[1]), s => Assert.Equal(0, s));
        Assert.Equal(CueMixer.FramesPerSlot, output.Buffers[2].Length);

        // Played through, the same hold doesn't start it again; a new hold does.
        output.Finish(CueMixer.Slots);
        Assert.False(mixer.Pump());
        mixer.Hold(ToneChannel.Sonar, new HeldTone(440, -1, 100, sample), 100);
        Assert.False(mixer.Pump());
        mixer.Hold(ToneChannel.Sonar, new HeldTone(440, -1, 100, sample), 100, restart: true);
        Assert.True(mixer.Pump());
        Assert.Equal(6, output.Buffers.Count);
    }

    [Fact]
    public void ALoopingSampleGoesRoundWithoutRestartingWhileTheSameSoundIsHeld()
    {
        var device = new FakeWaveDevice();
        using var mixer = new CueMixer(device, logged.Add);
        // A ramp a third of a buffer long, so a loop's seam lands inside each buffer.
        var length = CueMixer.FramesPerSlot / 3;
        var sample = TestWav.Sample([.. Enumerable.Range(1, length).Select(i => (short)(i * 100))]);
        var tone = new HeldTone(0, 0, 100, sample, Loops: true);

        mixer.Hold(ToneChannel.Wall, tone, 100, restart: true);
        mixer.Pump();
        mixer.Hold(ToneChannel.Wall, tone, 100, restart: true);
        var output = device.Opened.Single();
        output.Finish(CueMixer.Slots);
        mixer.Pump();

        // The ramp repeats at its own length across every buffer, the second hold included.
        var left = Left(output.Frames);
        Assert.True(left.Length > 4 * length);
        for (var i = CueMixer.FramesPerSlot; i + length < left.Length; i++)
        {
            Assert.Equal(left[i], left[i + length]);
        }
    }

    [Fact]
    public void ASilencedSampleFadesOutAndASineTakesItsChannelBack()
    {
        var device = new FakeWaveDevice();
        using var mixer = new CueMixer(device, logged.Add);
        var sample = TestWav.Sample(TestWav.Sine(CueWave.SampleRate));
        mixer.Hold(ToneChannel.Route, new HeldTone(0, 0, 100, sample, Loops: true), 100, restart: true);
        mixer.Pump();
        var output = device.Opened.Single();

        mixer.Silence(ToneChannel.Route);
        output.Finish(CueMixer.Slots);
        Assert.True(mixer.Pump());
        Assert.InRange(Math.Abs((int)output.Frames[^1]), 0, 1);
        output.Finish(CueMixer.Slots);
        Assert.False(mixer.Pump());

        mixer.Hold(ToneChannel.Route, new HeldTone(440, 0, 100), 100);
        Assert.True(mixer.Pump());
        Assert.InRange(Crossings(Left(output.Buffers[^1])), 15, 25);
    }

    [Fact]
    public void AMuffledSoundLosesItsHighBandInBothEarsAndGlidesBackOpen()
    {
        // #903: a looping 8 kHz sound held behind comes through the muffle at under a fifth, the same in both ears.
        var device = new FakeWaveDevice();
        using var mixer = new CueMixer(device, logged.Add);
        var sample = TestWav.Sample(TestWav.Sine(CueMixer.FramesPerSlot * 4, 8000, short.MaxValue));
        var muffled = new HeldTone(440, 0, 100, sample, Loops: true, Muffled: true);

        mixer.Hold(ToneChannel.WallBehind, muffled, 100, restart: true);
        mixer.Pump();
        var output = device.Opened.Single();
        var open = CueWave.Peak(100) * Math.Sqrt(0.5);

        Assert.InRange(Peak(Left(output.Buffers[2])), open * 0.1, open * 0.2);
        Assert.All(Left(output.Buffers[2]).Zip(Right(output.Buffers[2])), ears => Assert.InRange(ears.First - ears.Second, -1, 1));

        // Held again unmuffled, it glides open over one buffer and is whole after it.
        output.Finish(CueMixer.Slots);
        mixer.Hold(ToneChannel.WallBehind, muffled with { Muffled = false }, 100);
        mixer.Pump();
        Assert.InRange(Peak(Left(output.Buffers[^1])), open - 2, open + 2);
    }

    [Fact]
    public void ABroadbandHeldToneIsNotAPlainSineAndStaysWithinItsPeak()
    {
        var broadbandDevice = new FakeWaveDevice();
        var sineDevice = new FakeWaveDevice();
        using var broadbandMixer = new CueMixer(broadbandDevice, logged.Add);
        using var sineMixer = new CueMixer(sineDevice, logged.Add);
        broadbandMixer.Hold(ToneChannel.Sonar, new HeldTone(659, 0, 100, Broadband: true), 100);
        sineMixer.Hold(ToneChannel.Route, new HeldTone(659, 0, 100), 100);
        broadbandMixer.Pump();
        sineMixer.Pump();

        var broadband = Left(broadbandDevice.Opened.Single().Buffers[1]);
        var sine = Left(sineDevice.Opened.Single().Buffers[1]);
        var open = CueWave.Peak(100) * Math.Sqrt(0.5);
        Assert.NotEqual(sine, broadband);
        Assert.All(broadband, s => Assert.InRange(s, -open - 1, open + 1));
        // A sawtooth crosses zero once a cycle as a sine does, but its steepest step is many times the sine's.
        Assert.True(MaxStep(broadband) > 4 * MaxStep(sine));
    }

    [Fact]
    public void HeadShadowInTheMixerKeepsTheFarEarAudibleDelayedAndLowPassed()
    {
        // #1035: hard-left broadband tone with HeadShadow=true keeps the right ear audible, delayed and duller.
        var device = new FakeWaveDevice();
        using var mixer = new CueMixer(device, logged.Add);
        mixer.Hold(ToneChannel.Sonar, new HeldTone(500, -1, 100, Broadband: true, HeadShadow: true), 100);
        mixer.Pump();

        var steady = device.Opened.Single().Buffers[2];
        var left = Left(steady);
        var right = Right(steady);
        Assert.True(Peak(left) > CueWave.Peak(100) * 0.9);
        Assert.InRange(Peak(right), CueWave.Peak(100) * 0.12, CueWave.Peak(100) * 0.30);
        // Low-passed far ear has a much smaller sample-to-sample step than the unfiltered broadband near ear.
        Assert.True(MaxStep(right) < MaxStep(left) / 4);
    }

    [Fact]
    public void SamplePitchMultiplierShiftsPlaybackFrequency()
    {
        // #928 (height in sonar): Pitch > 1 plays faster/higher, Pitch < 1 slower/lower.
        var sample = TestWav.Sample(TestWav.Sine(CueWave.SampleRate, 400, short.MaxValue));
        var highDevice = new FakeWaveDevice();
        var lowDevice = new FakeWaveDevice();
        using var highMixer = new CueMixer(highDevice, logged.Add);
        using var lowMixer = new CueMixer(lowDevice, logged.Add);
        highMixer.Hold(ToneChannel.Sonar, new HeldTone(400, 0, 100, sample, Loops: true, Pitch: 1.25), 100, restart: true);
        lowMixer.Hold(ToneChannel.Sonar, new HeldTone(400, 0, 100, sample, Loops: true, Pitch: 0.8), 100, restart: true);
        highMixer.Pump();
        lowMixer.Pump();

        var highCrossings = Crossings(Left(highDevice.Opened.Single().Buffers[1]));
        var lowCrossings = Crossings(Left(lowDevice.Opened.Single().Buffers[1]));
        Assert.True(highCrossings > lowCrossings + 5);
    }

    private static int MaxStep(short[] samples) =>
        Enumerable.Range(1, samples.Length - 1).Max(i => Math.Abs(samples[i] - samples[i - 1]));

    private static short[] Rendered(Cue cue, double pan) =>
        CueWave.Stereo(CueWave.Samples(CueCatalogue.For(cue), 100), pan);

    private static short[] Left(short[] frames) => [.. frames.Where((_, i) => i % 2 == 0)];

    private static short[] Right(short[] frames) => [.. frames.Where((_, i) => i % 2 == 1)];

    private static double Peak(short[] samples) => samples.Max(sample => Math.Abs((int)sample));

    private static int Crossings(short[] samples) =>
        Enumerable.Range(1, samples.Length - 1).Count(i => Math.Sign(samples[i - 1]) != Math.Sign(samples[i]) &&
            samples[i] != 0);

    // A click is a jump between neighbouring samples larger than the steepest sine at this pitch can make.
    private static void AssertNoClick(short[] frames, double maxHertz)
    {
        var limit = (CueWave.Peak(100) * 2 * Math.PI * maxHertz / CueWave.SampleRate) + 2;
        foreach (var ear in new[] { Left(frames), Right(frames) })
        {
            for (var i = 1; i < ear.Length; i++)
            {
                Assert.True(Math.Abs(ear[i] - ear[i - 1]) <= limit, $"a jump of {ear[i] - ear[i - 1]} at sample {i}");
            }
        }
    }
}
