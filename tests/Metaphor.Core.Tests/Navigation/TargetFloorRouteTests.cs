using System.Numerics;
using System.Text;
using Metaphor.Core.Navigation;

namespace Metaphor.Core.Tests.Navigation;

/// <summary>A target past the cells' edge whose floor is known (#2102): map 167's marker stands past its upper floor's edge,
/// 2,400 up, over the lower floor the player arrives on, and the route ended at the lower floor's edge under it (game build
/// 548ddc95). A made-up mesh of 20-unit cells: one floor 1,000 over another, and spots that jump between; no game data.
/// </summary>
[Trait("Category", "Unit")]
public sealed class TargetFloorRouteTests
{
    private static readonly Vector3 Below = new(250, 0, 250);
    private static readonly Vector3 Above = new(250, 1000, 250);

    // Further past the west edge than a goal is looked for.
    private static readonly Vector3 Marker = new(-900, 700, 170);
    private static readonly FloorSpan Upper = new(700, float.PositiveInfinity);
    private static readonly FloorSpan Lower = new(float.NegativeInfinity, 700);

    private static readonly string Up = Row(new(290, 0, 50), new(290, 1000, 110), kind: 1);
    private static readonly string Down = Row(new(290, 1000, 110), new(290, 0, 50), kind: 2);

    [Fact]
    public void ATargetPastTheUpperFloorsEdgeIsLedToOnThatFloor()
    {
        var plan = Plan(Up + "," + Down, Below, Upper);

        Assert.Equal((RouteOutcome.Found, CrossingKind.JumpUp), (plan.Outcome, Assert.Single(plan.Crossings).Kind));
        Assert.Equal(new Vector3(10, 1000, 170), plan.Edge);
        Assert.Equal(Marker, plan.Corners[^1]);
    }

    [Fact]
    public void ATargetPastTheLowerFloorsEdgeIsLedDownTo()
    {
        var plan = Plan(Up + "," + Down, Above, Lower);

        Assert.Equal(CrossingKind.JumpDown, Assert.Single(plan.Crossings).Kind);
        Assert.Equal(new Vector3(10, 0, 170), plan.Edge);
    }

    // On the target's floor already, or with its floor not known, the plan is what it was.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OtherwiseThePlanIsAsBefore(bool floorKnown)
    {
        var start = floorKnown ? Above : Below;
        var plan = Plan(Up + "," + Down, start, floorKnown ? Upper : null);
        var before = Plan("", start, null);

        Assert.Equal((before.Outcome, before.Edge, before.Detail), (plan.Outcome, plan.Edge, plan.Detail));
        Assert.Equal(before.Corners, plan.Corners);
        Assert.Empty(plan.Crossings);
    }

    // Stuck on the way to the spot (#1755): around the place, still up.
    [Fact]
    public void GoingAroundAPlaceStillLeadsToItsFloor() =>
        Assert.Single(Plan(Up, Below, Upper, avoid: new(150, 0, 150)).Crossings);

    // The place cuts off the spot: no path, and not the way back to the edge under the target.
    [Fact]
    public void WhenAPlaceCutsOffTheWayUpItIsNotLedToTheWrongFloorsEdge()
    {
        // Two tiles below, with a wall across the first but for one cell, and the spot past it.
        var walled = Enumerable.Range(0, 16).Where(y => y != 8).Aggregate(NavBytes.Layer.Open(0, 0, 16, 20), (layer, y) => layer.Blocked(8, y));
        var mesh = new WalkGraph(NavMeshFile.Parse(NavBytes.File(
            [walled.Entry(), NavBytes.Layer.Open(1, 0, 16, 20).Entry(), NavBytes.Layer.Open(0, 0, 16, 20, floor: 1000, layer: 1).Entry()],
            cellSize: 20, tileCells: 16, climb: 50))!);
        var up = Row(new(610, 0, 50), new(290, 1000, 110), kind: 1);
        var start = new Vector3(50, 0, 170);

        Assert.Single(Plan(up, start, Upper, mesh: mesh).Crossings);
        Assert.Equal(RouteOutcome.NoPath, Plan(up, start, Upper, avoid: new(170, 0, 170), mesh: mesh).Outcome);
    }

    [Fact]
    public void WithTheCrossingsOffTheFloorChangesNothing()
    {
        var off = new NavRoutePlanner(map => (0, map), (_, _) => Task.FromResult<WalkGraph?>(Mesh()));

        Assert.Equal(off.Plan(1, Below, Marker).Detail, off.Plan(1, Below, Marker, null, floorKnown: false, Upper).Detail);
    }

    // The upper floor ends 40 cells short of where the lower one does: too far off to be where the target is.
    [Fact]
    public void AFloorThatEndsFarFromTheTargetIsNotLedTo()
    {
        var far = new WalkGraph(NavMeshFile.Parse(NavBytes.File(
            [.. Enumerable.Range(0, 4).Select(x => NavBytes.Layer.Open(x, 0, 16, 20).Entry()),
                NavBytes.Layer.Open(3, 0, 16, 20, floor: 1000, layer: 1).Entry()],
            cellSize: 20, tileCells: 16, climb: 50))!);
        var up = Row(new(1000, 0, 50), new(1000, 1000, 110), kind: 1);

        Assert.Empty(Plan(up, Below, Upper, mesh: far).Crossings);
        Assert.Equal(new Vector3(10, 0, 170), Plan(up, Below, Upper, mesh: far).Edge);
    }

    // A spot goes one way: one that only leads down is no way up, and the edge under the target stays the route's end.
    [Fact]
    public void WithNoSpotUpThePlanIsAsBefore() =>
        Assert.Equal(Plan("", Below, null).Detail, Plan(Down, Below, Upper).Detail);

    private static RoutePlan Plan(string rows, Vector3 start, FloorSpan? floor, Vector3? avoid = null, WalkGraph? mesh = null) => new NavRoutePlanner(
        map => (0, map), (_, _) => Task.FromResult<WalkGraph?>(mesh ?? Mesh()), crossings: (_, _) => Links(rows))
        .Plan(1, start, Marker, avoid, floorKnown: false, floor);

    private static FieldLinks Links(string rows) => FieldLinks.Parse(new MemoryStream(Encoding.UTF8.GetBytes(
        $$"""{"fields":[{"field":"x","gaps":[],"crossings":[{{rows}}]}]}""")))["x"];

    private static string Row(Vector3 at, Vector3 land, int kind) =>
        $$"""{"at":[{{at.X}},{{at.Y}},{{at.Z}}],"size":[300,300,300],"land":[{{land.X}},{{land.Y}},{{land.Z}}],"kind":{{kind}},"flag":null}""";

    private static WalkGraph Mesh() => new(NavMeshFile.Parse(NavBytes.File(
        [NavBytes.Layer.Open(0, 0, 16, 20).Entry(), NavBytes.Layer.Open(0, 0, 16, 20, floor: 1000, layer: 1).Entry()],
        cellSize: 20, tileCells: 16, climb: 50))!);
}
