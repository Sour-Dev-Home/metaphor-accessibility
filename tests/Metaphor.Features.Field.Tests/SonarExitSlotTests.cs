using Metaphor.Core.Cues;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field.Tests;

/// <summary>With the sampled sounds on (sound set 3), exits sound every loop and one of the sonar's slots is kept for
/// the nearest exit in range (#636, maintainer decision 2026-12-05: 1 exit of 9 slots at marks in PR #1665's
/// session). Sets 1 and 2 keep the long tone every second loop and pick purely by distance.</summary>
[Trait("Category", "Unit")]
public sealed class SonarExitSlotTests
{
    private static readonly SonarLimits Sampled = TestLimits.Baseline with { Sampled = true };

    private static readonly SonarLimits Unsampled = TestLimits.Baseline with { Sampled = false };

    private static FieldUnit Person(float z, string id) => new(FieldKind.Person, 0, 0, z, Id: id, TalkPrompt: true);

    private static readonly FieldUnit[] ThreePeople =
        [Person(100, "npc-0-1"), Person(200, "npc-0-2"), Person(300, "npc-0-3")];

    private static readonly FieldUnit FarDoor = new(FieldKind.Door, 0, 0, 1500, Id: "d1");

    private static readonly FieldUnit FartherDoor = new(FieldKind.Door, 0, 0, 2500, Id: "d2");

    private static FieldView View(params FieldUnit[] units) => new(0, 0, 0, 0, units);

    [Fact]
    public void WithSampledSoundsTheNearestExitInRangeKeepsASlotOverNearerPeople()
    {
        var picked = Sonar.Select(
            View([.. ThreePeople, FartherDoor, FarDoor]), Nearby.Radius, perKind: 3, voices: 3, voicing: Sampled);

        Assert.Equal(3, picked.Count);
        Assert.Contains(FarDoor, picked);
        Assert.DoesNotContain(FartherDoor, picked);
        Assert.Equal(2, picked.Count(u => u.Kind == FieldKind.Person));

        // The default 2 a kind: two people and an object nearer than the door would fill all 3 without the kept slot.
        var chest = new FieldUnit(FieldKind.Chest, 0, 0, 150, Id: "c1");
        var defaults = Sonar.Select(
            View([.. ThreePeople, chest, FarDoor]), Nearby.Radius, perKind: 2, voices: 3, voicing: Sampled);
        Assert.Equal([ThreePeople[0], chest, FarDoor], defaults);
        Assert.Equal(
            [ThreePeople[0], chest, ThreePeople[1]],
            Sonar.Select(View([.. ThreePeople, chest, FarDoor]), Nearby.Radius, perKind: 2, voices: 3, voicing: Unsampled));
    }

    [Fact]
    public void WithNoExitInRangeTheSlotGoesToTheNextNearestThing()
    {
        Assert.Equal(
            ThreePeople, Sonar.Select(View([.. ThreePeople, FarDoor]), 1000, perKind: 3, voices: 3, voicing: Sampled));
        Assert.Equal(
            ThreePeople, Sonar.Select(View(ThreePeople), Nearby.Radius, perKind: 3, voices: 3, voicing: Sampled));
    }

    [Fact]
    public void SetsOneAndTwoStillPickByDistanceAndSoundExitsEverySecondLoop()
    {
        Assert.True(TestLimits.Baseline.Sampled);
        Assert.Equal(
            ThreePeople, Sonar.Select(View([.. ThreePeople, FarDoor]), Nearby.Radius, perKind: 3, voices: 3, voicing: Unsampled));
        Assert.Equal(2, Unsampled.Every(SonarKind.Exits));
        Assert.False(SonarLimits.From(Settings(set: 2, on: true)).Sampled);
        Assert.False(SonarLimits.From(Settings(set: 3, on: false)).Sampled);
    }

    [Fact]
    public void WithSampledSoundsExitsSoundEveryLoopWhateverTheExitLoopsSetting()
    {
        var read = SonarLimits.From(Settings(set: 3, on: true));

        Assert.True(read.Sampled);
        Assert.Equal(2, read.ExitEvery);
        Assert.Equal(1, read.Every(SonarKind.Exits));
        Assert.Equal(1, (Sampled with { ExitEvery = 4 }).Every(SonarKind.Exits));
        Assert.Equal(1, Sampled.Every(SonarKind.People));
    }

    private static ModSettings Settings(int set, bool on) => ModSettings.Parse(
        $$"""{ "field": { "sampledSounds": {{(on ? "true" : "false")}} }, "limits": { "field": { "soundSet": {{set}} } } }""",
        SettingCatalogue.From(Enum.GetValues<FieldFeature>().Cast<Enum>().Concat(Enum.GetValues<SoundFeature>().Cast<Enum>()).Concat(Enum.GetValues<WalkFeature>().Cast<Enum>())
            .Concat(Enum.GetValues<SampledSoundSetting>().Cast<Enum>())),
        _ => { });
}
