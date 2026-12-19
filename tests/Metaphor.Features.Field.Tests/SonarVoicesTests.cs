using Metaphor.Core.Cues;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field.Tests;

/// <summary>The sonar's pickup voice (#1584) and enemy voice (#1583): each its own sound, no person or object shares;
/// pickups on by default, enemies testing, range-limited and only while alive.</summary>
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
            Assert.DoesNotContain(pickups, new[] { SonarKind.People, SonarKind.Objects, SonarKind.Exits, SonarKind.Enemies }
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
    public void EnemiesSoundByDefaultSinceTheFirstStableRelease()
    {
        Assert.True(ModSettings.Defaults.IsOn(SoundFeature.EnemyVoice));
        limits = SonarLimits.Default;
        field.Units = [Enemy(300)];
        sonar.Tick();

        Assert.Equal(["sonar-Enemies"], Voiced());
    }

    [Fact]
    public void WithTheEnemyVoiceOffEnemiesAreSilent()
    {
        field.Units = [Enemy(300)];
        sonar.Tick();

        Assert.Empty(Voiced());
    }

    [Fact]
    public void WithTheEnemyVoiceOnALiveEnemyInRangeSoundsLowAndItsOwn()
    {
        limits = TestLimits.Baseline with { EnemyVoice = true };
        field.Units = [Enemy(300)];
        sonar.Tick();

        Assert.Equal(["sonar-Enemies"], Voiced());
        Assert.True(Sonar.Hertz(SonarKind.Enemies) < Enum.GetValues<SonarKind>()
            .Where(kind => kind != SonarKind.Enemies).Min(Sonar.Hertz), "the enemy voice is the lowest");
    }

    [Fact]
    public void AnEnemyPastTheEnemyRangeOrDefeatedIsSilent()
    {
        var on = TestLimits.Baseline with { EnemyVoice = true, EnemyRange = 1000 };
        var view = new FieldView(0, 0, 0, 0, [Enemy(1200), Enemy(900, hp: 0)]);

        Assert.Empty(Sonar.Select(view, 4000, perKind: 2, voices: 3, voicing: on));
        Assert.Single(Sonar.Select(view, 4000, perKind: 2, voices: 3, voicing: on with { EnemyRange = 1300 }));
    }

    [Fact]
    public void TheHissReachesThirtyStepsByDefaultAndTheSliderStaysValid()
    {
        Assert.Equal(30 * Nearby.UnitsPerStep, TestLimits.Baseline.EnemyRange);
        Assert.InRange(SonarLimits.EnemyRangeSteps.Default, SonarLimits.EnemyRangeSteps.Min, SonarLimits.EnemyRangeSteps.Max);
    }

    [Fact]
    public void OnlyAnEnemyThePulseIsSoundingLosesItsHiss()
    {
        var on = TestLimits.Baseline with { EnemyVoice = true };
        var view = new FieldView(0, 0, 0, 0, [Enemy(1900, id: "near"), Enemy(2100, id: "far")]);

        var picked = Sonar.Select(view, 4000, perKind: 2, voices: 3, voicing: on, pulsing: u => u.Id == "near");

        Assert.Equal("far", Assert.Single(picked).Id);
        Assert.Equal(2, Sonar.Select(view, 4000, perKind: 2, voices: 3, voicing: on).Count);
    }

    [Fact]
    public void EachVoiceHasItsOwnVolumeShare()
    {
        var quiet = TestLimits.Baseline with { PickupVolume = 40, EnemyVolume = 25 };

        Assert.Equal(40, Sonar.VolumePercent(SonarKind.Pickups, quiet));
        Assert.Equal(25, Sonar.VolumePercent(SonarKind.Enemies, quiet));
        Assert.Equal(100, Sonar.VolumePercent(SonarKind.People, quiet));
    }

    [Fact]
    public void TheVoiceSettingsAreReadFromTheSettingsFile()
    {
        var settings = ModSettings.Parse(
            """
            { "field": { "pickupVoice": false, "enemyVoice": true },
              "limits": { "field": { "pickupVoiceVolume": 40, "enemyVoiceVolume": 25, "enemyVoiceRange": 8 } } }
            """,
            SettingCatalogue.From(Enum.GetValues<FieldFeature>().Cast<Enum>().Concat(Enum.GetValues<SoundFeature>().Cast<Enum>()).Concat(Enum.GetValues<WalkFeature>().Cast<Enum>())), _ => { });
        var read = SonarLimits.From(settings);

        Assert.False(read.PickupVoice);
        Assert.True(read.EnemyVoice);
        Assert.Equal(40, read.PickupVolume);
        Assert.Equal(25, read.EnemyVolume);
        Assert.Equal(800, read.EnemyRange);
    }

    [Fact]
    public void TurningTheEnemyVoiceOffSilencesItBeforeTheNextScan()
    {
        limits = TestLimits.Baseline with { EnemyVoice = true };
        field.Units = [Enemy(300)];
        sonar.Tick();
        Assert.Equal(["sonar-Enemies"], Voiced());

        // The sonar's clock stands still, so no new scan: the voice must still go.
        limits = TestLimits.Baseline;
        sonar.Tick();

        Assert.Empty(Voiced());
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
    public void PickupsAndEnemiesSoundLouderThanAPersonAtTheSameDistance()
    {
        // By ear 2026-12-17 (#2148): a chest beside the player was barely heard, the enemy hiss was lost under the music.
        limits = TestLimits.Baseline with { EnemyVoice = true };
        field.Units = [Person(0, 300, "npc-0-1"), Pickup(300, 0), Enemy(-300)];
        sonar.Tick();

        var person = VolumeOf("sonar-People");
        Assert.True(VolumeOf("sonar-Pickups") > person);
        Assert.True(VolumeOf("sonar-Enemies") > VolumeOf("sonar-Pickups"));
    }

    [Fact]
    public void TheTrimIsMeasuredNotGuessedAndSkipsSetTwo()
    {
        Assert.Equal(141, Sonar.LevelTrim(SonarKind.Pickups, 3));
        Assert.True(40 * Math.Log10(Sonar.LevelTrim(SonarKind.Pickups, 3) / 100.0) >= 5.9);
        Assert.True(40 * Math.Log10(Sonar.LevelTrim(SonarKind.Enemies, 1) / 100.0) >= 5.9);
        Assert.Equal(150, Sonar.LevelTrim(SonarKind.Enemies, 1));
        Assert.Equal(100, Sonar.LevelTrim(SonarKind.Enemies, 2));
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
