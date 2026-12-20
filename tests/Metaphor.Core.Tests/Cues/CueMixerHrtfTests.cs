using System.Diagnostics;
using Metaphor.Core.Cues;
using Xunit.Abstractions;

namespace Metaphor.Core.Tests.Cues;

/// <summary>Held tones through the HRTF in the mixer (#834, ADR 0032): which tones take it, the interaural delay's
/// side, a smooth crossfade as the source moves, the straight-ahead level matching the stereo pan, the switch between
/// the two paths, and the cost per voice.</summary>
[Trait("Category", "Unit")]
public sealed class CueMixerHrtfTests(ITestOutputHelper output)
{
    private static readonly HrtfSet Shipped = HrtfSet.LoadShipped();
    private const double MakeupDecibels = 2; // StereoStage.HrtfMakeupDecibels, internal to Core
    private readonly List<string> logged = [];

    [Theory]
    [InlineData(ToneChannel.ScanPulse)]
    [InlineData(ToneChannel.ScanPulseSecond)]
    public void TheScanPulsesPingsGoThroughTheHrtfAsTheSonarsDo(ToneChannel channel)
    {
        // #2287: the scan pings with the sonar's sounds, so it is placed as the sonar is.
        Assert.True(CueMixer.Spatialised(channel));
    }

    [Fact]
    public void AnHrtfToneOnAPannedChannelOrWithoutHrtfIsPannedExactlyAsBefore()
    {
        var left = new HeldTone(1000, 0, 100, Broadband: true, Hrtf: true, Bearing: Math.PI / 2);
        var panned = Render(ToneChannel.Guidance, left with { Hrtf = false }, 6);

        // The walls stay panned (2026-12-04: continuous field sounds first).
        Assert.Equal(panned, Render(ToneChannel.Wall, left, 6));

        // On the beacon's channel the same tone, panned centre, is placed to the left by the HRTF.
        var spatial = Render(ToneChannel.Guidance, left, 6);
        Assert.NotEqual(panned, spatial);
        Assert.True(Rms(Left(Slot(spatial, 3))) > 2 * Rms(Right(Slot(spatial, 3))));
        Assert.Empty(logged);
    }

    [Fact]
    public void ANewSpatialVoiceIsHrtfFromItsFirstSlotWithNoPanInIt()
    {
        // Nothing sounds before it, so there is nothing to crossfade from: the pan never reaches the output.
        var tone = new HeldTone(1000, 0, 100, Broadband: true, Hrtf: true, Bearing: Math.PI / 2);
        Assert.Equal(Render(ToneChannel.Route, tone), Render(ToneChannel.Route, tone with { Pan = 1 }));
    }

    [Fact]
    public void SwitchingTheHrtfOnMidToneCrossfadesIntoItWithoutAStep()
    {
        // Panned left, then through the HRTF from the right (a negative bearing).
        var tone = new HeldTone(440, -0.5, 100, Bearing: -0.5);
        using var rig = new Rig(logged);
        rig.Hold(ToneChannel.Sonar, tone);
        rig.Start();
        rig.Hold(ToneChannel.Sonar, tone with { Hrtf = true });
        rig.Step();
        rig.Step();
        rig.Step();

        Assert.InRange(StepInto(rig.Frames, 4), 0,
            (1.15 * Math.Max(StepInto(rig.Frames, 3), StepInto(rig.Frames, 6))) + 2);
        // After the crossfade the pan no longer matters: only the HRTF is heard.
        Assert.True(Rms(Right(Slot(rig.Frames, 6))) > Rms(Left(Slot(rig.Frames, 6))));
    }

    [Fact]
    public void ASilencedSpatialVoiceFadesOutAndGoesIdle()
    {
        using var rig = new Rig(logged);
        rig.Hold(ToneChannel.Guidance, new HeldTone(440, 0, 100, Hrtf: true, Bearing: 1));
        rig.Start();
        rig.Silence(ToneChannel.Guidance);
        rig.Step();
        rig.Step();

        // It fades over one slot; the next plays out the filter's tail and the later ear's delay without a cut, and
        // ends in silence. Then the voice is idle.
        var steady = StepInto(rig.Frames, 3);
        Assert.InRange(StepInto(rig.Frames, 4), 0, (1.15 * steady) + 2);
        Assert.InRange(StepInto(rig.Frames, 5), 0, (1.15 * steady) + 2);
        var tail = Slot(rig.Frames, 5);
        Assert.InRange(Math.Max(MaxAbs(Left(tail).TakeLast(400)), MaxAbs(Right(tail).TakeLast(400))), 0, 1);
        Assert.False(rig.Busy());
    }

    [Fact]
    public void TheFarEarLagsByTheInterauralDelayOnTheSourcesSide()
    {
        // A 100 Hz broadband tone repeats every 441 samples, so the lag search over ±40 sees one peak.
        foreach (var (bearing, sign) in new[] { (Math.PI / 2, 1), (-Math.PI / 2, -1) })
        {
            var tone = new HeldTone(100, 0, 100, Broadband: true, Hrtf: true, Bearing: bearing);
            var steady = Slots(Render(ToneChannel.Sonar, tone, 6), 2, 6);
            var lag = BestLag(Left(steady), Right(steady), 40);
            // Positive: the right ear lags. The set's delay at the side is about 29 samples.
            Assert.InRange(lag * sign, 15, 40);
        }
    }

    [Fact]
    public void AMovingSourceCrossfadesItsFiltersWithoutAStep()
    {
        using var rig = new Rig(logged);
        var tone = new HeldTone(440, 0, 100, Hrtf: true);
        rig.Hold(ToneChannel.Guidance, tone with { Bearing = Math.PI / 2 });
        rig.Start();
        // Jump from one side to the other and back: the worst a 20 ms update can ask of the crossfade.
        rig.Hold(ToneChannel.Guidance, tone with { Bearing = -Math.PI / 2 });
        rig.Step();
        rig.Step();
        rig.Hold(ToneChannel.Guidance, tone with { Bearing = Math.PI / 2 });
        rig.Step();
        rig.Step();
        var frames = rig.Frames;

        var steady = Math.Max(Math.Max(StepInto(frames, 2), StepInto(frames, 3)),
            Math.Max(StepInto(frames, 5), StepInto(frames, 7)));
        // A crossfade only blends two smooth waves while the delay glides by under 60 samples over 882: within 15% of
        // the steepest steady step. Switching filters at once jumps by up to the whole wave.
        Assert.InRange(StepInto(frames, 4), 0, (1.15 * steady) + 2);
        Assert.InRange(StepInto(frames, 6), 0, (1.15 * steady) + 2);
    }

    [Fact]
    public void StraightAheadTheHrtfMatchesTheStereoLevel()
    {
        // The filters are energy-matched to the pan; the fixed +2 dB makeup gain (2026-12-04, #834) is taken off here.
        // Broadband tones over the held tones' range: each pitch keeps the head's own colouring, a dB or two either
        // way, but on average the HRTF is as loud as the pan. (Below about 200 Hz the 128-tap set rolls off.)
        var levels = new List<double>();
        foreach (var hertz in new[] { 220.0, 330, 440, 660, 880, 1320, 1760, 2640, 3520 })
        {
            var tone = new HeldTone(hertz, 0, 100, Broadband: true);
            var stereo = Slots(Render(ToneChannel.Sonar, tone, 8), 2, 8);
            var spatial = Slots(Render(ToneChannel.Sonar, tone with { Hrtf = true }, 8), 2, 8);
            foreach (var ear in new Func<short[], short[]>[] { Left, Right })
            {
                var decibels = 20 * Math.Log10(Rms(ear(spatial)) / Rms(ear(stereo))) - MakeupDecibels;
                output.WriteLine($"{hertz} Hz broadband: HRTF {decibels:+0.00;-0.00} dB against the pan, makeup off");
                levels.Add(decibels);
            }
        }
        Assert.All(levels, decibels => Assert.InRange(decibels, -2, 2));
        Assert.InRange(levels.Average(), -0.5, 0.5);
    }

    [Fact]
    public void TheHrtfPlaysTwoDecibelsLouderStraightAheadAndTheStereoLevelIsUnchanged()
    {
        // #834, 2026-12-04: a fixed +2 dB makeup gain on the HRTF path only. The same RMS harness as above, the
        // levels averaged over the pitches so the head's own colouring cancels, against the pan's known level.
        var hrtfDb = new List<double>();
        foreach (var hertz in new[] { 220.0, 330, 440, 660, 880, 1320, 1760, 2640, 3520 })
        {
            var tone = new HeldTone(hertz, 0, 100, Broadband: true);
            var stereo = Slots(Render(ToneChannel.Sonar, tone, 8), 2, 8);
            var spatial = Slots(Render(ToneChannel.Sonar, tone with { Hrtf = true }, 8), 2, 8);
            hrtfDb.Add(20 * Math.Log10(Rms(spatial) / Rms(stereo)));
        }
        Assert.InRange(hrtfDb.Average(), 2 - 0.3, 2 + 0.3);

        // The stereo path: a sine at volume 100 has the peak CueWave.Peak, times the centre gain, per ear.
        var sine = Slots(Render(ToneChannel.Sonar, new HeldTone(440, 0, 100), 8), 2, 8);
        var expected = CueWave.Peak(100) * CueWave.PanGains(0).Left / Math.Sqrt(2);
        Assert.InRange(Rms(Left(sine)) / expected, 0.99, 1.01);
        Assert.InRange(Rms(Right(sine)) / expected, 0.99, 1.01);
    }

    [Fact]
    public void TheLoudestDefaultCueThroughTheHrtfNeverClipsAnyDirection()
    {
        // The default cues peak at volume 95 (route pings); a broadband tone there, at every azimuth and elevation of
        // the level grid, stays under full scale before the limiter, so the stage's own clamp never flattens a peak.
        var peak = 0;
        foreach (var azimuth in new[] { 0, 30, 60, 90, 120, 150, 180, 210, 240, 270, 300, 330 })
        {
            foreach (var elevation in new[] { -40, -20, 0, 20, 40 })
            {
                var tone = new HeldTone(1000, 0, 95, Broadband: true, Hrtf: true,
                    Bearing: -azimuth * Math.PI / 180, Elevation: elevation * Math.PI / 180);
                var frames = Slots(Render(ToneChannel.Route, tone, 8), 2, 8);
                peak = Math.Max(peak, frames.Max(s => Math.Abs((int)s)));
            }
        }
        output.WriteLine($"loudest sample {peak} of {short.MaxValue}");
        // A hard clamp at full scale would reach 32766 after the mixer's limiter; the soft limit stays well under.
        Assert.True(peak < 32500, $"peak {peak}");
    }

    [Fact]
    public void AGuidancePulseStraightAheadIsWithinADecibelOfTheStereoLevel()
    {
        // #1484: by ear the beacon sounded quieter with 3D audio on. A whole 80 ms pulse of the beacon's own pure tone
        // (440 Hz behind to 880 Hz ahead, volume 80), glide in and filter tail included, in each ear, at azimuth 0.
        // The pitches and volume mirror Beacon.AheadHertz, BehindHertz and Volume, which Core's tests can't reference.
        foreach (var hertz in new[] { 440.0, 550, 660, 770, 880 })
        {
            var tone = new HeldTone(hertz, 0, 80);
            var stereo = Pulse(tone);
            var spatial = Pulse(tone with { Hrtf = true });
            foreach (var ear in new Func<short[], short[]>[] { Left, Right })
            {
                var decibels = 20 * Math.Log10(Energy(ear(spatial)) / Energy(ear(stereo))) - MakeupDecibels;
                output.WriteLine($"{hertz} Hz pulse: HRTF {decibels:+0.00;-0.00} dB against the pan, makeup off");
                Assert.InRange(decibels, -1, 1);
            }
        }
    }

    // One pulse: held for the four slots Start fills (80 ms), then silenced and played out.
    private short[] Pulse(HeldTone tone)
    {
        using var rig = new Rig(logged);
        rig.Hold(ToneChannel.Guidance, tone);
        rig.Start();
        rig.Silence(ToneChannel.Guidance);
        for (var i = 0; i < 6; i++)
        {
            rig.Step();
        }
        return rig.Frames;
    }

    private static double Energy(short[] samples) => Math.Sqrt(samples.Sum(s => (double)s * s));

    [Fact]
    public void SwitchingTheHrtfOffCrossfadesBackToThePannedToneExactly()
    {
        var tone = new HeldTone(440, -0.5, 100, Hrtf: true, Bearing: 0.5);
        using var stereo = new Rig(logged);
        using var switching = new Rig(logged);
        stereo.Hold(ToneChannel.Route, tone with { Hrtf = false });
        switching.Hold(ToneChannel.Route, tone);
        stereo.Start();
        switching.Start();
        Assert.NotEqual(Slot(stereo.Frames, 3), Slot(switching.Frames, 3));

        stereo.Hold(ToneChannel.Route, tone with { Hrtf = false });
        switching.Hold(ToneChannel.Route, tone with { Hrtf = false });
        for (var i = 0; i < 3; i++)
        {
            stereo.Step();
            switching.Step();
        }

        // One slot crossfades without a step; from the next the output is the panned tone, sample for sample.
        Assert.NotEqual(Slot(stereo.Frames, 4), Slot(switching.Frames, 4));
        Assert.InRange(StepInto(switching.Frames, 4), 0,
            (1.15 * Math.Max(StepInto(switching.Frames, 3), StepInto(switching.Frames, 5))) + 2);
        Assert.Equal(Slot(stereo.Frames, 5), Slot(switching.Frames, 5));
        Assert.Equal(Slot(stereo.Frames, 6), Slot(switching.Frames, 6));
    }

    [Fact]
    public void AnHrtfSetThatFailsToLoadIsLoggedOnceAndTheToneStaysPanned()
    {
        var tone = new HeldTone(440, 0.5, 100, Hrtf: true, Bearing: 1);
        using var rig = new Rig(logged, () => throw new InvalidDataException("damaged"));
        rig.Hold(ToneChannel.Sonar, tone);
        rig.Start();
        rig.Hold(ToneChannel.Sonar, tone);
        rig.Step();
        rig.Step();

        Assert.Equal(Render(ToneChannel.Sonar, tone with { Hrtf = false }, 6), rig.Frames);
        Assert.Single(logged);
        Assert.Contains("damaged", logged[0], StringComparison.Ordinal);
    }

    [Fact]
    public void AMovingVoiceAddsNoPerSampleAllocationToASlot()
    {
        // The worst case: the direction changes every slot, so every slot convolves twice. The same tone panned is the
        // baseline, so the difference is what the HRTF adds. A deterministic stand-in for a cost bound (#1490): an
        // allocation per sample (882 a slot) would add kilobytes; the slack covers a per-slot buffer at most.
        var spatial = Measure(new HeldTone(1000, 0, 100, Hrtf: true), logged);
        var panned = Measure(new HeldTone(1000, 0, 100), logged);
        var added = Math.Max(0, spatial.BytesPerSlot - panned.BytesPerSlot);
        output.WriteLine($"one moving voice: {spatial.MillisecondsPerSlot:F3} ms per 20 ms slot, {added} bytes a slot " +
            "allocated by the HRTF");
        Assert.InRange(added, 0, 512);
    }

    internal static (double MillisecondsPerSlot, long BytesPerSlot) Measure(HeldTone tone, List<string> logged)
    {
        using var rig = new Rig(logged);
        rig.Hold(ToneChannel.Sonar, tone);
        rig.Start();
        // Warm up so first-use allocations (the HRTF load, JIT) are outside the measurement.
        for (var i = 0; i < 20; i++)
        {
            rig.Hold(ToneChannel.Sonar, tone with { Bearing = i * 0.05 });
            rig.Step();
        }
        const int slots = 500;
        var bytes = GC.GetAllocatedBytesForCurrentThread();
        var timer = Stopwatch.StartNew();
        for (var i = 0; i < slots; i++)
        {
            rig.Hold(ToneChannel.Sonar, tone with { Bearing = i * 0.05 });
            rig.Step();
        }
        timer.Stop();
        bytes = GC.GetAllocatedBytesForCurrentThread() - bytes;
        return (timer.Elapsed.TotalMilliseconds / slots, bytes / slots);
    }

    private static int MaxAbs(IEnumerable<short> samples) => samples.Max(s => Math.Abs((int)s));

    private short[] Render(ToneChannel channel, HeldTone tone, int slots = 6)
    {
        using var rig = new Rig(logged);
        rig.Hold(channel, tone);
        rig.Start();
        for (var i = CueMixer.Slots; i < slots; i++)
        {
            rig.Step();
        }
        return rig.Frames;
    }

    private static short[] Slot(short[] frames, int index) => Slots(frames, index, index + 1);

    private static short[] Slots(short[] frames, int from, int to) =>
        frames.AsSpan(from * CueMixer.FramesPerSlot * 2, (to - from) * CueMixer.FramesPerSlot * 2).ToArray();

    // The largest jump between neighbouring samples in either ear, from the last frame before the slot to its end.
    private static int StepInto(short[] frames, int slot)
    {
        var from = (slot * CueMixer.FramesPerSlot) - 1;
        var span = frames.AsSpan(from * 2, (CueMixer.FramesPerSlot + 1) * 2).ToArray();
        return Math.Max(MaxStep(Left(span)), MaxStep(Right(span)));
    }

    private static short[] Left(short[] frames) => [.. frames.Where((_, i) => i % 2 == 0)];

    private static short[] Right(short[] frames) => [.. frames.Where((_, i) => i % 2 == 1)];

    private static double Rms(short[] samples) => Math.Sqrt(samples.Average(s => (double)s * s));

    private static int MaxStep(short[] samples) =>
        Enumerable.Range(1, samples.Length - 1).Max(i => Math.Abs(samples[i] - samples[i - 1]));

    // The lag, in samples, by which right trails left: the shift of right that best matches left.
    private static int BestLag(short[] left, short[] right, int maxLag) =>
        Enumerable.Range(-maxLag, (2 * maxLag) + 1).MaxBy(lag =>
            Enumerable.Range(maxLag, left.Length - (2 * maxLag)).Sum(n => (double)left[n] * right[n + lag]));

    // A mixer on a device whose slots play only when told: Start fills all four, each Step plays one and fills it.
    private sealed class Rig : IDisposable
    {
        private readonly FakeWaveDevice device = new();
        private readonly CueMixer mixer;

        public Rig(List<string> logged, Func<HrtfSet>? hrtf = null) =>
            mixer = new CueMixer(device, logged.Add, hrtf ?? (() => Shipped));

        public short[] Frames => device.Opened.Single().Frames;

        public void Hold(ToneChannel channel, HeldTone tone) => mixer.Hold(channel, tone, 100);

        public void Silence(ToneChannel channel) => mixer.Silence(channel);

        public void Start() => mixer.Pump();

        public void Step()
        {
            device.Opened.Single().Finish(1);
            mixer.Pump();
        }

        // Plays out everything queued twice over: false once no voice has sound to come and nothing is playing.
        public bool Busy()
        {
            device.Opened.Single().Finish(CueMixer.Slots);
            mixer.Pump();
            device.Opened.Single().Finish(CueMixer.Slots);
            return mixer.Pump();
        }

        public void Dispose() => mixer.Dispose();
    }
}
