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
    [InlineData(1, -2916.2f, 21, 9513.4f, true, null)]
    [InlineData(3, -20200.7f, 264, 37434.3f, true, null)]
    public void LoggedDoorsArePlaced(int map, float x, float y, float z, bool labelled, int? to)
    {
        var door = FieldLinks.ForMap(map)?.DoorAt(new Vector3(x, y, z), 1);

        Assert.NotNull(door);
        Assert.Equal((labelled, to), (door.Value.Label is not null, door.Value.ToMap));
    }

    [Fact]
    public void APlacedDoorCarriesItsScriptName() =>
        Assert.Contains(FieldLinks.For(150, 2)!.Doors, door => door is { Name: "door_0013", At.X: -10887.6f, ToMap: null });

    [Fact]
    public void NoDoorFarFromAnyIsFound() =>
        Assert.Null(FieldLinks.ForMap(138)!.DoorAt(new Vector3(0, 0, 0), 50));
}
