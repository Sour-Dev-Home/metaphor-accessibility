namespace Metaphor.Features.Field.Tests;

/// <summary>The sonar leaves out things on another floor (#1710): mark 2 of 2026-12-05 on map 372, player at y 1020, had
/// a door sounding 2380 units above. Positions from that mark, the rest made up.</summary>
[Trait("Category", "Unit")]
public sealed class SonarFloorTests
{
    private static FieldView At(params FieldUnit[] units) => new(584.9f, 1020, 1479.4f, 0, units, MapId: 372);

    private static FieldUnit Thing(FieldKind kind, float x, float y, float z, string id) =>
        new(kind, x, y, z, Id: id);

    private static IEnumerable<string?> Picked(FieldView view, FieldUnit? first = null) =>
        Sonar.Select(view, 4000, perKind: 3, voices: 3, first).Select(unit => unit.Id);

    [Fact]
    public void AThingAboveTheFloorBandIsSilent()
    {
        var view = At(
            Thing(FieldKind.Examinable, 580, 1020 + (float)Sonar.FloorBand + 1, 1400, "above"),
            Thing(FieldKind.Door, 0, 3400, 540, "door-12"),
            Thing(FieldKind.Examinable, 580, 1020 - (float)Sonar.FloorBand - 1, 1400, "below"));

        Assert.Empty(Picked(view));
    }

    [Fact]
    public void AThingOnTheSameFloorStillSounds()
    {
        var view = At(
            Thing(FieldKind.Examinable, 508.2f, 1000, 1363.8f, "object-46"),
            Thing(FieldKind.Door, 0, 3400, 540, "door-12"));

        Assert.Equal(["object-46"], Picked(view));
    }

    [Fact]
    public void AThingPastTheHeightThresholdButWithinTheBandStillSounds()
    {
        Assert.True(Sonar.FloorBand > Nearby.HeightThreshold, "the band keeps #928's pitch shift in use");
        var view = At(Thing(FieldKind.Examinable, 580, 1020 + (float)Nearby.HeightThreshold + 50, 1400, "ledge"));

        Assert.Equal(["ledge"], Picked(view));
    }

    [Fact]
    public void TheExitThatLeadsOnStillSoundsFromAnotherFloor()
    {
        var stairs = Thing(FieldKind.Door, 0, 3400, 540, "lead");

        Assert.Equal(["lead"], Picked(At(), first: stairs));
    }
}
