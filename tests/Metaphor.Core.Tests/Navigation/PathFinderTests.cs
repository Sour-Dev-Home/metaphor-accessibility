using System.Numerics;
using System.Text;
using Metaphor.Core.Navigation;

namespace Metaphor.Core.Tests.Navigation;

/// <summary>Paths over made-up tile sets (#690): A* around a wall, through a doorway, under a climb limit, none, and the
/// corners a path is cut to. 8 × 8 tiles of 10-unit cells from the origin, one-unit height steps and a climb of 2; no
/// game data.</summary>
[Trait("Category", "Unit")]
public sealed class PathFinderTests
{
    private const int Size = 8;

    private static NavBytes.Layer Open(int tx = 0) => NavBytes.Layer.Open(tx, 0, Size);

    private static WalkGraph Graph(params NavBytes.Layer[] layers) =>
        new(NavMeshFile.Parse(NavBytes.File(layers.Select(l => l.Entry()), tileCells: Size, climb: 2))!);

    // A wall along column x, with gaps at the rows given.
    private static NavBytes.Layer Wall(NavBytes.Layer layer, int x, params int[] gaps)
    {
        for (var y = 0; y < Size; y++)
        {
            if (!gaps.Contains(y))
            {
                layer = layer.Blocked(x, y);
            }
        }
        return layer;
    }

    private static NavCell Cell(int x, int y, int tile = 0) => new(tile, x, y);

    private static void AssertSteps(WalkGraph graph, IReadOnlyList<NavCell> path)
    {
        Assert.All(path, cell => Assert.True(graph.IsWalkable(cell)));
        for (var i = 1; i < path.Count; i++)
        {
            var (c0, r0) = graph.GridCell(path[i - 1]);
            var (c1, r1) = graph.GridCell(path[i]);
            Assert.Equal(1, Math.Max(Math.Abs(c1 - c0), Math.Abs(r1 - r0)));
        }
    }

    // #1755: a spot the player is stuck at is left out, so the path and its corners go around it.
    [Fact]
    public void AvoidingASpotLeavesItsCellsOutAndTheWayGoesAround()
    {
        var graph = Graph(Open());
        var centre = graph.Centre(Cell(4, 4));
        var around = graph.Avoiding(centre, 15);

        Assert.True(graph.IsWalkable(Cell(4, 4)));
        Assert.False(around.IsWalkable(Cell(4, 4)));
        Assert.False(around.IsWalkable(Cell(5, 4)));
        Assert.True(around.IsWalkable(Cell(6, 4)));
        var path = PathFinder.Path(around, Cell(0, 4), Cell(7, 4));
        Assert.NotNull(path);
        Assert.DoesNotContain(Cell(4, 4), path);
        Assert.All(PathFinder.Corners(around, path).Select(cell => around.Centre(cell)), corner => Assert.True(
            Vector2.Distance(new(corner.X, corner.Z), new(centre.X, centre.Z)) > 15));
    }

    [Fact]
    public void AnOpenFloorIsCrossedDiagonally()
    {
        var graph = Graph(Open());

        var path = PathFinder.Path(graph, Cell(0, 0), Cell(5, 5));

        Assert.NotNull(path);
        Assert.Equal(6, path.Count);
        AssertSteps(graph, path);
        Assert.Equal([Cell(5, 5)], PathFinder.Corners(graph, path));
    }

    [Fact]
    public void ADiagonalNeverCutsAWallsCorner()
    {
        var graph = Graph(Open().Blocked(1, 0));

        var path = PathFinder.Path(graph, Cell(0, 0), Cell(1, 1));

        Assert.Equal([Cell(0, 0), Cell(0, 1), Cell(1, 1)], path);
        Assert.False(PathFinder.Clear(graph, Cell(0, 0), Cell(1, 1)));
    }

    [Fact]
    public void APathGoesAroundAWall()
    {
        var graph = Graph(Wall(Open(), 4, gaps: 7));

        var path = PathFinder.Path(graph, Cell(1, 1), Cell(6, 1));

        Assert.NotNull(path);
        AssertSteps(graph, path);
        Assert.Contains(Cell(4, 7), path);
        Assert.False(PathFinder.Clear(graph, Cell(1, 1), Cell(6, 1)));
        var corners = PathFinder.Corners(graph, path);
        Assert.Equal(Cell(6, 1), corners[^1]);
        Assert.InRange(corners.Count, 2, 4);
        Assert.All(corners.Zip(new[] { Cell(1, 1) }.Concat(corners)),
            leg => Assert.True(PathFinder.Clear(graph, leg.Second, leg.First)));
    }

    [Fact]
    public void APathGoesThroughADoorway()
    {
        var graph = Graph(Wall(Open(), 4, gaps: 3));

        var path = PathFinder.Path(graph, Cell(1, 6), Cell(7, 6));

        Assert.NotNull(path);
        AssertSteps(graph, path);
        Assert.Contains(Cell(4, 3), path);
    }

    [Fact]
    public void APathCrossesTheTileEdge()
    {
        var graph = Graph(Open(), Open(tx: 1));

        var path = PathFinder.Path(graph, Cell(6, 2), Cell(1, 2, tile: 1));

        Assert.NotNull(path);
        Assert.Equal(4, path.Count);
        Assert.True(PathFinder.Clear(graph, Cell(6, 2), Cell(1, 2, tile: 1)));
    }

    [Fact]
    public void AStepHigherThanTheClimbIsNotTaken()
    {
        // Column 4 is a ledge 5 high, linked by the bits; only row 2's cell, 2 high, is within the climb.
        var heights = new byte[Size * Size];
        for (var y = 0; y < Size; y++)
        {
            heights[4 + (y * Size)] = (byte)(y == 2 ? 2 : 5);
        }
        var graph = Graph(Open() with { Heights = heights });

        var path = PathFinder.Path(graph, Cell(1, 6), Cell(7, 6));

        Assert.NotNull(path);
        Assert.Contains(Cell(4, 2), path);
        Assert.Null(PathFinder.Path(graph, Cell(1, 6), Cell(7, 6), climb: 1));
        Assert.Contains(Cell(4, 6), PathFinder.Path(graph, Cell(1, 6), Cell(7, 6), climb: 5) ?? []);
    }

    [Fact]
    public void AClosedWallHasNoPath()
    {
        var graph = Graph(Wall(Open(), 4));

        Assert.Null(PathFinder.Path(graph, Cell(1, 1), Cell(6, 1)));
        Assert.Null(PathFinder.Path(graph, Cell(1, 1), Cell(4, 1)));
    }

    [Fact]
    public void TheSearchGivesUpAtItsBound()
    {
        var graph = Graph(Open());

        Assert.Null(PathFinder.Path(graph, Cell(0, 0), Cell(7, 7), maxVisited: 3));
    }

    [Fact]
    public void APathOfOneCellHasNoCorners()
    {
        var graph = Graph(Open());

        Assert.Equal([Cell(2, 2)], PathFinder.Path(graph, Cell(2, 2), Cell(2, 2)));
        Assert.Empty(PathFinder.Corners(graph, [Cell(2, 2)]));
    }

    [Fact]
    public void ThePlannerEndsTheRouteAtTheTarget()
    {
        var graph = Graph(Wall(Open(), 4, gaps: 7));
        var planner = new NavRoutePlanner(Files, (_, _) => Task.FromResult<WalkGraph?>(graph));
        var target = new Vector3(66, 0, 13);

        var plan = planner.Plan(12, new(15, 0, 15), target);

        Assert.Equal(RouteOutcome.Found, plan.Outcome);
        Assert.Equal(target, plan.Corners[^1]);
        Assert.True(plan.Corners.Count >= 2);
        Assert.Contains("map=12 file=f_0000_012", plan.Detail, StringComparison.Ordinal);
        Assert.Contains("cell=0:1,1", plan.Detail, StringComparison.Ordinal);
    }

    [Fact]
    public void ThePlannerSaysWhyThereIsNoRoute()
    {
        // Three blocked columns: the far side is more than the retry radius from any cell on the player's side.
        var walled = Graph(Wall(Wall(Wall(Open(), 2), 3), 4));
        var pending = new TaskCompletionSource<WalkGraph?>();
        var from = new Vector3(15, 0, 15);
        var to = new Vector3(75, 0, 15);

        Assert.Equal(RouteOutcome.NoNavMesh, Planner(walled).Plan(null, from, to).Outcome);
        Assert.Equal(RouteOutcome.NoNavMesh, Planner(null).Plan(12, from, to).Outcome);
        Assert.Equal(RouteOutcome.NoNavMesh,
            new NavRoutePlanner(Files, (_, _) => null).Plan(12, from, to).Outcome);
        Assert.Equal(RouteOutcome.Loading,
            new NavRoutePlanner(Files, (_, _) => pending.Task).Plan(12, from, to).Outcome);
        Assert.Equal(RouteOutcome.OffMesh, Planner(walled).Plan(12, new(5000, 0, 5000), to).Outcome);
        Assert.Equal(RouteOutcome.NoPath, Planner(walled).Plan(12, from, to).Outcome);
    }

    [Fact]
    public void ATargetInAWallGetsAGoalOnThePlayersSide()
    {
        // #918: the door's own cell is blocked and its nearest walkable cell is across the wall, unreachable.
        var graph = Graph(Wall(Open(), 4));

        var plan = Planner(graph).Plan(12, new(15, 0, 15), new(48, 0, 15));

        Assert.Equal(RouteOutcome.Found, plan.Outcome);
        Assert.Contains("goal=0:3,1", plan.Detail, StringComparison.Ordinal);
        Assert.Equal(new Vector3(48, 0, 15), plan.Corners[^1]);
    }

    [Fact]
    public void ATargetOnARaisedFloorGetsAGoalAtItsOwnHeight()
    {
        // #919: a ramp up to a plateau, the target 16 cells from any cell near the player's height, and the target
        // taking the player's height (0), as the guide gives it.
        var ramp = Open() with { Heights = [.. Enumerable.Range(0, Size * Size).Select(i => (byte)((i % Size) * 2))] };
        var graph = Graph(ramp, Open(1) with { Min = new(Size * 10, 16, 0) }, Open(2) with { Min = new(Size * 20, 16, 0) });

        var plan = Planner(graph).Plan(12, new(15, 0, 15), new(235, 0, 15));

        Assert.Equal(RouteOutcome.Found, plan.Outcome);
        Assert.Contains("goalY=16", plan.Detail, StringComparison.Ordinal);
    }

    // #1580, by ear 2026-12-04 (game build 548ddc95): on the f_0150_001 cliff the player's cell was a one-cell island
    // beside the main area, and every goal failed from it.
    [Fact]
    public void AStartOnAnIslandTakesTheAreaBesideIt()
    {
        var layer = Open();
        foreach (var (x, y) in new[] { (0, 0), (1, 0), (2, 0), (0, 1), (2, 1), (0, 2), (1, 2), (2, 2) })
        {
            layer = layer.Blocked(x, y);
        }

        var plan = Planner(Graph(layer)).Plan(12, new(15, 0, 15), new(65, 0, 65));

        Assert.Equal(RouteOutcome.Found, plan.Outcome);
        Assert.DoesNotContain("cell=0:1,1", plan.Detail, StringComparison.Ordinal);
    }

    // #1580: the f_0150_002 fort's stairs are missing from the cells, a 12-cell gap where the floor rises 117 units.
    // A gap where the floor rises more than the climb, no steeper than 45°, is crossed as a straight leg.
    [Fact]
    public void AGapWhereTheFloorRisesIsBridged()
    {
        var heights = new byte[Size * Size];
        for (var y = 0; y < Size; y++)
        {
            heights[6 + (y * Size)] = 6;
            heights[7 + (y * Size)] = 6;
        }
        var stairs = Wall(Wall(Wall(Open() with { Heights = heights }, 3), 4), 5);
        var target = new Vector3(75, 6, 15);

        var plan = Planner(Graph(stairs)).Plan(12, new(15, 0, 15), target);

        Assert.Equal(RouteOutcome.Found, plan.Outcome);
        Assert.Contains("bridge=0:2,", plan.Detail, StringComparison.Ordinal);
        Assert.Contains(plan.Corners, corner => corner.X > 60 && corner.Y == 6 && corner != target);
        Assert.Equal(target, plan.Corners[^1]);
    }

    // A rise steeper than 45° across the gap is a cliff face or a ledge above, not stairs: no bridge.
    [Fact]
    public void AGapSteeperThan45DegreesIsNotBridged()
    {
        var heights = new byte[Size * Size];
        for (var y = 0; y < Size; y++)
        {
            heights[6 + (y * Size)] = 120;
            heights[7 + (y * Size)] = 120;
        }
        var cliff = Wall(Wall(Wall(Open() with { Heights = heights }, 3), 4), 5);

        var plan = Planner(Graph(cliff)).Plan(12, new(15, 0, 15), new(75, 120, 15));

        Assert.Equal(RouteOutcome.NoPath, plan.Outcome);
    }

    // #1580: f_0150_004's marker lies 1280 units past the map's edge, beyond any goal radius: the route goes to the
    // edge on the way to it instead of finding no goal.
    [Fact]
    public void ATargetPastTheEdgeOfTheMeshGetsAGoalOnTheWayToIt()
    {
        var plan = Planner(Graph(Open())).Plan(12, new(15, 0, 15), new(600, 0, 15));

        Assert.Equal(RouteOutcome.Found, plan.Outcome);
        Assert.Contains("goal=0:7,", plan.Detail, StringComparison.Ordinal);
    }

    // #1871: on f_0001_002 (row 9, game build 548ddc95) the inn's marker lies inside the building, past any goal
    // radius, and the straight line to it runs over roofs (islands) up to a wall beside the player: the edge goal
    // snapped there, 8,000 units short, while the street round the wall leads to within 1,300 of it. Here the line from
    // the target runs over an island (tile 1, rows 6 and 7) to the player's row; the player's area reaches nearer the
    // target round the island, along tile 1's lower rows.
    [Fact]
    public void ATargetPastTheEdgeGetsThePlayersAreasCellNearestIt()
    {
        var island = Open(1);
        for (var x = 0; x < Size; x++)
        {
            island = island.Blocked(x, 5);
        }
        island = island.Blocked(0, 6).Blocked(0, 7);

        var plan = Planner(Graph(Open(), island)).Plan(12, new(15, 0, 75), new(300, 0, 75));

        Assert.Equal(RouteOutcome.Found, plan.Outcome);
        Assert.True(plan.Detail.Contains("goal=1:15,4", StringComparison.Ordinal), plan.Detail);
    }

    // #1871 row 9: the plan names the edge goal's cell, where the beacon says the player is as near as the cells go, and
    // still ends at the target, for an exit past the edge; a target on the cells has none.
    [Fact]
    public void AnEdgeGoalsPlanNamesItsCellAndStillEndsAtTheTarget()
    {
        var island = Open(1);
        for (var x = 0; x < Size; x++)
        {
            island = island.Blocked(x, 5);
        }
        island = island.Blocked(0, 6).Blocked(0, 7);
        var planner = Planner(Graph(Open(), island));
        var target = new Vector3(300, 0, 75);

        var edge = planner.Plan(12, new(15, 0, 75), target);
        var onCells = planner.Plan(12, new(15, 0, 75), new(135, 0, 15));

        Assert.Equal(target, edge.Corners[^1]);
        Assert.NotNull(edge.Edge);
        Assert.True(Vector2.Distance(new(edge.Edge.Value.X, edge.Edge.Value.Z), new(target.X, target.Z)) > 100, $"{edge.Edge}");
        Assert.Equal(RouteOutcome.Found, onCells.Outcome);
        Assert.Null(onCells.Edge);
    }

    // #2482: on map 189 (flag 0x3c3d, game build 548ddc95) the goal found from the area the walk starts in was kept once
    // the player was over the gap into the next, which goes thousands of units nearer the target: the walk was led to
    // the wrong edge and lost. Here area 0 ends at column 7 and area 1, past the gap at column 8, at column 15.
    [Fact]
    public void PastTheEdgeTheGoalIsLookedForAgainFromTheNextAreaThePlayerComesInto()
    {
        const string Json = """{"fields":[{"field":"x","gaps":[{"start":[75,0,15],"end":[95,0,15],"crossable":true},{"start":[95,0,15],"end":[75,0,15],"crossable":true}]}]}""";
        var links = FieldLinks.Parse(new MemoryStream(Encoding.UTF8.GetBytes(Json)))["x"];
        var graph = Graph(Open(), Wall(Open(1), 0));
        var planner = new NavRoutePlanner(Files, (_, _) => Task.FromResult<WalkGraph?>(graph), (_, _) => links);
        var target = new Vector3(600, 0, 15);

        var before = planner.Plan(12, new(15, 0, 15), target);
        var over = planner.Plan(12, new(95, 0, 15), target);

        Assert.True(before.Detail.Contains("goal=0:7,1", StringComparison.Ordinal), before.Detail);
        Assert.True(over.Detail.Contains("goal=1:15,1", StringComparison.Ordinal), over.Detail);
        Assert.Equal(RouteOutcome.Found, over.Outcome);
    }

    // A replan from a start island (NavGaps.MaxStartIsland) inside the area keeps that area's goal, as the player leaves
    // the island for it: looked for from the island there is none on this small mesh.
    [Fact]
    public void PastTheEdgeAReplanFromAStartIslandKeepsTheGoal()
    {
        var layer = Open();
        foreach (var (x, y) in new[] { (0, 0), (1, 0), (2, 0), (0, 1), (2, 1), (0, 2), (1, 2), (2, 2) })
        {
            layer = layer.Blocked(x, y);
        }
        var planner = Planner(Graph(layer));
        var target = new Vector3(600, 0, 15);

        var before = planner.Plan(12, new(45, 0, 15), target);
        var island = planner.Plan(12, new(15, 0, 15), target);

        Assert.NotNull(before.Edge);
        Assert.Equal(RouteOutcome.Found, island.Outcome);
        Assert.Equal(before.Edge, island.Edge);
    }

    // The nearest cell of the player's own area isn't taken from a start island: that would leave the player on it.
    [Fact]
    public void AStartOnAnIslandStillLeavesItForATargetPastTheEdge()
    {
        var layer = Open();
        foreach (var (x, y) in new[] { (0, 0), (1, 0), (2, 0), (0, 1), (2, 1), (0, 2), (1, 2), (2, 2) })
        {
            layer = layer.Blocked(x, y);
        }

        var plan = Planner(Graph(layer)).Plan(12, new(15, 0, 15), new(600, 0, 15));

        // On this small mesh the main area counts as an island too, so the line walk finds no goal either; on a real
        // map's main area (past NavGaps.MaxBridgeArea cells) it does.
        Assert.False(plan.Detail.Contains("goal=0:1,1", StringComparison.Ordinal), plan.Detail);
    }

    [Fact]
    public void AMapWithNoFileHasNoNavMesh()
    {
        var plan = new NavRoutePlanner(_ => null, (_, _) => Task.FromResult<WalkGraph?>(Graph(Open())))
            .Plan(12, new(15, 0, 15), new(65, 0, 15));

        Assert.Equal(RouteOutcome.NoNavMesh, plan.Outcome);
        Assert.Equal("map=12 file=none", plan.Detail);
    }

    // A made-up map table: map 12's file is f_0000_012.
    private static (int A, int B)? Files(int mapId) => (0, mapId);

    private static NavRoutePlanner Planner(WalkGraph? graph) =>
        new(Files, (_, _) => Task.FromResult(graph));
}
