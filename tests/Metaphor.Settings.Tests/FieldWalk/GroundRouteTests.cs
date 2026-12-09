namespace Metaphor.Settings.Tests.FieldWalk;

/// <summary>The scripted route's search (#1871, #1880's review): it tells floors over the same ground apart, and it
/// stops at the goal or its cell budget rather than searching the whole map.</summary>
[Trait("Category", "Unit")]
public sealed class GroundRouteTests
{
    // A lower floor and an upper floor 300 above it over the same square, joined by a ramp along the square's east
    // side that rises from z 0 to z 1,000.
    private static readonly WorldMap TwoFloors = new(
        1, "Two Floors", 9001, 1,
        [
            new Ground(0, 0, 1000, 1000, 0),
            new Ground(0, 0, 1000, 1000, 300),
            new Ground(1000, 0, 1200, 1000, 0, YAtMaxZ: 300),
        ],
        []);

    [Fact]
    public void ARouteToTheFloorAboveClimbsTheRampAndArrivesUpThere()
    {
        var search = GroundRoute.Search(TwoFloors, 500, 0, 500, 500, 500, toY: 300);

        Assert.NotNull(search.Route);
        var (x, z) = search.Route[^1];
        Assert.Equal(300, TwoFloors.GroundAt(x, z, 300, FakeFieldGame.Climb));
        // Up the ramp: east of the square on the way.
        Assert.Contains(search.Route, point => point.X > 1000);
    }

    [Fact]
    public void ARouteOnTheSameFloorStaysOnIt()
    {
        var search = GroundRoute.Search(TwoFloors, 100, 0, 100, 900, 900, toY: 0);

        Assert.NotNull(search.Route);
        Assert.DoesNotContain(search.Route, point => point.X > 1000);
    }

    [Fact]
    public void ANearGoalOnAHugeMapIsFoundWithoutSearchingTheWholeMap()
    {
        var huge = new WorldMap(1, "Plain", 9001, 1, [new Ground(-100_000, -100_000, 100_000, 100_000, 0)], []);

        var search = GroundRoute.Search(huge, 0, 0, 0, 1000, 0);

        Assert.NotNull(search.Route);
        Assert.InRange(search.Visited, 1, 5_000);
    }

    [Fact]
    public void AnUnreachableGoalStopsAtTheCellBudget()
    {
        var island = new WorldMap(
            1, "Island", 9001, 1,
            [new Ground(-100_000, -100_000, 100_000, 100_000, 0), new Ground(200_000, 0, 201_000, 1000, 0)], []);

        var search = GroundRoute.Search(island, 0, 0, 0, 200_500, 500, maxCells: 20_000);

        Assert.Null(search.Route);
        Assert.InRange(search.Visited, 20_000, 20_100);
    }
}
