using Metaphor.Core.Cues;
using Metaphor.NavSounds;

namespace Metaphor.Features.Field.Tests;

/// <summary>Sound set 3 (#1085 round 2): its sonar files, played whole; exits every second loop; and the pitch setting
/// that shifts every sonar sound at playback.</summary>
[Trait("Category", "Unit")]
public sealed class SonarSetThreeTests
{
    // The sampled sounds (on by default since #1704) sound exits every loop; the exit-loop tests pin them off.
    private static readonly SonarLimits Unsampled = TestLimits.Baseline with { Sampled = false };

    private readonly NavField field = new();
    private readonly ChannelCues cues = new();
    private long now = 1000;

    [Fact]
    public void SetThreeMapsTheSonarToItsOwnFilesAndTheRestToSetOnes()
    {
        var samples = new NavSamples(NavSamplesTests.Shipped, () => true, () => 3);

        Assert.Equal("C", samples.ActiveSetName);
        Assert.Equal(3, NavSamples.SoundSet.Max);
        foreach (var kind in Enum.GetValues<SonarKind>())
        {
            Assert.Equal($"sonar-{kind.ToString().ToLowerInvariant()}-c.wav", NavSamples.FileName(kind, 3));
            Assert.Same(NavSamplesTests.Shipped.Find(NavSamples.FileName(kind, 3)), samples.For(kind));
        }
        Assert.Equal(
            [SetThreeRecipes.Exits.Name, SetThreeRecipes.Objects.Name, SetThreeRecipes.People.Name],
            [NavSamples.FileName(SonarKind.Exits, 3), NavSamples.FileName(SonarKind.Objects, 3),
                NavSamples.FileName(SonarKind.People, 3)]);
        // Walls, route pings, the bump and the give-up cue are set 1's.
        Assert.Same(NavSamplesTests.Shipped.Find("wall-ahead.wav"), samples.For(WallDirection.Ahead));
        Assert.Same(NavSamplesTests.Shipped.Find("bump.wav"), samples.Bump());
        Assert.NotNull(samples.For(Cue.EnemyGaveUp));
        Assert.NotNull(samples.For(Cue.StrikeInReach));
        // Only set 3 plays its files whole.
        Assert.Equal(SetThreeRecipes.ExitsMilliseconds, samples.WholeMilliseconds(samples.For(SonarKind.Exits)));
        Assert.Null(new NavSamples(NavSamplesTests.Shipped, () => true, () => 1).WholeMilliseconds(
            NavSamplesTests.Shipped.Find("sonar-exits.wav")));
    }

    [Theory]
    [InlineData("sonar-exits-c.wav", SetThreeRecipes.ExitsMilliseconds)]
    [InlineData("sonar-objects-c.wav", SetThreeRecipes.ObjectsMilliseconds)]
    [InlineData("sonar-people-c.wav", SetThreeRecipes.PeopleMilliseconds)]
    public void EachSetThreeSoundLastsItsLengthStartsAndEndsSilentAndPeaksAtItsPeak(string name, int milliseconds)
    {
        var recipe = SetThreeRecipes.All.Single(r => r.Name == name);
        var samples = recipe.Render();

        Assert.Equal(milliseconds * Synth.SampleRate / 1000, samples.Length);
        Assert.Equal(0, samples[0]);
        Assert.Equal(0, samples[^1]);
        Assert.Equal(recipe.Peak, samples.Max(Math.Abs), 9);
        var edge = 5 * Synth.SampleRate / 1000;
        Assert.All(samples[..edge].Concat(samples[^edge..]), s => Assert.True(Math.Abs(s) < recipe.Peak / 2));
    }

    [Fact]
    public void TheLayersAreOctavesApartWithExitsLowestAndAttackingSlowly()
    {
        var exits = SetThreeRecipes.Exits.Render();
        // The slow attack: the first 100 ms stay under half the peak.
        Assert.All(exits[..(100 * Synth.SampleRate / 1000)], s => Assert.True(Math.Abs(s) < SetThreeRecipes.Exits.Peak / 2));
        var exitsHertz = SetThreeRecipes.Hertz(SonarKind.Exits);
        Assert.Equal(2, SetThreeRecipes.Hertz(SonarKind.Objects) / exitsHertz, 9);
        Assert.Equal(4, SetThreeRecipes.Hertz(SonarKind.People) / exitsHertz, 9);
    }

    [Fact]
    public void ThreeSetThreeVoicesAtOnceStayBelowFullScale()
    {
        var voices = SetThreeRecipes.All.Select(r => r.Render()).ToList();
        var loudest = voices.Select(v => v.Max(Math.Abs))
            .SelectMany(peak => Enumerable.Repeat(peak, SonarLimits.PerKindSlider.Max))
            .OrderDescending().Take(SonarLimits.VoicesSlider.Max).Sum();

        Assert.True(loudest < 1, $"the loudest set 3 voices sum to {loudest}");
        var longest = voices.Max(v => v.Length);
        Assert.All(Enumerable.Range(0, longest), i =>
            Assert.True(Math.Abs(voices.Sum(v => i < v.Length ? v[i] : 0)) < 1));
    }

    [Fact]
    public void ExitsSoundEverySecondLoopByDefaultAndPeopleEveryLoop()
    {
        Assert.Equal(2, TestLimits.Baseline.ExitEvery);
        var sonar = new Sonar(field, cues, () => now, () => true, limits: () => Unsampled);
        field.Units =
        [
            new FieldUnit(FieldKind.Person, 200, 0, 0, Id: "p1"),
            new FieldUnit(FieldKind.Door, 0, 0, 800, Id: "d1"),
        ];
        sonar.Tick();

        var person = cues.Now(ToneChannel.Sonar)!.Value.Sample!;
        var door = cues.Now(ToneChannel.SonarSecond)!.Value.Sample!;
        Assert.Equal(Sonar.LoopMilliseconds, person.Milliseconds);
        Assert.Equal(2 * Sonar.LoopMilliseconds, door.Milliseconds);
        // One sound in the door's two loops: sounding in one loop and silent through the other.
        var loop = (int)(Sonar.LoopMilliseconds * CueWave.SampleRate / 1000);
        var all = door.Samples.ToArray();
        var halves = new[] { all[..loop], all[loop..] };
        Assert.Single(halves, half => half.Any(s => s != 0));

        var everyLoop = new Sonar(
            field, cues, () => now, () => true, limits: () => TestLimits.Baseline with { ExitEvery = 1 });
        everyLoop.Tick();
        Assert.Equal(Sonar.LoopMilliseconds, cues.Now(ToneChannel.SonarSecond)!.Value.Sample!.Milliseconds);
    }

    [Fact]
    public void ASetThreeExitOnTheThirdVoiceKeepsItsSpacingInsideItsTwoLoops()
    {
        // The 1.8 s exit tone fits its 6 s pattern at 2000 ms; clamped to one 3 s loop it would start at 1200 ms.
        var samples = new NavSamples(NavSamplesTests.Shipped, () => true, () => 3);
        var sonar = new Sonar(field, cues, () => now, () => true, samples: samples, limits: () => Unsampled);
        field.Units =
        [
            new FieldUnit(FieldKind.Person, 100, 0, 0, Id: "p1"),
            new FieldUnit(FieldKind.Chest, 0, 0, 300, Id: "c1"),
            new FieldUnit(FieldKind.Door, 0, 0, 900, Id: "d1"),
        ];
        now = 2 * 2 * Sonar.LoopMilliseconds;
        sonar.Tick();

        var door = cues.Now(ToneChannel.SonarThird)!.Value.Sample!.Samples.ToArray();
        var first = Array.FindIndex(door, s => s != 0);
        Assert.InRange(first * 1000.0 / CueWave.SampleRate, 2000, 2010);
    }

    [Theory]
    [InlineData(6)]
    [InlineData(-6)]
    [InlineData(1)]
    public void ThePitchSettingScalesEverySonarSoundsPlaybackBySemitones(int semitones)
    {
        field.Units = [new FieldUnit(FieldKind.Chest, 200, 0, 0, Id: "c1")];
        var plain = new Sonar(field, cues, () => now, () => true, limits: () => TestLimits.Baseline);
        plain.Tick();
        var unshifted = cues.Now(ToneChannel.Sonar)!.Value;

        var shifted = new Sonar(
            field, cues, () => now, () => true,
            limits: () => TestLimits.Baseline with { PitchSemitones = semitones });
        shifted.Tick();
        var tone = cues.Now(ToneChannel.Sonar)!.Value;

        var ratio = Math.Pow(2, semitones / 12.0);
        Assert.Equal(ratio, tone.Pitch / unshifted.Pitch, 9);
        Assert.Equal(ratio, tone.Hertz / unshifted.Hertz, 9);
        // At playback: the sound itself is the same.
        Assert.Equal(unshifted.Sample!.Samples.ToArray(), tone.Sample!.Samples.ToArray());
        Assert.Equal((-6, 6, 0), (SonarLimits.PitchSlider.Min, SonarLimits.PitchSlider.Max, SonarLimits.PitchSlider.Default));
    }

    [Fact]
    public void SetThreePlaysEachFileWholeWithItsOwnEnvelope()
    {
        var samples = new NavSamples(NavSamplesTests.Shipped, () => true, () => 3);
        var sonar = new Sonar(field, cues, () => now, () => true, samples: samples, limits: () => TestLimits.Baseline);
        field.Units = [new FieldUnit(FieldKind.Door, 0, 0, 300, Id: "d1")];
        // On a two-loop boundary, so the exit's loop starts at its sound.
        now = 2 * 2 * Sonar.LoopMilliseconds;
        sonar.Tick();

        // Not cut to field.sonarLength's 500 ms nor faded again: the file's samples, from the loop's start.
        var file = NavSamplesTests.Shipped.Find(NavSamples.FileName(SonarKind.Exits, 3))!;
        var played = cues.Now(ToneChannel.Sonar)!.Value.Sample!;
        Assert.Equal(file.Samples.ToArray(), played.Samples[..file.Samples.Length].ToArray());
    }
}
