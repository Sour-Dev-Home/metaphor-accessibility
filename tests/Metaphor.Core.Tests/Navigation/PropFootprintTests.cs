using System.Numerics;
using System.Text;
using Metaphor.Core.Navigation;

namespace Metaphor.Core.Tests.Navigation;

/// <summary>Props the walk cells leave walkable, blocked on top of them (#2189), over a made-up 8 × 8 tile of 10-unit
/// cells from the origin, floor 0; no game data. Cell (x, y)'s centre is (10x + 5, 10y + 5).</summary>
[Trait("Category", "Unit")]
public sealed class PropFootprintTests
{
    private const int Size = 8;

    private static WalkGraph Graph(float floor = 0) =>
        new(NavMeshFile.Parse(NavBytes.File([NavBytes.Layer.Open(0, 0, Size, floor: floor).Entry()], tileCells: Size, climb: 2))!);

    private static NavCell Cell(int x, int y) => new(0, x, y);

    // A bar across column 4 from row 1 to row 6 (x 40 to 50, z 10 to 70), standing on floor 0.
    private static GroundBox Bar(float yaw = 0, Vector2? half = null) => new(new(45, 40), half ?? new(5, 30), yaw, 0);

    [Fact]
    public void ARouteGoesRoundAPropTheCellsLeaveWalkable()
    {
        var graph = Graph();
        var straight = PathFinder.Path(graph, Cell(0, 4), Cell(7, 4));
        Assert.NotNull(straight);
        Assert.Contains(Cell(4, 4), straight);

        var blocked = PropFootprints.Blocking(graph, [Bar()], margin: 0);
        var path = PathFinder.Path(blocked, Cell(0, 4), Cell(7, 4));

        Assert.NotNull(path);
        Assert.All(Enumerable.Range(1, 6), row => Assert.DoesNotContain(Cell(4, row), path));
        Assert.True(graph.IsWalkable(Cell(4, 4)));
        Assert.False(blocked.IsWalkable(Cell(4, 4)));
    }

    [Fact]
    public void ATurnedFootprintCoversItsTurnedCells()
    {
        // Half sizes (30, 5) turned a quarter turn lie along z, as the bar does.
        var turned = PropFootprints.Blocking(Graph(), [Bar(yaw: 90, half: new(30, 5))], margin: 0);
        var square = PropFootprints.Blocking(Graph(), [Bar(yaw: 0, half: new(30, 5))], margin: 0);

        Assert.False(turned.IsWalkable(Cell(4, 2)));
        Assert.True(turned.IsWalkable(Cell(2, 4)));
        Assert.True(square.IsWalkable(Cell(4, 2)));
        Assert.False(square.IsWalkable(Cell(2, 4)));
    }

    [Fact]
    public void AnEighthTurnFollowsTheRotationMatrix()
    {
        // A long thin box turned 45°: local +x goes to world (cos, −sin), so its ends are at (+, −) and (−, +).
        var box = new GroundBox(new(0, 0), new(30, 2), 45, 0);

        Assert.True(box.Covers(15, -15, 0));
        Assert.True(box.Covers(-15, 15, 0));
        Assert.False(box.Covers(15, 15, 0));
        Assert.Equal(-MathF.Sqrt(0.5f), Vector3.Transform(Vector3.UnitX, Matrix4x4.CreateRotationY(MathF.PI / 4)).Z, 4);
    }

    [Fact]
    public void ANonSolidPropIsIgnored()
    {
        var json = """
            {"format": 1, "field": "f_0151_007", "props": [
              {"id": 0, "name": "obj_000", "solid": true, "y": 0,
               "boxes": [{"at": [45, 40], "half": [5, 30], "yaw": 0}]},
              {"id": 1, "name": "obj_001", "solid": false, "y": 0,
               "boxes": [{"at": [15, 15], "half": [5, 5], "yaw": 0}]}
            ]}
            """;
        var (field, boxes) = PropFootprints.Parse(new MemoryStream(Encoding.UTF8.GetBytes(json)));
        var blocked = PropFootprints.Blocking(Graph(), boxes, margin: 0);

        Assert.Equal("f_0151_007", field);
        Assert.Single(boxes);
        Assert.False(blocked.IsWalkable(Cell(4, 4)));
        Assert.True(blocked.IsWalkable(Cell(1, 1)));
    }

    [Fact]
    public void TheAgentRadiusGrowsTheFootprint()
    {
        // A 10-unit box filling cell (4, 4): the cell beside it has its centre 5 units out, the next 15.
        var box = new GroundBox(new(45, 45), new(5, 5), 0, 0);
        var bare = PropFootprints.Blocking(Graph(), [box], margin: 0);
        var grown = PropFootprints.Blocking(Graph(), [box], margin: 10);

        Assert.True(bare.IsWalkable(Cell(5, 4)));
        Assert.False(grown.IsWalkable(Cell(5, 4)));
        Assert.True(grown.IsWalkable(Cell(6, 4)));
        // The corners are rounded: (5, 5)'s centre is 7.1 units from the corner, (6, 6)'s 21.
        Assert.False(grown.IsWalkable(Cell(5, 5)));
        Assert.True(grown.IsWalkable(Cell(6, 6)));
    }

    [Fact]
    public void APropOnAnotherFloorLeavesThisOneOpen()
    {
        var blocked = PropFootprints.Blocking(Graph(), [Bar() with { Base = 400 }], margin: 0);

        Assert.True(blocked.IsWalkable(Cell(4, 4)));
    }

    [Fact]
    public void AvoidingASpotKeepsThePropsBlocked()
    {
        var blocked = PropFootprints.Blocking(Graph(), [Bar()], margin: 0).Avoiding(new(15, 0, 15), 5);

        Assert.False(blocked.IsWalkable(Cell(4, 4)));
        Assert.False(blocked.IsWalkable(Cell(1, 1)));
    }

    [Fact]
    public async Task TheGraphWithPropsWaitsForThePlainOneAndIsMadeOnce()
    {
        var read = new TaskCompletionSource<WalkGraph?>();
        var graphs = new PropGraphs((_, _) => read.Task, (_, _) => [Bar()]);

        Assert.False(graphs.Load(151, 7)!.IsCompleted);
        read.SetResult(Graph());
        var first = graphs.Load(151, 7)!;

        Assert.Same(first, graphs.Load(151, 7));
        Assert.True(first.IsCompletedSuccessfully);
        Assert.False((await first)!.IsWalkable(Cell(4, 4)));
    }

    [Theory]
    [InlineData(true, RouteOutcome.Found, "around props")]
    [InlineData(true, RouteOutcome.NoPath, "plain props-none")]
    [InlineData(true, RouteOutcome.OffMesh, "plain props-none")]
    [InlineData(true, RouteOutcome.Loading, "around props")]
    [InlineData(false, RouteOutcome.Found, "plain")]
    public void RoutesGoRoundPropsAndFallBackToTheCellsWhenThatFindsNone(bool on, RouteOutcome around, string detail)
    {
        var planner = new PropRoutePlanner(new Fixed(around, "around"), new Fixed(RouteOutcome.Found, "plain"), () => on);

        Assert.Equal(detail, planner.Plan(1, Vector3.Zero, Vector3.One, null, floorKnown: true, floor: null).Detail);
    }

    // The shipped mine data (data/fields/footprints/f_0151_007.json): its 19 props each have a box.
    [Fact]
    public void TheShippedMineFieldHasItsPropsAndAnotherFieldNone()
    {
        Assert.Equal(19, PropFootprints.For(151, 7).Count);
        Assert.Empty(PropFootprints.For(9999, 999));
    }

    [Fact]
    public void BothPlannersGetEveryArgument()
    {
        var around = new Fixed(RouteOutcome.NoPath, "around");
        var plain = new Fixed(RouteOutcome.Found, "plain");
        var floor = new FloorSpan(1, 2);

        new PropRoutePlanner(around, plain, () => true).Plan(7, Vector3.Zero, Vector3.One, Vector3.UnitX, true, floor);

        Assert.All([around, plain], p => Assert.Equal((7, Vector3.UnitX, true, floor), p.Asked));
    }

    private sealed class Fixed(RouteOutcome outcome, string detail) : IRoutePlanner
    {
        public (int?, Vector3?, bool, FloorSpan?) Asked { get; private set; }

        public RoutePlan Plan(int? mapId, Vector3 start, Vector3 target) => new(outcome, [], detail);

        public RoutePlan Plan(int? mapId, Vector3 start, Vector3 target, Vector3? avoid, bool floorKnown, FloorSpan? floor)
        {
            Asked = (mapId, avoid, floorKnown, floor);
            return Plan(mapId, start, target);
        }
    }
}
