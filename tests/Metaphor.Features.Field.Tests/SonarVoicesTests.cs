using Metaphor.Core.Cues;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field.Tests;

/// <summary>The sonar's pickup voice (#1584): its own sound, no person or object shares, on by default; and no enemy
/// voice since #2458, which left enemies to their pulse.</summary>
[Trait("Category", "Unit")]
public sealed class SonarVoicesTests
{
    private readonly NavField field = new();
    private readonly ChannelCues cues = new();
    private SonarLimits limits = TestLimits.Baseline;
    private readonly Sonar sonar;

    public SonarVoicesTests() => sonar = new Sonar(
        field, cues, () => 1000, () => true, samples: new NavSamples(NavSamplesTests.Shipped, () => true, () => 3),
        limits: () => limits);

    private static FieldUnit Person(float x, float z, string id) => new(FieldKind.Person, x, 0, z, Id: id, TalkPrompt: true);

    private static FieldUnit Pickup(float x, float z) => new(FieldKind.Pickup, x, 0, z, Id: "pickup");

    private static FieldUnit Enemy(float z, int? hp = 500, string id = "enemy") =>
        new(FieldKind.Enemy, 0, 0, z, Id: id, Hp: hp);

    private IEnumerable<string> Voiced() =>
        new[] { ToneChannel.Sonar, ToneChannel.SonarSecond, ToneChannel.SonarThird }
            .Select(channel => cues.Now(channel)?.Sample?.Name)
            .OfType<string>();

    [Fact]
    public void APickupBesideTwoPeopleSoundsWithItsOwnVoiceAndFile()
    {
        // By ear 2026-12-04c: a pickup between two people was masked by their mallet.
        field.Units = [Person(-150, 100, "npc-0-1"), Pickup(0, 120), Person(150, 100, "npc-0-2")];
        sonar.Tick();

        Assert.Equal(["sonar-People", "sonar-People", "sonar-Pickups"], Voiced().Order(StringComparer.Ordinal));
        foreach (var set in new[] { 1, 2, 3 })
        {
            var pickups = NavSamples.FileName(SonarKind.Pickups, set);
            Assert.DoesNotContain(pickups, new[] { SonarKind.People, SonarKind.Objects, SonarKind.Exits }
                .Select(kind => NavSamples.FileName(kind, set)));
            Assert.NotNull(NavSamplesTests.Shipped.Find(pickups));
        }
    }

    [Fact]
    public void ThePickupVoiceIsOnByDefaultAndOffSoundsPickupsAsObjects()
    {
        Assert.True(ModSettings.Defaults.IsOn(SoundFeature.PickupVoice));
        Assert.True(TestLimits.Baseline.PickupVoice);
        limits = TestLimits.Baseline with { PickupVoice = false };
        field.Units = [Pickup(0, 120)];
        sonar.Tick();

        Assert.Equal(["sonar-Objects"], Voiced());
    }

    private static FieldUnit Chest(float z, bool opened) => new(FieldKind.Chest, 0, 0, z, Id: "chest", Opened: opened);

    [Fact]
    public void AnUnopenedChestSoundsAsAPickup()
    {
        // Maintainer decision 2026-12-18 (#2148).
        field.Units = [Chest(120, opened: false)];
        sonar.Tick();

        Assert.Equal(["sonar-Pickups"], Voiced());
    }

    [Fact]
    public void AnOpenedChestSoundsAsAnObject()
    {
        field.Units = [Chest(120, opened: true)];
        sonar.Tick();

        Assert.Equal(["sonar-Objects"], Voiced());
    }

    [Fact]
    public void AnUnopenedChestSoundsAsAnObjectWithThePickupVoiceOff()
    {
        limits = TestLimits.Baseline with { PickupVoice = false };
        field.Units = [Chest(120, opened: false)];
        sonar.Tick();

        Assert.Equal(["sonar-Objects"], Voiced());
    }

    [Fact]
    public void AnEnemyNeverSoundsInTheSonarOnlyItsPulse()
    {
        // #2458: one enemy sound, the pulse (SightZoneWarning); the sonar's hiss is gone.
        limits = SonarLimits.Default;
        field.Units = [Enemy(300), Enemy(2500, id: "far")];
        sonar.Tick();

        Assert.Empty(Voiced());
        Assert.Null(Sonar.KindOf(NearbyKind.Enemy));
    }

    [Fact]
    public void ASavedFileWithTheRetiredEnemyVoiceKeysStillLoads()
    {
        var logged = new List<string>();
        var settings = ModSettings.Parse(
            """
            { "field": { "pickupVoice": false, "enemyVoice": true },
              "limits": { "field": { "pickupVoiceVolume": 40, "enemyVoiceVolume": 25, "enemyVoiceRange": 8 } } }
            """,
            SettingCatalogue.From(Enum.GetValues<FieldFeature>().Cast<Enum>().Concat(Enum.GetValues<SoundFeature>().Cast<Enum>()).Concat(Enum.GetValues<WalkFeature>().Cast<Enum>())), logged.Add);
        var read = SonarLimits.From(settings);

        Assert.Empty(logged);
        Assert.False(read.PickupVoice);
        Assert.Equal(40, read.PickupVolume);
    }

    [Fact]
    public void EachVoiceHasItsOwnVolumeShare()
    {
        var quiet = TestLimits.Baseline with { PickupVolume = 40 };

        Assert.Equal(40, Sonar.VolumePercent(SonarKind.Pickups, quiet));
        Assert.Equal(100, Sonar.VolumePercent(SonarKind.People, quiet));
    }

    [Fact]
    public void APickupAtZeroVolumeIsSilent()
    {
        limits = TestLimits.Baseline with { PickupVolume = 0 };
        field.Units = [Pickup(0, 120)];
        sonar.Tick();

        Assert.Empty(Voiced());
    }

    private int VolumeOf(string name) =>
        new[] { ToneChannel.Sonar, ToneChannel.SonarSecond, ToneChannel.SonarThird }
            .Select(channel => cues.Now(channel))
            .Single(tone => tone?.Sample?.Name == name)!.Value.Volume;

    [Fact]
    public void APickupSoundsLouderThanAPersonAtTheSameDistance()
    {
        // By ear 2026-12-17 (#2148): a chest beside the player was barely heard.
        field.Units = [Person(0, 300, "npc-0-1"), Pickup(300, 0)];
        sonar.Tick();

        Assert.True(VolumeOf("sonar-Pickups") > VolumeOf("sonar-People"));
    }

    [Fact]
    public void APickupIsHeardPastTheSonarsRangeUpToItsOwn()
    {
        // By ear 2026-12-28 (#2516): items should be heard from farther away.
        var item = Pickup(0, 5500);
        var person = Person(0, 4500, "npc-0-1");
        var view = new FieldView(0, 0, 0, 0, [item, person]);

        Assert.Equal([item], Sonar.Select(view, 4000, perKind: 2, voices: 3, voicing: limits));
        Assert.Empty(Sonar.Select(view, 4000, perKind: 2, voices: 3, voicing: limits with { PickupSteps = 50 }));
        // Sounding as an object, it has the sonar's range again.
        Assert.Empty(Sonar.Select(view, 4000, perKind: 2, voices: 3, voicing: limits with { PickupVoice = false }));
    }

    [Fact]
    public void ThePickupRangeIsASettingOfSixtySteps()
    {
        Assert.Equal(60, SonarLimits.From(ModSettings.Defaults).PickupSteps);
        Assert.Equal(60 * Nearby.UnitsPerStep, SonarLimits.Default.PickupRange);
        Assert.Contains(SonarLimits.PickupRangeSteps, SonarLimits.Sliders);
    }

    [Fact]
    public void APickupFadesMoreSlowlyThanTheOtherKinds()
    {
        Assert.Equal(70, Sonar.VolumeOf(SonarKind.Pickups, 0, 6000, limits));
        Assert.Equal(Sonar.PickupFarVolume, Sonar.VolumeOf(SonarKind.Pickups, 6000, 6000, limits));
        Assert.Equal(14, Sonar.VolumeOf(SonarKind.People, 4000, 4000, limits));
        Assert.True(Sonar.VolumeOf(SonarKind.Pickups, 4000, 6000, limits)
            > 3 * Sonar.VolumeOf(SonarKind.People, 4000, 4000, limits));
        // Never louder far away than close by.
        Assert.Equal(20, Sonar.VolumeOf(SonarKind.Pickups, 6000, 6000, limits with { Loudest = 20 }));
    }

    [Fact]
    public void AFarPickupPlaysAtItsOwnFadeAndBrightness()
    {
        // 45 steps: past the sonar's 40, inside the pickups' 60.
        var far = new Sonar(
            field, cues, () => 1000, () => true, samples: new NavSamples(NavSamplesTests.Shipped, () => true, () => 3),
            radius: () => 4000, limits: () => limits);
        field.Units = [Pickup(0, 4500)];
        far.Tick();

        var tone = Assert.Single(Sonar.Channels.Select(channel => cues.Now(channel)).OfType<HeldTone>());
        Assert.Equal(
            Sonar.VolumeOf(SonarKind.Pickups, 4500, 6000, limits) * Sonar.LevelTrim(SonarKind.Pickups, 3) / 100, tone.Volume);
        Assert.Equal(Sonar.CutoffHertz(4500, 0, 6000), tone.CutoffHertz);
    }

    [Fact]
    public void TheExitThatLeadsOnTakesOnePlaceNotTwo()
    {
        var exit = new FieldUnit(FieldKind.Door, 0, 0, 100, Id: "d1");
        var person = Person(0, 200, "npc-0-1");
        var item = Pickup(0, 300);

        Assert.Equal(
            [exit, person, item],
            Sonar.Select(
                new FieldView(0, 0, 0, 0, [exit, person, item]), 4000, perKind: 2, voices: 3, first: exit, voicing: limits));
    }

    [Fact]
    public void TheNearestPickupKeepsAPlaceOverNearerPeopleAndObjects()
    {
        var people = new[] { Person(0, 100, "npc-0-1"), Person(0, 200, "npc-0-2") };
        var opened = Chest(150, opened: true);
        var door = new FieldUnit(FieldKind.Door, 0, 0, 1500, Id: "d1");
        var item = Pickup(0, 3000);
        var view = new FieldView(0, 0, 0, 0, [.. people, opened, door, item]);
        IReadOnlyList<FieldUnit> Pick(int voices, SonarLimits with) =>
            Sonar.Select(view, 4000, perKind: 2, voices, voicing: with);

        Assert.Equal([people[0], door, item], Pick(3, limits with { Sampled = true }));
        Assert.Equal([people[0], opened, item], Pick(3, limits with { Sampled = false }));
        // The exit's place comes first when only two are left, and one voice still plays something.
        Assert.Equal([people[0], door], Pick(2, limits with { Sampled = true }));
        Assert.Equal([people[0]], Pick(1, limits with { Sampled = false }));
        // A silent pickup voice keeps no place.
        Assert.Equal([people[0], opened, people[1]], Pick(3, limits with { Sampled = false, PickupVolume = 0 }));
    }

    [Fact]
    public void TheTrimIsMeasuredNotGuessedAndSkipsSetTwo()
    {
        Assert.Equal(141, Sonar.LevelTrim(SonarKind.Pickups, 3));
        Assert.True(40 * Math.Log10(Sonar.LevelTrim(SonarKind.Pickups, 3) / 100.0) >= 5.9);
        Assert.Equal(100, Sonar.LevelTrim(SonarKind.Pickups, 2));
        Assert.Equal(100, Sonar.LevelTrim(SonarKind.People, 3));
    }

    [Fact]
    public void TheFirstSoundingLogsTheVoiceVolume()
    {
        var logged = new List<string>();
        var logging = new Sonar(
            field, cues, () => 1000, () => true, logged.Add,
            samples: new NavSamples(NavSamplesTests.Shipped, () => true, () => 3), limits: () => limits);
        field.Units = [Pickup(0, 120)];
        logging.Tick();

        Assert.Contains(logged, line => line.StartsWith("sonar first kind=Pickups", StringComparison.Ordinal)
            && line.Contains(" volume=", StringComparison.Ordinal));
    }
}
