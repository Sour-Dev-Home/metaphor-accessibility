using Metaphor.Core.Announcements;
using Metaphor.Core.Cues;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field.Tests;

/// <summary>The sonar's first-time tips (#1099): one per kind, said once and queued when the kind first sounds, naming
/// the sonar key as bound now.</summary>
[Trait("Category", "Unit")]
public sealed class SonarTipsTests
{
    private readonly NavField field = new();
    private readonly ChannelCues cues = new();
    private readonly RecordingAnnouncer said = new();
    private string? file;
    private long now;

    private static readonly SettingCatalogue Catalogue = SettingCatalogue.From(
        Enum.GetValues<FieldFeature>().Cast<Enum>().Concat(Enum.GetValues<SoundFeature>().Cast<Enum>()).Concat(Enum.GetValues<WalkFeature>().Cast<Enum>()).Concat(Enum.GetValues<SampledSoundSetting>().Cast<Enum>()));

    private ModSettings Current => ModSettings.Parse(file, Catalogue, _ => { });

    private Sonar Sonar()
    {
        var tips = new TipStore(() => Current, (path, value) => (file = SettingsText.Set(file, path, value)) is not null);
        return new Sonar(
            field, cues, () => now += 1100, () => true, chordHeld: () => true,
            sounded: SonarTips.OnSounded(tips, () => Current, said));
    }

    [Fact]
    public void TheCallbackRunsAfterTheSonarReleasesItsLock()
    {
        field.Pose = new FieldPose(0, 0, 0, 0, CameraHeading: 0);
        field.Units = [new FieldUnit(FieldKind.Person, 200, 0, 0, Id: "p1")];
        Sonar? sonar = null;
        var reached = false;
        sonar = new Sonar(
            field, cues, () => now += 1100, () => true, chordHeld: () => true,
            sounded: _ =>
            {
                // Another thread needs the sonar's lock; it can only get it if this callback runs outside it.
                var other = new Thread(() => { sonar!.ActiveSet(); reached = true; });
                other.Start();
                Assert.True(other.Join(TimeSpan.FromSeconds(5)), "the callback ran while the sonar held its lock");
            });

        sonar.Tick();

        Assert.True(reached);
    }

    [Fact]
    public void TheModulesCallbackSavesTheTipAndQueuesItOnce()
    {
        var tips = new TipStore(() => Current, (path, value) => (file = SettingsText.Set(file, path, value)) is not null);
        var sounded = SonarTips.OnSounded(tips, () => Current, said);

        sounded(SonarKind.Exits);
        sounded(SonarKind.Exits);

        var line = Assert.Single(said.Said);
        Assert.False(line.Interrupt);
        Assert.Contains("exit", line.Text);
        Assert.Contains("sonar-exits", file);
    }

    [Fact]
    public void EachKindSaysItsTipOnceWhenItFirstSoundsAndNeverBefore()
    {
        field.Pose = new FieldPose(0, 0, 0, 0, CameraHeading: 0);
        var sonar = Sonar();
        sonar.Tick();
        Assert.Empty(said.Said);

        field.Units = [new FieldUnit(FieldKind.Person, 200, 0, 0, Id: "p1")];
        sonar.Tick();
        field.Units = [new FieldUnit(FieldKind.Chest, 200, 0, 0, Id: "c1", Opened: true)];
        sonar.Tick();
        field.Units = [new FieldUnit(FieldKind.Door, 200, 0, 0, Id: "d1")];
        sonar.Tick();
        sonar.Tick();
        field.Units = [new FieldUnit(FieldKind.Person, 200, 0, 0, Id: "p1")];
        sonar.Tick();

        Assert.Equal(3, said.Said.Count);
        Assert.All(said.Said, line => Assert.False(line.Interrupt));
        Assert.Contains("people", said.Said[0].Text);
        Assert.Contains("object", said.Said[1].Text);
        Assert.Contains("exit", said.Said[2].Text);
    }

    [Fact]
    public void ThePersonTipNamesThePickAndGuideKeysAsBoundNow()
    {
        file = """{ "keys": { "field": { "nextKey": "B", "nextButton": "none", "guideKey": "V", "guideButton": "none" } } }""";
        Assert.StartsWith(
            "That marimba note shows where people are. To go to someone, pick them with B, then guide with V;",
            SonarTips.Text(SonarKind.People, Current));

        file = """{ "keys": { "field": { "nextKey": "none", "nextButton": "none", "guideKey": "none", "guideButton": "none" } } }""";
        Assert.StartsWith(
            "That marimba note shows where people are;", SonarTips.Text(SonarKind.People, Current));
    }

    [Fact]
    public void TheTipNamesTheSonarKeyAsBoundNow()
    {
        Assert.Equal(
            "That marimba note shows where people are. To go to someone, pick them with K, or LB with D-pad down on the pad, then guide with Y, or LB with D-pad right on the pad; in the settings the sonar can sound only while you hold Z, or LB with X " +
            "on the pad. Hear every sound in the settings menu, under Sounds and volume, Hear the sounds.",
            SonarTips.Text(SonarKind.People, ModSettings.Defaults));

        file = """{ "keys": { "field": { "sonarKey": "G", "sonarButton": "none" } } }""";
        Assert.Equal(
            "That wooden knock is an exit nearby; in the settings the sonar can sound only while you hold G. Hear every sound in the settings menu, under Sounds and volume, Hear the sounds.",
            SonarTips.Text(SonarKind.Exits, Current));
    }

    [Fact]
    public void HeldModeSaysTheKeyPlays()
    {
        file = """{ "limits": { "field": { "sonarMode": 2 } } }""";

        Assert.Equal(
            "That bell-like hum is an object nearby; the sonar sounds while you hold Z, or LB with X on the pad. " +
            "Hear every sound in the settings menu, under Sounds and volume, Hear the sounds.",
            SonarTips.Text(SonarKind.Objects, Current));
    }

    [Theory]
    [InlineData(1, "mallet note", "bell note", "low wooden pluck")]
    [InlineData(2, "murmur", "shimmer", "breeze")]
    [InlineData(3, "pair of mallet notes", "bell-like hum", "long low pluck")]
    public void EachSoundSetNamesItsOwnSounds(int set, string person, string objects, string exit)
    {
        file = $$"""{ "field": { "sampledSounds": false }, "limits": { "field": { "soundSet": {{set}} } } }""";

        Assert.StartsWith($"That {person} shows where people are. To go to someone, pick them with K, or LB with D-pad down on the pad, then guide with Y, or LB with D-pad right on the pad", SonarTips.Text(SonarKind.People, Current));
        Assert.StartsWith($"That {objects} is an object nearby", SonarTips.Text(SonarKind.Objects, Current));
        Assert.StartsWith($"That {exit} is an exit nearby", SonarTips.Text(SonarKind.Exits, Current));
        Assert.EndsWith("Hear the sounds.", SonarTips.Text(SonarKind.Exits, Current));
    }

    // #1584, #1583: the pickup and enemy voices have tips of their own, and objects no longer claim pickups.
    [Theory]
    [InlineData(1, "two-note chime", "fluttering hiss")]
    [InlineData(2, "glitter", "low rumble")]
    [InlineData(3, "gliding drop", "fluttering hiss")]
    public void PickupsAndEnemiesNameTheirOwnSounds(int set, string pickup, string enemy)
    {
        file = $$"""{ "field": { "sampledSounds": false }, "limits": { "field": { "soundSet": {{set}} } } }""";

        Assert.StartsWith($"That {pickup} is something to pick up nearby", SonarTips.Text(SonarKind.Pickups, Current));
        Assert.StartsWith($"That {enemy} is an enemy nearby", SonarTips.Text(SonarKind.Enemies, Current));
        var voiceOff = ModSettings.Parse(
            """{ "field": { "pickupVoice": false } }""", SettingCatalogue.From(Enum.GetValues<FieldFeature>().Cast<Enum>().Concat(Enum.GetValues<SoundFeature>().Cast<Enum>()).Concat(Enum.GetValues<WalkFeature>().Cast<Enum>())), _ => { });
        Assert.StartsWith("That bell-like hum is an object or a pickup nearby", SonarTips.Text(SonarKind.Objects, voiceOff));
    }

    [Fact]
    public void SampledSetThreeNamesTheRecordedPeopleAndExitsAndTheGeneratedRest()
    {
        // #2067: the default is set 3 with sampled sounds; the tip names the file the field plays.
        file = """{ "field": { "sampledSounds": true }, "limits": { "field": { "soundSet": 3 } } }""";

        Assert.StartsWith("That marimba note shows where people are", SonarTips.Text(SonarKind.People, Current));
        Assert.StartsWith("That wooden knock is an exit nearby", SonarTips.Text(SonarKind.Exits, Current));
        Assert.StartsWith("That bell-like hum is an object nearby", SonarTips.Text(SonarKind.Objects, Current));
        Assert.StartsWith("That gliding drop is something to pick up", SonarTips.Text(SonarKind.Pickups, Current));
    }

    [Fact]
    public void AMissingFileMakesTheTipSayTheNextFilesSoundOrATone()
    {
        file = """{ "field": { "sampledSounds": true }, "limits": { "field": { "soundSet": 3 } } }""";

        Assert.StartsWith("That pair of mallet notes shows", SonarTips.Text(SonarKind.People, Current, f => !f.StartsWith("sampled-", StringComparison.Ordinal)));
        Assert.StartsWith("That mallet note shows", SonarTips.Text(SonarKind.People, Current, f => f == "sonar-people.wav"));
        Assert.StartsWith("That tone shows", SonarTips.Text(SonarKind.People, Current, _ => false));
    }

    [Fact]
    public void WithSoundFilesOffTheTipsSayTone()
    {
        file = """{ "field": { "soundFiles": false }, "limits": { "field": { "soundSet": 2 } } }""";

        var off = ModSettings.Parse(file, SettingCatalogue.From(Enum.GetValues<FieldFeature>().Cast<Enum>().Concat(Enum.GetValues<SoundFeature>().Cast<Enum>()).Concat(Enum.GetValues<WalkFeature>().Cast<Enum>())), _ => { });
        Assert.StartsWith("That tone shows where people are. To go to someone, pick them with K, or LB with D-pad down on the pad, then guide with Y, or LB with D-pad right on the pad", SonarTips.Text(SonarKind.People, off));
        Assert.StartsWith("That tone is an object nearby", SonarTips.Text(SonarKind.Objects, off));
        Assert.StartsWith("That tone is an exit nearby", SonarTips.Text(SonarKind.Exits, off));
    }
}
