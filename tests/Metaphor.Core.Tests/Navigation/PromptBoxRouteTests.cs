using System.Numerics;
using System.Text;
using Metaphor.Core.Navigation;

namespace Metaphor.Core.Tests.Navigation;

/// <summary>A target whose own spot no walk reaches is aimed at from inside its prompt box (#2368). A made-up floor of
/// 20-unit cells, 640 across, cut in two by a wall at x 200 to 220; no game data.</summary>
[Trait("Category", "Unit")]
public sealed class PromptBoxRouteTests
{
    private static readonly Vector3 Player = new(50, 0, 310);

    // Nine cells past the wall: further than other goal cells are looked for.
    private static readonly Vector3 Walled = new(410, 0, 310);

    // Reaches from x 150 to 450: over the wall.
    private static readonly PromptBox Over = new(new(300, 0, 310), HalfX: 150, HalfZ: 50, Rise: 300);

    [Fact]
    public void AnUnreachableTargetIsRoutedToTheNearestCellOfItsBoxOnThePlayersSide()
    {
        var plan = Plan(Walled, Over);

        Assert.Equal(RouteOutcome.Found, plan.Outcome);
        Assert.Equal(190, plan.Corners[^1].X);
        Assert.InRange(plan.Corners[^1].Z, 290, 330);
        // The beacon says it is as near as the cells go there.
        Assert.Equal(plan.Corners[^1], plan.Edge);
        Assert.Contains("prompt-box", plan.Detail, StringComparison.Ordinal);
    }

    [Fact]
    public void WithoutABoxThePlanIsAsBefore() => AssertAsBefore(Walled, box: null);

    [Fact]
    public void ABoxWithNoReachableCellChangesNothing() =>
        AssertAsBefore(Walled, new(new(410, 0, 310), HalfX: 100, HalfZ: 50, Rise: 300));

    [Fact]
    public void ABoxThatDoesNotHoldTheTargetChangesNothing() =>
        AssertAsBefore(Walled, new(new(150, 0, 310), HalfX: 100, HalfZ: 50, Rise: 300));

    [Fact]
    public void ABoxOnAnotherFloorThanAKnownTargetChangesNothing() =>
        AssertAsBefore(Walled, Over with { At = new(300, 1000, 310) }, floorKnown: true);

    [Fact]
    public void AReachableTargetIsPlannedAsBefore() => AssertAsBefore(new(150, 0, 310), Over);

    // Off the mesh is no way there either; a fake stands in for the planner that says so.
    [Fact]
    public void ATargetOffTheMeshIsRoutedIntoItsBox()
    {
        var plan = new PromptBoxRoutePlanner(new OffMesh(), [Cells()], _ => [Over]).Plan(1, Player, Walled);

        Assert.Equal((RouteOutcome.Found, 190f), (plan.Outcome, plan.Corners[^1].X));
    }

    // The box's far side of the first wall is nearer the target and reached over a gap; the player's own side wins.
    [Fact]
    public void ACellOfThePlayersOwnAreaComesBeforeANearerOneOverAGap()
    {
        var links = FieldLinks.Parse(new MemoryStream(Encoding.UTF8.GetBytes(
            """{"fields":[{"field":"x","gaps":[{"start":[190,0,50],"end":[230,0,50],"crossable":true}]}]}""")))["x"];
        var cells = Cells(links, 10, 15);

        var plan = new PromptBoxRoutePlanner(cells, [cells], _ => [Over]).Plan(1, Player, Walled);

        Assert.Equal((RouteOutcome.Found, 190f), (plan.Outcome, plan.Corners[^1].X));
    }

    // As the props' graph before the file's cells: the first planner to reach the box is taken.
    [Fact]
    public void TheFirstPlannerToReachTheBoxPlansIntoIt()
    {
        var nearer = Cells(null, 8);
        var plain = Cells();

        var first = new PromptBoxRoutePlanner(plain, [nearer, plain], _ => [Over]).Plan(1, Player, Walled);
        var second = new PromptBoxRoutePlanner(plain, [Cells(null, 7), plain], _ => [Over with { At = new(330, 0, 310), HalfX = 160 }])
            .Plan(1, Player, Walled);

        Assert.Equal(150, first.Corners[^1].X);
        Assert.Equal(190, second.Corners[^1].X);
    }

    // Going round a spot (#1755) that cuts the only way to a reachable target changes nothing.
    [Fact]
    public void ATargetCutOffOnlyByASpotToAvoidIsPlannedAsBefore()
    {
        // A corridor 100 wide, x 0 to 100, which the spot fills.
        var cells = Cells(null, 5);
        var target = new Vector3(50, 0, 510);
        var avoid = new Vector3(50, 0, 410);
        var before = cells.Plan(1, Player, target, avoid);

        var plan = new PromptBoxRoutePlanner(cells, [cells], _ => [new(target, HalfX: 150, HalfZ: 450, Rise: 300)])
            .Plan(1, Player, target, avoid);

        Assert.Equal(RouteOutcome.Found, cells.Plan(1, Player, target).Outcome);
        Assert.Equal(RouteOutcome.NoPath, before.Outcome);
        Assert.Equal((before.Outcome, before.Detail), (plan.Outcome, plan.Detail));
    }

    [Fact]
    public void TheShippedFieldsHavePromptBoxes()
    {
        Assert.NotEmpty(PromptBoxes.ForMap(5));
        Assert.Empty(PromptBoxes.ForMap(-1));
    }

    private sealed class OffMesh : IRoutePlanner
    {
        public RoutePlan Plan(int? mapId, Vector3 start, Vector3 target) =>
            RoutePlan.Failed(RouteOutcome.OffMesh, "goal=none");
    }

    [Fact]
    public void ATurnedBoxHoldsByItsTurnedSides()
    {
        var box = new PromptBox(Vector3.Zero, HalfX: 100, HalfZ: 10, Rise: 300, TurnDegrees: 90);

        Assert.True(box.Holds(new(0, 0, 90)));
        Assert.False(box.Holds(new(90, 0, 0)));
    }

    [Fact]
    public void OnlyTheKind2VolumesOfAFieldAreItsPromptBoxes()
    {
        var fields = PromptBoxes.Parse(new MemoryStream(Encoding.UTF8.GetBytes(
            """
            {"fields":[{"field":"x","maps":[7],"volumes":[
              {"kind":2,"at":[1,2,3],"size":[200,100,500],"turn":45},
              {"kind":1,"at":[4,5,6],"size":[200,100,100],"turn":0},
              {"kind":null,"at":[4,5,6],"size":[200,100,100]},
              {"kind":2,"at":[4,5],"size":[200,100,100]},
              {"kind":2,"at":[7,8,9],"size":[20,40,10]}]}]}
            """)));

        Assert.Equal(
            [new PromptBox(new(1, 2, 3), 100, 50, 500, 45), new PromptBox(new(7, 8, 9), 10, 20, 300)],
            fields[7]);
    }

    private static void AssertAsBefore(Vector3 target, PromptBox? box, bool floorKnown = false)
    {
        var plan = Plan(target, box, floorKnown);
        var before = Cells().Plan(1, Player, target, null, floorKnown);

        Assert.Equal((before.Outcome, before.Edge, before.Detail), (plan.Outcome, plan.Edge, plan.Detail));
        Assert.Equal(before.Corners, plan.Corners);
    }

    private static RoutePlan Plan(Vector3 target, PromptBox? box, bool floorKnown = false)
    {
        var cells = Cells();
        return new PromptBoxRoutePlanner(cells, [cells], _ => box is { } one ? [one] : [])
            .Plan(1, Player, target, null, floorKnown);
    }

    private static NavRoutePlanner Cells() => Cells(null, 10);

    // The floor with a wall down each of the given columns.
    private static NavRoutePlanner Cells(FieldLinks? links, params int[] walls)
    {
        var floor = walls.Aggregate(NavBytes.Layer.Open(0, 0, 32, 20),
            (open, wall) => Enumerable.Range(0, 32).Aggregate(open, (layer, y) => layer.Blocked(wall, y)));
        var graph = new WalkGraph(NavMeshFile.Parse(NavBytes.File([floor.Entry()], cellSize: 20, tileCells: 32, climb: 50))!);
        return new NavRoutePlanner(map => (0, map), (_, _) => Task.FromResult<WalkGraph?>(graph), (_, _) => links);
    }
}
