using System.Numerics;
using Metaphor.Core.Cues;
using Metaphor.Core.Navigation;
using Metaphor.Core.Settings;
using Metaphor.NavSounds;

namespace Metaphor.Features.Field.Tests;

/// <summary>The walls' pad (#1085, #903): a soft, harmonically rich voice on the nearest two walls, level-matched to the
/// noise hum, with enough high partials that the behind muffle audibly cuts it. The room is
/// <see cref="WallTonesTests"/>' box: ahead 50 off, right 100, left 200, behind 250.</summary>
[Trait("Category", "Unit")]
public sealed class WallPadTests
{
    private const float MinX = -100;
    private const float MaxX = 200;
    private const float MinZ = -250;
    private const float MaxZ = 50;

    // Where "high band" starts for the muffle check: well above the 1200 Hz muffle cutoff and the pad's fundamentals.
    private const double HighBandHertz = 2000;

    private static readonly WallLimits Limits = new(300, 60);

    private readonly NavField field = new();
    private readonly ChannelCues cues = new();
    private readonly Task<NavEdges?> edges = Task.FromResult<NavEdges?>(new(Box, _ => new NavCell(0, 1, 2)));
    private readonly long now = 1000;

    [Fact]
    public void TheSettingReadsPadAndStillDefaultsToNoise()
    {
        var catalogue = SettingCatalogue.From(Enum.GetValues<FieldFeature>().Cast<Enum>().Concat(Enum.GetValues<SoundFeature>().Cast<Enum>()).Concat(Enum.GetValues<WalkFeature>().Cast<Enum>()), [WallNoise.Choice]);

        Assert.Equal(WallSound.Noise, WallNoise.From(ModSettings.Defaults));
        Assert.Equal(WallSound.Pad, WallNoise.From(
            ModSettings.Parse("""{ "field": { "wallSound": "pad" } }""", catalogue, _ => { })));
    }

    [Fact]
    public void OnlyTheNearestTwoWallsSoundEachItsOwnPadFile()
    {
        Walls().Tick();

        Assert.Same(Shipped(WallDirection.Ahead), cues.Now(ToneChannel.Wall)!.Value.Sample);
        Assert.Same(Shipped(WallDirection.Right), cues.Now(ToneChannel.WallRight)!.Value.Sample);
        Assert.True(cues.Now(ToneChannel.Wall)!.Value.Loops);
        Assert.Null(cues.Now(ToneChannel.WallLeft));
        Assert.Null(cues.Now(ToneChannel.WallBehind));
        Assert.Equal(WallTones.Volume(50, Limits), cues.Now(ToneChannel.Wall)!.Value.Volume);
        Assert.Equal(1, cues.Now(ToneChannel.WallRight)!.Value.Pan, 6);
    }

    // The listener 230 units back: behind 20 off and ahead 280, so the wall behind is among the nearest two.
    [Fact]
    public void APadWallBehindIsMuffled()
    {
        Walls(new CuePlacement(() => true, () => 100, () => false), () => new FieldPose(0, 0, -230, 0, CameraHeading: 0))
            .Tick();

        var behind = cues.Now(ToneChannel.WallBehind)!.Value;
        Assert.Same(Shipped(WallDirection.Behind), behind.Sample);
        Assert.True(behind.Muffled);
    }

    // The pad lives in the sound files; without them (an install missing data/sounds) the walls keep the noise hum.
    [Fact]
    public void WithoutThePadFilesTheWallsFallBackToTheNoiseHum()
    {
        new WallTones(field, cues, new SaidList(), () => now, () => true, () => Limits, _ => edges,
            sound: () => WallSound.Pad).Tick();

        Assert.Same(WallNoise.Loop(WallDirection.Ahead), cues.Now(ToneChannel.Wall)!.Value.Sample);
    }

    // Choosing the pad asks for its files, so it plays even with field.soundFiles off, as the noise hum does.
    [Fact]
    public void ThePadPlaysWithSoundFilesOff()
    {
        new WallTones(field, cues, new SaidList(), () => now, () => true, () => Limits, _ => edges,
            samples: new NavSamples(NavSamplesTests.Shipped, () => false), sound: () => WallSound.Pad).Tick();

        Assert.Same(Shipped(WallDirection.Ahead), cues.Now(ToneChannel.Wall)!.Value.Sample);
    }

    // Measured as the mixer reads each file: folded to mono by SoundBank, RMS over the whole loop.
    [Fact]
    public void EachPadIsWithinOneAndAHalfDecibelsOfTheNoiseHum()
    {
        foreach (var direction in Enum.GetValues<WallDirection>())
        {
            var decibels = 20 * Math.Log10(Rms(Shipped(direction).Samples.ToArray()) / WallNoise.Rms);
            Assert.InRange(decibels, -1.5, 1.5);
        }
    }

    // The behind muffle is the mixer's one-pole low-pass at CueWave.MuffleHertz. On the pad it takes the band above
    // 2 kHz down by at least 6 dB; the noise hum has almost nothing up there for it to cut.
    [Fact]
    public void TheMuffleAudiblyCutsThePadsHighBand()
    {
        foreach (var direction in Enum.GetValues<WallDirection>())
        {
            var pad = Shipped(direction).Samples.ToArray();
            var plain = HighBand(pad);
            Assert.True(plain / Energy(pad) > 0.01, $"{direction}: the pad's high band is under 1% of its energy");
            var cut = 10 * Math.Log10(plain / HighBand(Muffle(pad)));
            Assert.True(cut >= 6, $"{direction}: the muffle cut the high band by only {cut:0.0} dB");
        }
        var noise = WallNoise.Loop(WallDirection.Ahead).Samples.ToArray();
        Assert.True(HighBand(noise) / Energy(noise) < 1e-4);
    }

    // Pitched but low: each fundamental in the noise hum's band, 110 to 220 Hz.
    [Fact]
    public void EachPadsFundamentalIsInTheNoiseHumsBand()
    {
        Assert.All(Enum.GetValues<WallDirection>(), direction =>
            Assert.InRange(WallPadRecipes.Hertz(direction), WallNoise.LowHertz, WallNoise.HighHertz));
        Assert.True(WallPadRecipes.Hertz(WallDirection.Ahead) > WallPadRecipes.Hertz(WallDirection.Left));
        Assert.True(WallPadRecipes.Hertz(WallDirection.Left) > WallPadRecipes.Hertz(WallDirection.Behind));
    }

    private WallTones Walls(CuePlacement? placement = null, Func<FieldPose?>? listener = null) =>
        new(field, cues, new SaidList(), () => now, () => true, () => Limits, _ => edges,
            samples: new NavSamples(NavSamplesTests.Shipped, () => true), placement: placement, listener: listener,
            sound: () => WallSound.Pad);

    private static CueSample Shipped(WallDirection direction) =>
        NavSamplesTests.Shipped.Find(NavSamples.PadFileName(direction))!;

    private static double Rms(float[] samples) => Math.Sqrt(Energy(samples) / samples.Length);

    private static double Energy(float[] samples) => samples.Sum(value => (double)value * value);

    // The mixer's muffle on a loop: the one-pole low-pass, run twice round so the second pass starts settled.
    private static float[] Muffle(float[] loop)
    {
        var coefficient = CueWave.LowPassCoefficient(CueWave.MuffleHertz);
        var state = 0.0;
        foreach (var value in loop)
        {
            CueWave.LowPass(value, coefficient, ref state);
        }
        return loop.Select(value => (float)CueWave.LowPass(value, coefficient, ref state)).ToArray();
    }

    // The energy above HighBandHertz: four one-pole high-passes in a row (24 dB an octave below it), run twice round
    // the loop so the second pass starts settled.
    private static double HighBand(float[] loop)
    {
        var coefficient = CueWave.LowPassCoefficient(HighBandHertz);
        var states = new double[4];
        var energy = 0.0;
        for (var pass = 0; pass < 2; pass++)
        {
            energy = 0;
            foreach (var value in loop)
            {
                double x = value;
                for (var stage = 0; stage < states.Length; stage++)
                {
                    x -= CueWave.LowPass(x, coefficient, ref states[stage]);
                }
                energy += x * x;
            }
        }
        return energy;
    }

    private static float? Box(Vector3 position, Vector2 heading, float maxDistance)
    {
        var alongX = heading.X > 1e-6f ? (MaxX - position.X) / heading.X
            : heading.X < -1e-6f ? (MinX - position.X) / heading.X : float.PositiveInfinity;
        var alongZ = heading.Y > 1e-6f ? (MaxZ - position.Z) / heading.Y
            : heading.Y < -1e-6f ? (MinZ - position.Z) / heading.Y : float.PositiveInfinity;
        return Math.Min(maxDistance, Math.Min(alongX, alongZ));
    }
}
