using Metaphor.Core.Cues;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field.Tests;

/// <summary>The sonar's shared beat grid (#1085, maintainer by ear 2026-11-30): each sounding voice owns its own slot,
/// ordered people, objects, exits, packed densely so a round is only as long as the voices in it, never two at once;
/// plus the sonar's own range and its steeper far-to-close volume.</summary>
[Trait("Category", "Unit")]
public sealed class SonarGridTests
{
    // The sampled sounds (on by default since #1704) sound exits every loop; these pin the every-second-loop grid.
    private static readonly SonarLimits Unsampled = TestLimits.Baseline with { Sampled = false };

    private readonly NavField field = new();
    private readonly ChannelCues cues = new();
    private readonly long now = 1000;

    [Fact]
    public void EachKindOwnsItsSlotInKindOrderASpacingApart()
    {
        var plan = SonarGrid.Plan(
            [new(0, SonarKind.Exits, 500), new(1, SonarKind.People, 500), new(2, SonarKind.Objects, 500)],
            Unsampled);

        Assert.Equal(0, plan[1].Offset);
        Assert.Equal(1000, plan[2].Offset);
        Assert.Equal(2000, plan[0].Offset);
        Assert.Equal(3000, plan[1].Loop);
        Assert.Equal(3000, plan[2].Loop);
        // Exits keep their slot and sound in every second round, on the same clock.
        Assert.Equal(6000, plan[0].Loop);
    }

    [Fact]
    public void ARoundIsOnlyAsLongAsTheVoicesInItSoTwoPeoplePingMoreOftenAtTheSameSpacing()
    {
        var two = SonarGrid.Plan([new(0, SonarKind.People, 500), new(1, SonarKind.People, 500)], Unsampled);
        Assert.Equal([0, 1000], two.Values.Select(v => v.Offset).Order());
        Assert.All(two.Values, v => Assert.Equal(2000, v.Loop));

        // A lone sound still has a rest at least as long as one spacing after it.
        var one = SonarGrid.Plan([new(2, SonarKind.Objects, 500)], Unsampled);
        Assert.Equal(new SonarGrid.Place(0, 2000), one[2]);
    }

    [Fact]
    public void ALongSoundKeepsItsSlotUntilItEndsSoNothingSoundsAtOnce()
    {
        // Set 3's whole files: people 500 ms, objects 1000 ms, exits 1800 ms (every loop here).
        var limits = Unsampled with { ExitEvery = 1, SpacingMilliseconds = 600 };
        var plan = SonarGrid.Plan(
            [new(0, SonarKind.People, 500), new(1, SonarKind.Objects, 1000), new(2, SonarKind.Exits, 1800)], limits);

        Assert.Equal(0, plan[0].Offset);
        Assert.Equal(600, plan[1].Offset);
        Assert.Equal(1600, plan[2].Offset);
        Assert.All(plan.Values, v => Assert.Equal(3400, v.Loop));
    }

    [Fact]
    public void WithTheGridOnTwoPeopleLoopEveryTwoSecondsOneSpacingApart()
    {
        field.Units =
        [
            new FieldUnit(FieldKind.Person, 200, 0, 0, Id: "p1"),
            new FieldUnit(FieldKind.Person, -300, 0, 0, Id: "p2"),
        ];
        var sonar = new Sonar(
            field, cues, () => now, () => true, limits: () => Unsampled with { Grid = true });
        sonar.Tick();

        var first = cues.Now(ToneChannel.Sonar)!.Value.Sample!;
        var second = cues.Now(ToneChannel.SonarSecond)!.Value.Sample!;
        Assert.Equal(2000, first.Milliseconds);
        Assert.Equal(2000, second.Milliseconds);
        var gap = ((StartOf(second) - StartOf(first)) % 2000 + 2000) % 2000;
        Assert.InRange(gap, 990, 1010);
    }

    [Fact]
    public void TheGridIsOnByDefaultSinceTheFirstStableRelease()
    {
        Assert.False(SettingKey.Of(SoundFeature.SonarGrid).Testing);
        Assert.True(SonarLimits.Default.Grid);
        var off = ModSettings.Parse(
            """{ "field": { "sonarGrid": false } }""", SettingCatalogue.From(Enum.GetValues<FieldFeature>().Cast<Enum>().Concat(Enum.GetValues<SoundFeature>().Cast<Enum>()).Concat(Enum.GetValues<WalkFeature>().Cast<Enum>())), _ => { });
        Assert.False(SonarLimits.From(off).Grid);
    }

    [Fact]
    public void TheSonarHasItsOwnRangeAWiderFortyStepsLeavingNearbyAtThirty()
    {
        Assert.Equal(40, SonarLimits.RangeSteps.Default);
        Assert.Equal(40 * Nearby.UnitsPerStep, SonarLimits.RangeFrom(ModSettings.Defaults));
        Assert.Equal(Nearby.Radius, Nearby.RadiusFrom(ModSettings.Defaults));
        var set = ModSettings.Parse(
            """{ "limits": { "field": { "sonarRange": 50 } } }""", SettingCatalogue.From(Enum.GetValues<FieldFeature>().Cast<Enum>().Concat(Enum.GetValues<SoundFeature>().Cast<Enum>()).Concat(Enum.GetValues<WalkFeature>().Cast<Enum>())), _ => { });
        Assert.Equal(50 * Nearby.UnitsPerStep, SonarLimits.RangeFrom(set));
    }

    [Fact]
    public void FarAndCloseDifferMoreQuietestFourteenOnACurveThatDropsFastestCloseBy()
    {
        var limits = Unsampled;
        var range = SonarLimits.RangeFrom(ModSettings.Defaults);
        Assert.Equal(14, limits.Quietest);
        Assert.Equal(70, Sonar.Volume(0, range, limits.Loudest, limits.Quietest));
        Assert.Equal(14, Sonar.Volume(range, range, limits.Loudest, limits.Quietest));
        // Halfway is a quarter of the way down from quietest to loudest, not the straight line's 42.
        var half = Beacon.ArrivalDistance + ((range - Beacon.ArrivalDistance) / 2);
        Assert.Equal(28, Sonar.Volume(half, range, limits.Loudest, limits.Quietest));
        // Neighbouring quietest values give neighbouring curves, 0 included.
        Assert.InRange(Sonar.Volume(half, range, 70, 0) - Sonar.Volume(half, range, 70, 2), -2, 0);
    }

    [Fact]
    public void ARoundIsAWholeNumberOfTensOfMillisecondsSoExitsNeverDriftAFrame()
    {
        var plan = SonarGrid.Plan(
            [new(0, SonarKind.People, 1234), new(1, SonarKind.Exits, 1801)], Unsampled);
        Assert.Equal(0, plan[0].Loop % 10);
        Assert.Equal(2 * plan[0].Loop, plan[1].Loop);
    }

    [Fact]
    public void WithTheGridOnAnExitTakesTheSlotAfterAPersonEverySecondRound()
    {
        field.Units =
        [
            new FieldUnit(FieldKind.Door, 0, 0, 800, Id: "d1"),
            new FieldUnit(FieldKind.Person, 200, 0, 0, Id: "p1"),
        ];
        var sonar = new Sonar(
            field, cues, () => now, () => true, limits: () => Unsampled with { Grid = true });
        sonar.Tick();

        var person = cues.Now(ToneChannel.Sonar)!.Value.Sample!;
        var door = cues.Now(ToneChannel.SonarSecond)!.Value.Sample!;
        Assert.Equal(2000, person.Milliseconds);
        Assert.Equal(4000, door.Milliseconds);
        // On the shared clock: the person at 0 of each 2000 ms round, the door at 1000 of every second one.
        Assert.InRange((StartOf(person) + now) % 2000, 0, 10);
        Assert.InRange((StartOf(door) + now) % 4000, 990, 1010);
    }

    private static double StartOf(CueSample sample)
    {
        var samples = sample.Samples;
        for (var i = 0; i < samples.Length; i++)
        {
            if (samples[i] != 0)
            {
                return i * 1000.0 / CueWave.SampleRate;
            }
        }
        return -1;
    }
}
