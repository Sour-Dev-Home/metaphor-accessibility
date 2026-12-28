using System.Numerics;
using Metaphor.Core.Cues;
using Metaphor.Core.Navigation;

namespace Metaphor.Features.Field.Tests;

/// <summary>The scan pulse (#2287): what one press pings, in what order, how far apart, and what it plays.</summary>
[Trait("Category", "Unit")]
public sealed class ScanPulseTests
{
    private const double Range = 4000;
    private const int Time = 2000;
    private const int PageDown = 0x22;
    private const int ScanChord = 0x0100 | 0x0200 | 0x8000;

    private readonly NavField field = new();
    private readonly ChannelCues cues = new();
    private readonly SaidList said = new();
    private bool on = true;
    private long now = 1000;
    private FieldUnit? objective;
    private IReadOnlyList<LedgeLine> ledges = [];

    private static ScanThing Thing(ScanKind kind, double distance) => new(kind, (float)distance, 0, 0, distance);

    private static FieldUnit Person(string id, float x, float z) => new(FieldKind.Person, x, 0, z, Id: id, TalkPrompt: true);

    private static FieldUnit Door(string id, float x, float z) => new(FieldKind.Door, x, 0, z, Id: id);

    private ScanPulseControl Control() => new(
        field, cues, said, () => now, () => on, () => ScanPulseBindings.Default, () => Range,
        () => SonarLimits.Default, () => new ScanPulseLimits(Time, 8))
    {
        Ledges = _ => ledges,
        Objective = _ => objective,
    };

    private IEnumerable<HeldTone> Pings() =>
        cues.Calls.Where(call => call.Channel is ToneChannel.ScanPulse or ToneChannel.ScanPulseSecond && call.Tone is not null)
            .Select(call => call.Tone!.Value);

    [Fact]
    public void NearerThingsPingFirstAsTheRingReachesThem()
    {
        var pings = ScanPulse.Schedule(
            [Thing(ScanKind.Exits, 3000), Thing(ScanKind.People, 1000), Thing(ScanKind.Pickups, 2000)], Range, Time);

        Assert.Equal([ScanKind.People, ScanKind.Pickups, ScanKind.Exits], pings.Select(ping => ping.Thing.Kind));
        // The ring crosses 4000 units in 2 s: 1000 is reached at 500 ms, 2000 at 1000, 3000 at 1500.
        Assert.Equal([500L, 1000L, 1500L], pings.Select(ping => ping.At));
    }

    [Fact]
    public void PingsNeverStartWithin300MillisecondsOfEachOther()
    {
        var pings = ScanPulse.Schedule(
            [Thing(ScanKind.People, 100), Thing(ScanKind.Objects, 120), Thing(ScanKind.Exits, 140), Thing(ScanKind.Drop, 2000)],
            Range, Time);

        Assert.Equal([50L, 350L, 650L, 1000L], pings.Select(ping => ping.At));
    }

    [Fact]
    public void AScanPingsAtMostItsCapTakingEachKindsNearestBeforeACrowd()
    {
        // Ten people nearer than the door, the pickup and the drop: the cap of 8 still holds one of each kind.
        List<ScanThing> things = [.. Enumerable.Range(1, 10).Select(n => Thing(ScanKind.People, n * 100))];
        things.Add(Thing(ScanKind.Exits, 3000));
        things.Add(Thing(ScanKind.Pickups, 3200));
        things.Add(Thing(ScanKind.Drop, 3500));

        var chosen = ScanPulse.Choose(things, 8);

        Assert.Equal(8, chosen.Count);
        Assert.Contains(chosen, thing => thing.Kind == ScanKind.Exits);
        Assert.Contains(chosen, thing => thing.Kind == ScanKind.Pickups);
        Assert.Contains(chosen, thing => thing.Kind == ScanKind.Drop);
        // Each kind's nearest, then people up to three, then, with nothing else left, the next people.
        Assert.Equal(5, chosen.Count(thing => thing.Kind == ScanKind.People));
        Assert.Equal(chosen.OrderBy(thing => thing.Distance), chosen);
    }

    [Fact]
    public void TheObjectiveIsAlwaysInEvenPastTheRangeOrWithACapOfOne()
    {
        var far = Thing(ScanKind.Objective, 9000);
        List<ScanThing> things = [Thing(ScanKind.People, 100), Thing(ScanKind.Exits, 200), far];

        Assert.Equal([far], ScanPulse.Choose(things, 1));
        var pings = ScanPulse.Schedule(ScanPulse.Choose(things, 8), Range, Time);
        // Past the range it pings as the ring ends.
        Assert.Equal((ScanKind.Objective, (long)Time), (pings[^1].Thing.Kind, pings[^1].At));
    }

    [Fact]
    public void GatherTakesTheSonarsThingsTheNearestPointOfEachLedgeAndTheObjectiveButNotPassersBy()
    {
        var view = new FieldView(0, 0, 0, 0,
        [
            Person("talk", 500, 0), new(FieldKind.Person, 300, 0, 0, Id: "npc-2-5"), Door("door", 0, 1000),
            new(FieldKind.Enemy, 800, 0, 0, Id: "e", Hp: 0), Person("far", 9000, 0),
        ]);
        LedgeLine ledge = new([new Vector3(2000, 0, 0), new Vector3(1500, 0, 0), new Vector3(1000, -400, 0)], Vector2.UnitX);
        var target = Person("goal", 0, 6000);

        var things = ScanPulse.Gather(view, Range, SonarLimits.Default, [ledge], target);

        Assert.Equal(
            [(ScanKind.People, 500d), (ScanKind.Exits, 1000d), (ScanKind.Drop, 1000d), (ScanKind.Objective, 6000d)],
            things.Select(thing => (thing.Kind, Math.Round(thing.Distance))).OrderBy(pair => pair.Item2).ThenBy(pair => pair.Kind));
    }

    [Fact]
    public void AThingWhereTheObjectiveStandsPingsOnceAsTheObjective()
    {
        var view = new FieldView(0, 0, 0, 0, [Person("goal", 1000, 0), Door("door", 0, 1000)]);

        var things = ScanPulse.Gather(view, Range, SonarLimits.Default, [], Person("target", 1050, 0));

        Assert.Equal([ScanKind.Exits, ScanKind.Objective], things.Select(thing => thing.Kind).Order());
    }

    [Fact]
    public void APressPingsEachThingInTurnFromItsSideAndQuietsWhenDone()
    {
        field.Units = [Person("right", 1000, 0), Door("left", -3000, 0)];
        var scan = Control();

        scan.Keys([PageDown]);
        Assert.Empty(Pings());
        Assert.True(scan.Sounding);

        now += 500;
        scan.Keys([]);
        var first = Assert.Single(Pings());
        now += 1000;
        scan.Keys([]);

        var both = Pings().ToList();
        Assert.Equal(2, both.Count);
        Assert.NotEqual(0, Math.Sign(both[0].Pan));
        Assert.Equal(-Math.Sign(both[0].Pan), Math.Sign(both[1].Pan));
        Assert.Contains(cues.Calls, call => call.Channel == ToneChannel.ScanPulseSecond);
        Assert.True(first.Volume > both[1].Volume);
        Assert.True(scan.Sounding);
        now += ScanPulseControl.LongestPingMilliseconds;
        Assert.False(scan.Sounding);
        Assert.Empty(said.Said);
    }

    [Fact]
    public void APressPingsADropWithTheWallsNoteAndTheObjectiveWithTheGuidanceBeepsLast()
    {
        ledges = [new([new Vector3(0, 0, 1000)], Vector2.UnitY)];
        objective = Person("goal", 0, 8000);
        var scan = Control();

        scan.Keys([PageDown]);
        now += 500;
        scan.Keys([]);
        now += 5000;
        scan.Keys([]);

        var pings = Pings().ToList();
        Assert.Equal(2, pings.Count);
        Assert.Equal(WallTones.Hertz(WallDirection.Ahead), pings[0].Hertz, 3);
        Assert.Equal(Beacon.AheadHertz, pings[1].Hertz, 3);
    }

    [Fact]
    public void TheSonarIsQuietWhileAScanPingsAndBackAfter()
    {
        field.Units = [Person("p", 1000, 0)];
        var scan = Control();
        var sonarOn = scan.Quieting(() => true);
        Assert.True(sonarOn());

        scan.Keys([PageDown]);
        Assert.False(sonarOn());
        now += 500;
        scan.Keys([]);
        Assert.False(sonarOn());
        now += ScanPulseControl.LongestPingMilliseconds;

        Assert.True(sonarOn());
        Assert.False(scan.Quieting(() => false)());
    }

    [Fact]
    public void AfterAStallTheLatePingsStillComeASpacingApart()
    {
        field.Units = [Person("a", 400, 0), Door("b", 0, 1200), Person("c", 0, -2000)];
        var scan = Control();
        scan.Keys([PageDown]);

        now += 3000;
        scan.Keys([]);
        Assert.Single(Pings());
        now += ScanPulse.SpacingMilliseconds - 1;
        scan.Keys([]);
        Assert.Single(Pings());
        now += 1;
        scan.Keys([]);

        Assert.Equal(2, Pings().Count());
    }

    [Fact]
    public void AVoiceTurnedDownToNothingTakesNoPlace()
    {
        var view = new FieldView(0, 0, 0, 0,
            [new(FieldKind.Enemy, 500, 0, 0, Id: "e", Hp: 10), new(FieldKind.Person, 0, 0, 500, Id: "i", Called: NearbyKind.Item), Door("d", 900, 0)]);
        var silent = SonarLimits.Default with { PickupVolume = 0 };

        // An enemy has no volume of its own since #2458: it pings as its pulse.
        Assert.Equal(
            [ScanKind.Exits, ScanKind.Enemies],
            ScanPulse.Gather(view, Range, silent, [], null).Select(thing => thing.Kind).Order());
    }

    [Fact]
    public void AnEnemyPingsWithItsPulseNotTheHiss()
    {
        // #2458: one enemy sound; the scan plays the enemy pulse's note at the pulse's level for that distance.
        field.Units = [new(FieldKind.Enemy, 1000, 0, 0, Id: "e", Hp: 10)];
        var scan = Control();

        scan.Keys([PageDown]);
        now += Time;
        scan.Keys([]);

        var ping = Assert.Single(Pings());
        Assert.Equal(SightZoneWarning.Hertz, ping.Hertz, 3);
        Assert.Equal(SightZoneWarning.Volume(1000, sees: false), ping.Volume);
    }

    // #2487: through the mixer, a ping is as loud as the pulse heard from there, its attack kept.
    [Theory]
    [InlineData(100)]
    [InlineData(1500)]
    public void AnEnemysPingIsAsLoudAsItsPulseAndKeepsItsAttack(float distance)
    {
        var samples = new NavSamples(NavSamplesTests.Shipped, () => true);
        field.Units = [new(FieldKind.Enemy, 0, 0, distance, Hp: 10)];
        var scan = new ScanPulseControl(
            field, cues, said, () => now, () => on, () => ScanPulseBindings.Default, () => Range,
            () => SonarLimits.Default, () => new ScanPulseLimits(Time, 8))
        {
            Samples = samples,
        };
        scan.Keys([PageDown]);
        now += Time;
        scan.Keys([]);
        var held = new ChannelCues();
        new SightZoneWarning(field, held, () => 0, () => true, samples: samples).Check();

        var ping = SoundLevels.Render(30, 60, (ToneChannel.ScanPulse, Assert.Single(Pings())));
        var pulse = SoundLevels.Render(30, 60, (ToneChannel.SightZone, held.Now(ToneChannel.SightZone)!.Value));

        Assert.Equal(SoundLevels.Loudest(pulse).Decibels, SoundLevels.Loudest(ping).Decibels, 1.5);
        var lead = EnemyPulse.LeadMilliseconds * CueWave.SampleRate / 1000 * 2;
        var peak = ping.Skip(lead).Take(4410).Max(sample => Math.Abs((int)sample));
        Assert.True(Array.FindIndex(ping[lead..], sample => Math.Abs((int)sample) >= 0.8 * peak) < 2 * 5 * CueWave.SampleRate / 1000);
    }

    [Fact]
    public void ADropOrEnemyAtTheObjectiveStillPings()
    {
        var view = new FieldView(0, 0, 0, 0, [new(FieldKind.Enemy, 1000, 0, 0, Id: "e", Hp: 10)]);
        LedgeLine ledge = new([new Vector3(1000, 0, 50)], Vector2.UnitX);

        var things = ScanPulse.Gather(view, Range, SonarLimits.Default, [ledge], Person("goal", 1000, 0));

        Assert.Equal([ScanKind.Enemies, ScanKind.Drop, ScanKind.Objective], things.Select(thing => thing.Kind).Order());
    }

    [Fact]
    public void ThePadChordSendsAScanAndHidesItsX()
    {
        field.Units = [Person("p", 0, 0)];
        var scan = Control();

        var handed = scan.Pad(0, ScanChord, made: true);

        Assert.Equal(0x0100 | 0x0200, handed);
        Assert.Single(Pings());
    }

    [Fact]
    public void NothingAroundSaysSoAndPingsNothing()
    {
        field.Units = [Person("far", 9000, 0)];
        var scan = Control();

        scan.Keys([PageDown]);
        now += 3000;
        scan.Keys([]);

        Assert.Empty(Pings());
        Assert.Equal(ScanPulseControl.NothingText, Assert.Single(said.Said).Text);
        Assert.False(scan.Sounding);
    }

    [Fact]
    public void OffOrOutOfFreeRoamItDoesNothingAndLeavingFreeRoamEndsAScan()
    {
        field.Units = [Person("near", 0, 0), Door("far", 3000, 0)];
        var scan = Control();
        on = false;

        Assert.Equal([PageDown], scan.Keys([PageDown]));
        scan.Keys([]);
        on = true;
        scan.Keys([PageDown]);
        Assert.Single(Pings());

        field.Roaming = false;
        now += 2000;
        scan.Keys([]);

        Assert.Single(Pings());
        Assert.Null(cues.Now(ToneChannel.ScanPulse));
        Assert.False(scan.Sounding);
    }
}
