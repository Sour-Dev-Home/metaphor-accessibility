using System.Numerics;
using Metaphor.Core.Navigation;

namespace Metaphor.Core.Tests.Navigation;

/// <summary>The shipped chapter 1 data's placed doors (#1619, docs/findings/field-door-positions-static.md): the three
/// doors a session logged in memory stand where the data puts them.</summary>
[Trait("Category", "Unit")]
public sealed class FieldDoorsTests
{
    [Theory]
    [InlineData(138, 600, 0, 123.4f, false, 138)]
    // The district doors' scripts load the shops through DOOR_MAP_CHANGE (#1862): Lycaon's (28) and the barracks (26).
    [InlineData(1, -2916.2f, 21, 9513.4f, true, 28)]
    [InlineData(3, -20200.7f, 264, 37434.3f, true, 26)]
    public void LoggedDoorsArePlaced(int map, float x, float y, float z, bool labelled, int? to)
    {
        var door = FieldLinks.ForMap(map)?.DoorAt(new Vector3(x, y, z), 1);

        Assert.NotNull(door);
        Assert.Equal((labelled, to), (door.Value.Label is not null, door.Value.ToMap));
    }

    [Fact]
    // The fort's door down to the camp loads map 374 through its script's own wrapper of the map call (#1862).
    public void APlacedDoorCarriesItsScriptName() =>
        Assert.Contains(FieldLinks.For(150, 2)!.Doors, door => door is { Name: "door_0013", At.X: -10887.6f, ToMap: 374 });

    [Theory]
    // The shops' doors back out to the district are shipped (#1867): the weapon shop's and the general store's.
    [InlineData(3, "WEAPON01_KING02", 291f, 81f)]
    [InlineData(5, "GENERAL01_KING02", -306f, 194.6f)]
    public void AShopsDoorOutIsShipped(int shop, string name, float x, float z) =>
        Assert.Contains(FieldLinks.For(11, shop)!.Doors, door => door is { At.Y: 0f, ToMap: 2 } &&
            door.Name == name && door.At.X == x && door.At.Z == z);

    [Fact]
    public void NoDoorFarFromAnyIsFound() =>
        Assert.Null(FieldLinks.ForMap(138)!.DoorAt(new Vector3(0, 0, 0), 50));
}
