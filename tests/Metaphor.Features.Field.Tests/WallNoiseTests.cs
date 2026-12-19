using System.Numerics;
using Metaphor.Core.Cues;
using Metaphor.Core.Navigation;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field.Tests;

/// <summary>The walls' noise hum (#1085 round 2): an unpitched band of noise on the nearest two walls only, level
/// following nearness. The room is <see cref="WallTonesTests"/>' box: ahead 50 off, right 100, left 200, behind 250.
/// </summary>
[Trait("Category", "Unit")]
public sealed class WallNoiseTests
{
    private const float MinX = -100;
    private const float MaxX = 200;
    private const float MinZ = -250;
    private const float MaxZ = 50;

    private static readonly WallLimits Limits = new(300, 60);
    private static readonly float[] Loop = WallNoise.Loop(WallDirection.Ahead).Samples.ToArray();

    private readonly NavField field = new();
    private readonly ChannelCues cues = new();
    private readonly Task<NavEdges?> edges = Task.FromResult<NavEdges?>(new(Box, _ => new NavCell(0, 1, 2)));
    private WallSound sound = WallSound.Noise;
    private long now = 1000;
    private readonly WallTones walls;

    public WallNoiseTests() =>
        walls = new WallTones(field, cues, new SaidList(), () => now, () => true, () => Limits, _ => edges,
            samples: new NavSamples(NavSamplesTests.Shipped, () => true), sound: () => sound);

    // #1211: noise is the default when no sound is given, and nothing else (tiers are gone) can turn it off.
    [Fact]
    public void WithNoSoundGivenTheWallsPlayNoise()
    {
        var plain = new WallTones(field, cues, new SaidList(), () => now, () => true, () => Limits, _ => edges);

        plain.Tick();

        Assert.Equal(WallNoise.Loop(WallDirection.Ahead), cues.Now(ToneChannel.Wall)!.Value.Sample);
    }

    [Fact]
    public void OnlyTheNearestTwoWallsSoundEachItsOwnNoiseLoop()
    {
        walls.Tick();

        Assert.Equal(WallNoise.Loop(WallDirection.Ahead), cues.Now(ToneChannel.Wall)!.Value.Sample);
        Assert.Equal(WallNoise.Loop(WallDirection.Right), cues.Now(ToneChannel.WallRight)!.Value.Sample);
        Assert.True(cues.Now(ToneChannel.Wall)!.Value.Loops);
        Assert.Null(cues.Now(ToneChannel.WallLeft));
        Assert.Null(cues.Now(ToneChannel.WallBehind));
        Assert.NotSame(WallNoise.Loop(WallDirection.Ahead), WallNoise.Loop(WallDirection.Right));
        // Pan as the tones': the right wall is on the right.
        Assert.Equal(1, cues.Now(ToneChannel.WallRight)!.Value.Pan, 6);
    }

    [Fact]
    public void TheLevelFollowsTheDistanceAsTheTonesDo()
    {
        walls.Tick();

        Assert.Equal(WallTones.Volume(50, Limits), cues.Now(ToneChannel.Wall)!.Value.Volume);
        Assert.Equal(WallTones.Volume(100, Limits), cues.Now(ToneChannel.WallRight)!.Value.Volume);
        Assert.True(cues.Now(ToneChannel.Wall)!.Value.Volume > cues.Now(ToneChannel.WallRight)!.Value.Volume);
    }

    [Fact]
    public void TheNearestTwoSkipWallsOutOfRangeAndKeepTheEarlierOnATie()
    {
        Assert.Equal(new HashSet<WallDirection> { WallDirection.Behind },
            WallTones.Nearest([null, 10f, null, null]));
        Assert.Equal(new HashSet<WallDirection> { WallDirection.Ahead, WallDirection.Behind },
            WallTones.Nearest([10f, 10f, null, null]));
        Assert.Equal(new HashSet<WallDirection> { WallDirection.Right, WallDirection.Ahead },
            WallTones.Nearest([10f, 10f, 10f, 5f]));
    }

    // The listener 230 units back: behind 20 off and ahead 280, so the wall behind is among the nearest two.
    [Fact]
    public void ANoiseWallBehindIsMuffledAsTheToneIs()
    {
        var muffled = new WallTones(field, cues, new SaidList(), () => now, () => true, () => Limits, _ => edges,
            placement: new CuePlacement(() => true, () => 100, () => false),
            listener: () => new FieldPose(0, 0, -230, 0, CameraHeading: 0), sound: () => sound);

        muffled.Tick();

        var behind = cues.Now(ToneChannel.WallBehind)!.Value;
        Assert.Same(WallNoise.Loop(WallDirection.Behind), behind.Sample);
        Assert.True(behind.Muffled);
    }

    [Fact]
    public void ToneModeIsUnchangedOnAllFourSides()
    {
        sound = WallSound.Tone;
        walls.Tick();

        foreach (var direction in Enum.GetValues<WallDirection>())
        {
            var tone = cues.Now(WallTones.Channel(direction))!.Value;
            Assert.Same(NavSamplesTests.Shipped.Find(NavSamples.FileName(direction)), tone.Sample);
            Assert.Equal(WallTones.Hertz(direction), tone.Hertz);
        }
    }

    [Fact]
    public void SwitchingModesMidSessionTakesEffectAtTheNextProbe()
    {
        walls.Tick();
        Assert.Null(cues.Now(ToneChannel.WallLeft));

        sound = WallSound.Tone;
        now += WallTones.ProbeMilliseconds;
        walls.Tick();
        Assert.Same(NavSamplesTests.Shipped.Find("wall-ahead.wav"), cues.Now(ToneChannel.Wall)!.Value.Sample);
        Assert.NotNull(cues.Now(ToneChannel.WallLeft));

        sound = WallSound.Noise;
        now += WallTones.ProbeMilliseconds;
        walls.Tick();
        Assert.Same(WallNoise.Loop(WallDirection.Ahead), cues.Now(ToneChannel.Wall)!.Value.Sample);
        Assert.Null(cues.Now(ToneChannel.WallLeft));
    }

    // No fixed pitch: by Parseval, nearly all the loop's energy lies in the band, and it spreads evenly across it, each
    // tenth of the band holding about a tenth, with no single peak.
    [Fact]
    public void TheNoiseHasNoPitchItsEnergySpreadsAcrossTheBand()
    {
        // A real signal's energy splits between bin k and its mirror N - k, so the positive bins hold half.
        var total = Loop.Sum(value => (double)value * value) * Loop.Length / 2;
        var binHertz = (double)CueWave.SampleRate / Loop.Length;
        var bins = Enumerable.Range((int)(90 / binHertz), (int)(150 / binHertz))
            .Select(k => (Hertz: k * binHertz, Power: Power(k)))
            .ToArray();

        Assert.InRange(bins.Sum(bin => bin.Power) / total, 0.99, 1.01);
        var inBand = bins.Where(bin => bin.Hertz is >= WallNoise.LowHertz and <= WallNoise.HighHertz).ToArray();
        var band = inBand.Sum(bin => bin.Power);
        foreach (var tenth in inBand.Chunk(inBand.Length / 10).Where(chunk => chunk.Length == inBand.Length / 10))
        {
            Assert.InRange(tenth.Sum(bin => bin.Power) / band, 0.07, 0.13);
        }
        Assert.True(inBand.Max(bin => bin.Power) / band < 0.01);
    }

    [Fact]
    public void TheLoopIsSeamlessAndAtTheShippedWallLevel()
    {
        var steps = Loop.Zip(Loop.Skip(1), (a, b) => Math.Abs(b - a)).ToArray();
        Assert.True(Math.Abs(Loop[0] - Loop[^1]) <= steps.Max());
        Assert.Equal(WallNoise.LoopRms, Math.Sqrt(Loop.Average(value => (double)value * value)), 3);
        var shipped = NavSamplesTests.Shipped.Find("wall-ahead.wav")!.Samples.ToArray();
        Assert.InRange(WallNoise.Rms / Math.Sqrt(shipped.Average(value => (double)value * value)), 0.94, 1.06);
        Assert.True(Loop.Max(Math.Abs) < 1);
        Assert.Equal(Loop, WallNoise.Generate(1085));
    }

    [Fact]
    public void TheNoiseIsAboutTwoDecibelsLouderThanTheToneAndPadReference()
    {
        var rms = Math.Sqrt(Loop.Average(value => (double)value * value));
        Assert.InRange(20 * Math.Log10(rms / WallNoise.Rms), 1.9, 2.1);
    }

    [Fact]
    public void TheLouderNoiseDoesNotClipInAnyDirection()
    {
        foreach (var direction in Enum.GetValues<WallDirection>())
        {
            Assert.True(WallNoise.Loop(direction).Samples.ToArray().Max(Math.Abs) < 0.95f);
        }
    }

    [Fact]
    public void TheSettingDefaultsToNoiseAndReadsTone()
    {
        var catalogue = SettingCatalogue.From(Enum.GetValues<FieldFeature>().Cast<Enum>().Concat(Enum.GetValues<SoundFeature>().Cast<Enum>()).Concat(Enum.GetValues<WalkFeature>().Cast<Enum>()), [WallNoise.Choice]);
        Assert.Equal(WallSound.Noise, WallNoise.From(ModSettings.Defaults));
        Assert.Equal(WallSound.Noise, WallNoise.From(
            ModSettings.Parse("""{ "field": { "wallSound": "noise" } }""", catalogue, _ => { })));
    }

    // The power at bin k, by the Goertzel recurrence over the whole loop.
    private static double Power(int k)
    {
        var coefficient = 2 * Math.Cos(2 * Math.PI * k / Loop.Length);
        double previous = 0, before = 0;
        foreach (var value in Loop)
        {
            var current = value + (coefficient * previous) - before;
            before = previous;
            previous = current;
        }
        return (previous * previous) + (before * before) - (coefficient * previous * before);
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
