using Metaphor.Core.Cues;
using Metaphor.Core.Navigation;
using Metaphor.Core.Settings;
using Metaphor.Core.Tests.Cues;
using Xunit.Abstractions;

namespace Metaphor.Features.Field.Tests;

/// <summary>The wall tones while the guidance beacon plays (#1484), measured through the real mixer: by ear the walls
/// were nearly inaudible under the beacon. Each level is the wall voice's RMS over both ears, from the wall tones at the
/// default settings, the shipped samples and the session's probe (a wall 7 units to the left).</summary>
[Trait("Category", "Unit")]
public sealed class WallsUnderTheBeaconTests(ITestOutputHelper output)
{
    private const int MeasuredSlots = 8;

    private readonly NavField field = new();
    private readonly SaidList announcer = new();
    private readonly List<string> logged = [];

    [Fact]
    public void AWallKeepsItsLevelWhileTheBeaconGuides()
    {
        var alone = Rms(Render(guiding: false, walls: true, beacon: false));
        var beaconOnly = Render(guiding: true, walls: false, beacon: true);
        var both = Render(guiding: true, walls: true, beacon: true);
        // The mixer only sums voices below its limiter's knee, so the wall's share of the mix is the difference.
        var underBeacon = Rms([.. both.Zip(beaconOnly, (mixed, beacon) => mixed - beacon)]);
        var decibels = 20 * Math.Log10(underBeacon / alone);
        output.WriteLine($"wall alone RMS {alone:0}, under the beacon {underBeacon:0} ({decibels:+0.0;-0.0} dB), " +
            $"beacon alone {Rms(beaconOnly):0}");

        Assert.All(both, sample => Assert.InRange(Math.Abs(sample), 0, CueMixer.LimiterKnee));
        Assert.InRange(decibels, -1, 1);
    }

    // Both ears, interleaved, over MeasuredSlots slots after the tones' glide in.
    private int[] Render(bool guiding, bool walls, bool beacon)
    {
        var master = ModSettings.Defaults.SoundCueVolume;
        var device = new FakeWaveDevice();
        using var mixer = new CueMixer(device, logged.Add);
        var limits = WallLimits.From(ModSettings.Defaults);
        var tones = new WallTones(field, new MixerCues(mixer, master), announcer, () => 1000, () => true, () => limits,
            _ => Task.FromResult<NavEdges?>(new((_, heading, max) => heading.X > 0.5f ? 7 : null,
                _ => new NavCell(0, 1, 2))),
            new NavFloor(() => 1000, () => guiding), logged.Add,
            new NavSamples(NavSamplesTests.Shipped, () => true), sound: () => WallSound.Tone);
        if (walls)
        {
            tones.Tick();
        }
        if (beacon)
        {
            mixer.Hold(ToneChannel.Guidance, new HeldTone(Beacon.Hertz(0), 0, Beacon.Volume), master, restart: true);
        }
        mixer.Pump();
        var stream = device.Opened.Single();
        for (var i = 0; i < MeasuredSlots; i++)
        {
            stream.Finish(1);
            mixer.Pump();
        }
        return [.. stream.Frames.Skip(2 * CueMixer.Slots * CueMixer.FramesPerSlot)
            .Take(2 * MeasuredSlots * CueMixer.FramesPerSlot).Select(sample => (int)sample)];
    }

    private static double Rms(int[] samples) => Math.Sqrt(samples.Average(sample => (double)sample * sample));
}
