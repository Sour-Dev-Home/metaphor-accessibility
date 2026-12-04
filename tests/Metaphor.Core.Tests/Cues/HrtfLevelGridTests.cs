using System.Globalization;
using System.Numerics;
using Metaphor.Core.Cues;
using Xunit.Abstractions;

namespace Metaphor.Core.Tests.Cues;

/// <summary>The research harness behind docs/findings/hrtf-level-by-direction.md (#834): each spatial cue's own tone,
/// through the real mixer, with the HRTF against the stereo pan over a grid of directions. Category Research runs
/// only on request (<c>dotnet test tests/Metaphor.Core.Tests --filter Category=Research</c>), and prints its tables;
/// it asserts only that every cell rendered.</summary>
[Trait("Category", "Research")]
public sealed class HrtfLevelGridTests(ITestOutputHelper output)
{
    private static readonly HrtfSet Shipped = HrtfSet.LoadShipped();
    private static readonly int[] Azimuths = [0, 30, 60, 90, 120, 150, 180, 210, 240, 270, 300, 330];
    private static readonly int[] Elevations = [-40, -20, 0, 20, 40];
    private const int RenderSlots = 40;

    [Fact]
    public void EachCueAcrossTheGrid()
    {
        var sounds = Path.Combine(RepositoryRoot(), "data", "sounds");
        CueSample Sample(string file) => CueSample.Parse(file, File.ReadAllBytes(Path.Combine(sounds, file)), out _)
            ?? throw new InvalidDataException(file);
        // Each cue as the field builds it, mirroring Beacon, SonarMix, RoutePings and SightZoneWarning (which Core's
        // tests can't reference): the channel, the tone at a bearing in radians, and its volume. The samples are the
        // defaults: sonar set 3 (NavSamples.SoundSet, "-c"), route pings set A, the sight zone's swell. The sight zone
        // never passes an elevation, so in game only its elevation 0 row plays.
        var cues = new (string Name, ToneChannel Channel, Func<double, HeldTone> Tone)[]
        {
            ("beacon", ToneChannel.Guidance, b => new HeldTone(440 + (440 * (1 + Math.Cos(b)) / 2), 0, 80)),
            ("sonar-people", ToneChannel.Sonar, _ => new HeldTone(330, 0, 85, Sample("sonar-people-c.wav"), true, Broadband: true)),
            ("sonar-objects", ToneChannel.Sonar, _ => new HeldTone(988, 0, 85, Sample("sonar-objects-c.wav"), true, Broadband: true)),
            ("sonar-exits", ToneChannel.Sonar, _ => new HeldTone(165, 0, 85, Sample("sonar-exits-c.wav"), true, Broadband: true)),
            ("route-straight", ToneChannel.Route, _ => new HeldTone(440, 0, 95, Sample("route-straight.wav"), Broadband: true)),
            ("route-around", ToneChannel.Route, _ => new HeldTone(440, 0, 95, Sample("route-around.wav"), Broadband: true)),
            ("sight-zone-swell", ToneChannel.SightZone, _ => new HeldTone(330, 0, 70, Sample("sight-zone-swell.wav"), true, Broadband: true)),
        };
        var cells = 0;
        foreach (var (name, channel, make) in cues)
        {
            output.WriteLine($"{name}: HRTF energy, both ears summed, against the stereo pan, dB (rows elevation, columns azimuth clockwise)");
            output.WriteLine("el\\az " + string.Join(' ', Azimuths.Select(a => a.ToString(CultureInfo.InvariantCulture).PadLeft(6))));
            var all = new List<double>();
            foreach (var elevation in Elevations.Reverse())
            {
                var row = new List<double>();
                foreach (var azimuth in Azimuths)
                {
                    var bearing = -azimuth * Math.PI / 180;
                    var tone = make(bearing);
                    var stereo = Energy(Render(channel, tone));
                    var spatial = Energy(Render(channel, tone with { Hrtf = true, Bearing = bearing, Elevation = elevation * Math.PI / 180 }));
                    row.Add(10 * Math.Log10(spatial / stereo));
                    cells++;
                }
                all.AddRange(row);
                output.WriteLine($"{elevation,5} " + string.Join(' ', row.Select(d => d.ToString("+0.0;-0.0;0.0", CultureInfo.InvariantCulture).PadLeft(6))));
            }
            output.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"{name}: min {all.Min():+0.0;-0.0;0.0} max {all.Max():+0.0;-0.0;0.0} mean(dB) {all.Average():+0.0;-0.0;0.0} power-mean {10 * Math.Log10(all.Average(d => Math.Pow(10, d / 10))):+0.0;-0.0;0.0}"));
            output.WriteLine("");
        }
        Assert.Equal(cues.Length * Azimuths.Length * Elevations.Length, cells);
    }

    [Fact]
    public void TheFiltersOwnGainByDirectionAndFrequency()
    {
        // The shipped filters alone, both ears' power summed and halved (so straight ahead is 0 dB like the pan's
        // two 0.707 ears), at single frequencies, plus the mean over every measured direction (the diffuse-field
        // average the EQ flattened).
        var left = new float[HrtfSet.Taps];
        var right = new float[HrtfSet.Taps];
        foreach (var hertz in new[] { 165.0, 330, 440, 660, 880, 988, 2000, 4000 })
        {
            var all = new List<double>();
            var row = new List<string>();
            for (var el = -40; el <= 90; el += 10)
            {
                for (var az = 0; az < 360; az += 5)
                {
                    Shipped.Filter(-az * Math.PI / 180, el * Math.PI / 180, left, right);
                    all.Add((Power(left, hertz) + Power(right, hertz)) / 2);
                }
            }
            foreach (var (el, az) in new[] { (0, 0), (0, 90), (0, 180), (-40, 0), (40, 0), (-40, 180), (40, 180) })
            {
                Shipped.Filter(-az * Math.PI / 180, el * Math.PI / 180, left, right);
                row.Add(string.Create(CultureInfo.InvariantCulture,
                    $"({el},{az}) {10 * Math.Log10((Power(left, hertz) + Power(right, hertz)) / 2):+0.0;-0.0;0.0}"));
            }
            output.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"{hertz} Hz: grid mean {10 * Math.Log10(all.Average()):+0.0;-0.0;0.0} dB; ") + string.Join("; ", row));
        }
        Assert.True(true);
    }

    [Fact]
    public void BlendingBetweenMeasuredDirectionsLosesLevel()
    {
        // Bilinear blending of two minimum-phase filters, against the energy-mean of the two: the loss is the
        // interpolation's own, not the data's.
        var left = new float[HrtfSet.Taps];
        var right = new float[HrtfSet.Taps];
        foreach (var hertz in new[] { 440.0, 880, 2000, 4000 })
        {
            var losses = new List<double>();
            for (var el = -40; el < 90; el += 10)
            {
                Shipped.Filter(0, el * Math.PI / 180, left, right);
                var lower = Power(left, hertz) + Power(right, hertz);
                Shipped.Filter(0, (el + 10) * Math.PI / 180, left, right);
                var upper = Power(left, hertz) + Power(right, hertz);
                Shipped.Filter(0, (el + 5) * Math.PI / 180, left, right);
                var mid = Power(left, hertz) + Power(right, hertz);
                losses.Add(10 * Math.Log10(mid / ((lower + upper) / 2)));
            }
            output.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"{hertz} Hz, azimuth 0, halfway between rings: worst {losses.Min():+0.0;-0.0;0.0} dB, mean {losses.Average():+0.0;-0.0;0.0} dB"));
        }
        Assert.True(true);
    }

    [Fact]
    public void TheLouderEarAndAMovingSource()
    {
        // The louder ear alone, HRTF against the field's default pan (CameraFrame.Pan is -sin(bearing)), at elevation 0.
        foreach (var hertz in new[] { 440.0, 880 })
        {
            var row = new List<string>();
            foreach (var azimuth in Azimuths)
            {
                var bearing = -azimuth * Math.PI / 180;
                var tone = new HeldTone(hertz, -Math.Sin(bearing), 80);
                var stereo = Render(ToneChannel.Guidance, tone);
                var spatial = Render(ToneChannel.Guidance, tone with { Hrtf = true, Bearing = bearing });
                row.Add((10 * Math.Log10(LouderEar(spatial) / LouderEar(stereo))).ToString("+0.0;-0.0;0.0", CultureInfo.InvariantCulture));
            }
            output.WriteLine($"{hertz} Hz louder ear, elevation 0, azimuth 0 to 330: " + string.Join(' ', row));
        }
        // A source turning round the head, held anew every slot, against the same source held still at each angle.
        foreach (var degreesPerSlot in new[] { 2.0, 9.0 })
        {
            var tone = new HeldTone(660, 0, 80, Hrtf: true);
            var moving = Energy(RenderMoving(tone, degreesPerSlot));
            var still = Energy(Render(ToneChannel.Guidance, tone with { Hrtf = false }));
            output.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"660 Hz turning {degreesPerSlot} degrees a slot: HRTF {10 * Math.Log10(moving / still):+0.0;-0.0;0.0} dB against the pan"));
        }
        Assert.True(true);
    }

    private static double LouderEar(short[] frames)
    {
        double left = 0, right = 0;
        for (var i = 0; i + 1 < frames.Length; i += 2)
        {
            left += (double)frames[i] * frames[i];
            right += (double)frames[i + 1] * frames[i + 1];
        }
        return Math.Max(left, right);
    }

    private static short[] RenderMoving(HeldTone tone, double degreesPerSlot)
    {
        var device = new FakeWaveDevice();
        using (var mixer = new CueMixer(device, _ => { }, () => Shipped))
        {
            mixer.Hold(ToneChannel.Guidance, tone, 100);
            mixer.Pump();
            for (var i = CueMixer.Slots; i < RenderSlots; i++)
            {
                mixer.Hold(ToneChannel.Guidance, tone with { Bearing = -i * degreesPerSlot * Math.PI / 180 }, 100);
                device.Opened[0].Finish(1);
                mixer.Pump();
            }
        }
        return device.Opened[0].Frames.AsSpan(2 * CueMixer.FramesPerSlot * 2).ToArray();
    }

    private static double Power(float[] taps, double hertz)
    {
        var sum = Complex.Zero;
        for (var k = 0; k < taps.Length; k++)
        {
            sum += taps[k] * Complex.FromPolarCoordinates(1, -2 * Math.PI * hertz * k / CueWave.SampleRate);
        }
        return sum.Magnitude * sum.Magnitude;
    }

    private static double Energy(short[] frames) => frames.Sum(s => (double)s * s);

    private static short[] Render(ToneChannel channel, HeldTone tone)
    {
        var device = new FakeWaveDevice();
        using (var mixer = new CueMixer(device, _ => { }, () => Shipped))
        {
            // A one-shot sample starts only when held anew, as RoutePings does on each ping.
            mixer.Hold(channel, tone, 100, restart: tone.Sample is not null && !tone.Loops);
            mixer.Pump();
            // A one-shot sample ends, and the mixer closes its stream; the next Hold would open another.
            for (var i = CueMixer.Slots; i < RenderSlots && device.Opened.Count == 1; i++)
            {
                device.Opened[0].Finish(1);
                mixer.Pump();
            }
        }
        // Skip the first two slots, the fade in.
        var frames = device.Opened[0].Frames;
        return frames.AsSpan(2 * CueMixer.FramesPerSlot * 2).ToArray();
    }

    private static string RepositoryRoot()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "Metaphor.sln")))
            {
                return folder.FullName;
            }
        }
        throw new DirectoryNotFoundException("no Metaphor.sln above the test folder");
    }
}
