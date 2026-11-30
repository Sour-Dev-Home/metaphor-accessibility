using Metaphor.Core.Announcements;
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

    private ModSettings Current => ModSettings.Parse(file, SettingCatalogue.Empty, _ => { });

    private Sonar Sonar()
    {
        var tips = new TipStore(() => Current, (path, value) => (file = SettingsText.Set(file, path, value)) is not null);
        return new Sonar(
            field, cues, () => now += 1100, () => true, chordHeld: () => true,
            sounded: kind => tips.Say(SonarTips.Id(kind), SonarTips.Text(kind, Current), said));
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
        field.Units = [new FieldUnit(FieldKind.Chest, 200, 0, 0, Id: "c1")];
        sonar.Tick();
        field.Units = [new FieldUnit(FieldKind.Door, 200, 0, 0, Id: "d1")];
        sonar.Tick();
        sonar.Tick();
        field.Units = [new FieldUnit(FieldKind.Person, 200, 0, 0, Id: "p1")];
        sonar.Tick();

        Assert.Equal(3, said.Said.Count);
        Assert.All(said.Said, line => Assert.False(line.Interrupt));
        Assert.Contains("person", said.Said[0].Text);
        Assert.Contains("pickup", said.Said[1].Text);
        Assert.Contains("exit", said.Said[2].Text);
    }

    [Fact]
    public void TheTipNamesTheSonarKeyAsBoundNow()
    {
        Assert.Equal(
            "That murmur is a person nearby; in the settings the sonar can sound only while you hold Z, or LB with X " +
            "on the pad.", SonarTips.Text(SonarKind.People, ModSettings.Defaults));

        file = """{ "keys": { "field": { "sonarKey": "G", "sonarButton": "none" } } }""";
        Assert.Equal(
            "That breeze is an exit nearby; in the settings the sonar can sound only while you hold G.",
            SonarTips.Text(SonarKind.Exits, Current));
    }

    [Fact]
    public void HeldModeSaysTheKeyPlays()
    {
        file = """{ "limits": { "field": { "sonarMode": 2 } } }""";

        Assert.Equal(
            "That shimmer is an object or a pickup nearby; the sonar sounds while you hold Z, or LB with X on the pad.",
            SonarTips.Text(SonarKind.Objects, Current));
    }
}
