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
    private SonarLimits limits = SonarLimits.Default;
    private readonly Sonar sonar;

    public SonarVoicesTests() => sonar = new Sonar(
        field, cues, () => 1000, () => true, samples: new NavSamples(NavSamplesTests.Shipped, () => true, () => 3),
        limits: () => limits);

    private static FieldUnit Person(float x, float z, string id) => new(FieldKind.Person, x, 0, z, Id: id, TalkPrompt: true);

    private static FieldUnit Pickup(float x, float z) => new(FieldKind.Pickup, x, 0, z, Id: "pickup");

    private static FieldUnit Enemy(float z, int? hp = 500) => new(FieldKind.Enemy, 0, 0, z, Id: "enemy", Hp: hp);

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
        Assert.True(ModSettings.Defaults.IsOn(FieldFeature.PickupVoice));
        Assert.True(SonarLimits.Default.PickupVoice);
        limits = SonarLimits.Default with { PickupVoice = false };
        field.Units = [Pickup(0, 120)];
        sonar.Tick();

        Assert.Equal(["sonar-Objects"], Voiced());
    }

    [Fact]
    public void EnemiesAreSilentByDefaultAsATestingSetting()
    {
        Assert.False(ModSettings.Defaults.IsOn(FieldFeature.EnemyVoice));
        field.Units = [Enemy(300)];
        sonar.Tick();

        Assert.Empty(Voiced());
    }

    [Fact]
    public void WithTheEnemyVoiceOnALiveEnemyInRangeSoundsLowAndItsOwn()
    {
        limits = SonarLimits.Default with { EnemyVoice = true, EnemyPulseRange = 0 };
        field.Units = [Enemy(300)];
        sonar.Tick();

        Assert.Equal(["sonar-Enemies"], Voiced());
        Assert.True(Sonar.Hertz(SonarKind.Enemies) < Enum.GetValues<SonarKind>()
            .Where(kind => kind != SonarKind.Enemies).Min(Sonar.Hertz), "the enemy voice is the lowest");
    }

    [Fact]
    public void AnEnemyPastTheEnemyRangeOrDefeatedIsSilent()
    {
        var on = SonarLimits.Default with { EnemyVoice = true, EnemyRange = 1000, EnemyPulseRange = 0 };
        var view = new FieldView(0, 0, 0, 0, [Enemy(1200), Enemy(900, hp: 0)]);

        Assert.Empty(Sonar.Select(view, 4000, perKind: 2, voices: 3, voicing: on));
        Assert.Single(Sonar.Select(view, 4000, perKind: 2, voices: 3, voicing: on with { EnemyRange = 1300 }));
        Assert.Equal(1500, SonarLimits.Default.EnemyRange);
    }

    [Fact]
    public void AnEnemyInsideThePulseRangeGetsNoHissAndOneOutsideDoes()
    {
        var on = SonarLimits.From(ModSettings.Defaults) with { EnemyVoice = true, EnemyRange = 4000 };
        var view = new FieldView(0, 0, 0, 0, [Enemy(1900), Enemy(2100)]);

        var picked = Sonar.Select(view, 4000, perKind: 2, voices: 3, voicing: on);

        Assert.Equal(2100, Assert.Single(picked).Z);
        // The pulse off (or on another floor): the hiss stays for the near enemy too.
        Assert.Equal(2, Sonar.Select(view, 4000, perKind: 2, voices: 3, voicing: on with { EnemyPulseRange = 0 }).Count);
        Assert.Equal(2, Sonar.Select(
            new FieldView(0, 0, 0, 0, [Enemy(1900) with { Y = 400 }, Enemy(2100)]), 4000, 2, 3, voicing: on).Count);
    }

    [Fact]
    public void EachVoiceHasItsOwnVolumeShare()
    {
        var quiet = SonarLimits.Default with { PickupVolume = 40, EnemyVolume = 25 };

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
            SettingCatalogue.Of<FieldFeature>(), _ => { });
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
        limits = SonarLimits.Default with { EnemyVoice = true, EnemyPulseRange = 0 };
        field.Units = [Enemy(300)];
        sonar.Tick();
        Assert.Equal(["sonar-Enemies"], Voiced());

        // The sonar's clock stands still, so no new scan: the voice must still go.
        limits = SonarLimits.Default;
        sonar.Tick();

        Assert.Empty(Voiced());
    }

    [Fact]
    public void APickupAtZeroVolumeIsSilent()
    {
        limits = SonarLimits.Default with { PickupVolume = 0 };
        field.Units = [Pickup(0, 120)];
        sonar.Tick();

        Assert.Empty(Voiced());
    }
}
