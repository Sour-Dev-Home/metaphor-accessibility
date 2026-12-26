using System.Numerics;
using System.Text;
using Metaphor.Core.Navigation;

namespace Metaphor.Core.Tests.Navigation;

/// <summary>Walking over ground the walking map leaves out (#2498): a made-up tile of 20-unit cells, an agent radius of
/// five cells and a climb of 50, as the game's files have them; no game data. Cell (x, y)'s centre is (20x + 10,
/// 20y + 10).</summary>
[Trait("Category", "Unit")]
public sealed class LeftOutGroundTests
{
    private const int Size = 120;
    private const int Map = 7;

    // A left-out patch, columns 40 to 79 and rows 20 to 79, on open ground; the way round it is by its top or bottom.
    private static readonly Func<int, int, bool> Patch = (x, y) => x is < 40 or > 79 || y is < 20 or > 79;

    private static readonly Vector3 Goal = At(115, 45);

    private static Vector3 At(int x, int y, float height = 0) => new((20 * x) + 10, height, (20 * y) + 10);

    private static WalkGraph Graph(Func<int, int, bool> walkable, Func<int, int, byte>? floor = null)
    {
        var open = NavBytes.Layer.Open(0, 0, Size, cellSize: 20);
        var heights = new byte[Size * Size];
        var areas = new byte[Size * Size];
        var links = new byte[Size * Size];
        bool Walkable(int x, int y) => x is >= 0 and < Size && y is >= 0 and < Size && walkable(x, y);
        for (var y = 0; y < Size; y++)
        {
            for (var x = 0; x < Size; x++)
            {
                heights[x + (y * Size)] = floor?.Invoke(x, y) ?? 0;
                areas[x + (y * Size)] = (byte)(Walkable(x, y) ? 63 : 0);
                links[x + (y * Size)] = (byte)(!Walkable(x, y) ? 0 : (Walkable(x - 1, y) ? 1 : 0) |
                    (Walkable(x, y + 1) ? 2 : 0) | (Walkable(x + 1, y) ? 4 : 0) | (Walkable(x, y - 1) ? 8 : 0));
            }
        }
        var layer = open with { Heights = heights, Areas = areas, Links = links };
        return new(NavMeshFile.Parse(NavBytes.File(
            [layer.Entry(g => NavBytes.Compress(g, matches: false))], cellSize: 20, tileCells: Size, climb: 50, radius: 100, height: 150))!);
    }

    private static NavRoutePlanner Planner(WalkGraph graph) =>
        new(map => map == Map ? (150, 1) : null, (_, _) => Task.FromResult<WalkGraph?>(graph));

    private static float Across(Vector3 a, Vector3 b) => Vector2.Distance(new(a.X, a.Z), new(b.X, b.Z));

    // Walks from start through each of ways in straight lines, 10 units each 16 ms, planning to goal on graph where the
    // follower asks, each plan taken 64 ms on: the plans asked for, and each aim with where the player was. The follower
    // is told what the player stands on unless told is false.
    private static (List<string> Asked, List<(Vector3 Player, Vector3 Aim)> Aims) Walk(
        WalkGraph graph, Vector3 start, Vector3 goal, Vector3[]? ways = null, bool told = true)
    {
        var planner = Planner(graph);
        var follower = new RouteFollower();
        follower.Step(start, 0);
        follower.Accept(planner.Plan(Map, start, goal), start, 0);
        var asked = new List<string>();
        var aims = new List<(Vector3, Vector3)>();
        (RoutePlan Plan, Vector3 From, long At)? pending = null;
        var track = new List<Vector3>();
        var from = start;
        foreach (var way in ways ?? [goal])
        {
            var steps = (int)(Across(from, way) / 10);
            track.AddRange(Enumerable.Range(0, steps).Select(step => Vector3.Lerp(from, way, (float)step / steps)));
            from = way;
        }
        foreach (var (player, i) in track.Select((player, i) => (player, i)))
        {
            var now = i * 16L;
            if (pending is { } done && now >= done.At)
            {
                follower.Accept(done.Plan, done.From, now);
                pending = null;
            }
            var step = follower.Step(player, now, under: told ? at => LeftOutGround.Under(graph, at) : null);
            aims.Add((player, step.Aim ?? goal));
            if (step.Replan is { } why)
            {
                asked.Add($"{why} at {player.X:0},{player.Z:0}");
                pending = (planner.Plan(Map, player, goal), player, now + 64);
            }
        }
        return (asked, aims);
    }

    // An 8-cell island in the patch, columns 50 to 53, as the real one has.
    private static bool WithIsland(int x, int y) => Patch(x, y) || (x is >= 50 and <= 53 && y is 45 or 46);

    // Guided round the patch, the player walks straight on over it. Each new aim is further on than the last: before the
    // change, plans from beside the island led back to the edge come in by.
    // Rising 200 on the way, more than the agent's height, the far edge is seen as well.
    [Theory]
    [InlineData(0)]
    [InlineData(200)]
    public void CrossingAPatchNeverTurnsTheAimBackAndPlansAtMostTwice(int rise)
    {
        var graph = Graph(WithIsland, (x, _) => (byte)(rise * Math.Clamp(x - 40, 0, 40) / 40));
        var (asked, aims) = Walk(graph, At(34, 45), Goal with { Y = rise });

        Assert.True(asked.Count <= 2, string.Join(", ", asked));
        Assert.All(aims.Zip(aims.Skip(1)), pair => Assert.True(pair.Second.Aim.X >= pair.First.Aim.X,
            $"at {pair.Second.Player.X} the aim turned from {pair.First.Aim} back to {pair.Second.Aim}"));
        // Past the border, once the plan made there is taken, it stays ahead.
        Assert.DoesNotContain(aims, aim => aim.Player.X > At(54, 0).X && aim.Aim.X < aim.Player.X - 1);
    }

    [Fact]
    public void FromInsideAPatchTheRouteLeavesItByTheFarEdgeNotTheNearestOne()
    {
        // Column 55: the near edge's last cell, 39, is 16 cells back, the far one's first, 80, 25 on.
        var plan = Planner(Graph(Patch)).Plan(Map, At(54, 45), Goal);

        Assert.True(plan.Outcome == RouteOutcome.Found, plan.Detail);
        Assert.True(plan.Corners[0].X >= At(80, 0).X, plan.Detail);
        Assert.Equal(Goal, plan.Corners[^1]);
    }

    // Beside a wall (column 60, its border five cells either side) the player's own side's cell starts the route, though
    // the goal is just across: at every depth a border has.
    [Theory]
    [InlineData(55)]
    [InlineData(57)]
    [InlineData(59)]
    public void InAWallsBorderTheRouteStartsOnThePlayersSide(int column)
    {
        var graph = Graph((x, y) => x is < 55 or > 65 || y > 100);

        Assert.Equal(Footing.Border, LeftOutGround.Under(graph, At(column, 45)));
        var plan = Planner(graph).Plan(Map, At(column, 45), Goal);

        Assert.True(plan.Outcome == RouteOutcome.Found, plan.Detail);
        Assert.Contains(" cell=0:54,45 ", plan.Detail, StringComparison.Ordinal);
        Assert.Equal(At(54, 45).X, plan.Corners[0].X, 200f);
        Assert.DoesNotContain("left-out", plan.Detail, StringComparison.Ordinal);
    }

    // The player leaves the route round a wall's end for the wall itself and slides along it, in its border, away from the
    // way round and back: each plan comes where it does with nothing told, not later (a wait there lost three virtual
    // walks: Metaphor.FieldWalk's quests 41 and 98 and flag 0x3c31, build 548ddc95).
    [Fact]
    public void AlongAWallTheRouteIsPlannedAsWithNothingTold()
    {
        var graph = Graph((x, y) => x is < 55 or > 65 || y > 100);
        Vector3[] ways = [At(58, 60), At(58, 30), At(57, 80), At(50, 104)];

        var (asked, _) = Walk(graph, At(30, 60), Goal, ways);

        Assert.NotEmpty(asked);
        Assert.Equal(Walk(graph, At(30, 60), Goal, ways, told: false).Asked, asked);
    }

    // The ground past the patch lies 100 below (a drop) or 200 above (another floor), joined to the near side by a slope
    // along the tile's top, too far to be seen.
    [Theory]
    [InlineData(100, 0)]
    [InlineData(0, 200)]
    public void AcrossADropOrOnAnotherFloorNoCellIsChosen(byte near, byte far)
    {
        byte Floor(int x, int y) => (byte)(y < 110 ? (x < 60 ? near : far) : near + ((far - near) * Math.Clamp(x - 10, 0, 100) / 100));
        // The patch's far edge is 11 cells on, so 100 units is more than the climb and a third of the way.
        var graph = Graph((x, y) => (x is < 48 or > 65 || y >= 112) && !(y is 110 or 111 && x is > 9 and < 110), Floor);

        var plan = Planner(graph).Plan(Map, At(55, 45, near), At(100, 45, far));

        Assert.True(plan.Outcome == RouteOutcome.Found, plan.Detail);
        Assert.True(plan.Corners[0].X <= At(48, 0).X, plan.Detail);
    }

    // A floor 200 below lies between the patch and ground beyond as high as the player's: the map shows the drop.
    [Fact]
    public void AcrossALowerFloorNoCellIsChosen()
    {
        static bool Pit(int x, int y) => x is >= 62 and <= 79 && y is >= 20 and <= 79;
        var graph = Graph((x, y) => Patch(x, y) || Pit(x, y), (x, y) => (byte)(Pit(x, y) ? 0 : 200));

        var plan = Planner(graph).Plan(Map, At(50, 45, 200), Goal with { Y = 200 });

        Assert.True(plan.Outcome == RouteOutcome.Found, plan.Detail);
        Assert.True(plan.Corners[0].X < At(80, 0).X, plan.Detail);
    }

    // With the ledge's margin blocked the way across isn't seen; the shorter plan over the cells without the margin,
    // which goes over the ledge, isn't taken for it.
    [Fact]
    public void TheWayOffALedgeIsKeptOverAShorterOneAcrossIt()
    {
        var goal = At(85, 45);
        var graph = Graph(Patch);
        var ledged = Planner(graph.Without(cell => cell is { X: >= 80 and <= 83, Y: > 5 and < 115 }));
        var plain = Planner(graph);
        Assert.Contains("left-out", plain.Plan(Map, At(54, 45), goal).Detail, StringComparison.Ordinal);

        var plan = new LedgeRoutePlanner(ledged, plain, () => true).Plan(Map, At(54, 45), goal);

        Assert.EndsWith(" ledges", plan.Detail, StringComparison.Ordinal);
    }

    // A prop or a pushed spot the graph blocks stands along the far edge: nothing past it is seen across the patch.
    [Fact]
    public void PastGroundKnownToBeBlockedNoCellIsChosen()
    {
        var graph = Graph(Patch).Without(cell => cell is { X: >= 80 and <= 83, Y: > 10 and < 100 });

        var plan = Planner(graph).Plan(Map, At(54, 45), Goal);

        Assert.True(plan.Outcome == RouteOutcome.Found, plan.Detail);
        Assert.True(plan.Corners[0].X < At(80, 0).X, plan.Detail);
    }

    // Round a blocked object on the patch itself, which no cell shows: planned as before, never across it.
    [Fact]
    public void RoundASpotToAvoidItIsPlannedAsBefore()
    {
        var plan = Planner(Graph(Patch)).Plan(Map, At(54, 45), Goal, avoid: At(60, 45));

        Assert.DoesNotContain("left-out", plan.Detail, StringComparison.Ordinal);
    }

    // Over a hole the data knows (#1580) the route starts at its nearer side, as before.
    [Fact]
    public void OverAKnownHoleTheRouteStartsAtItsNearerSide()
    {
        const string Json = """{"fields":[{"field":"f","gaps":[{"start":[790,0,910],"end":[1610,0,910],"crossable":false,"hole":{"from":[800,0,910],"to":[1600,0,910]}}]}]}""";
        var links = FieldLinks.Parse(new MemoryStream(Encoding.UTF8.GetBytes(Json)))["f"];
        var graph = Graph(Patch);
        var planner = new NavRoutePlanner(_ => (150, 1), (_, _) => Task.FromResult<WalkGraph?>(graph), crossings: (_, _) => links);

        var plan = planner.Plan(Map, At(54, 45), Goal);

        Assert.Contains(" cell=0:39,45 ", plan.Detail, StringComparison.Ordinal);
    }

    [Fact]
    public void WhatAPointStandsOnIsToldByTheCellsNearIt()
    {
        var graph = Graph(WithIsland);

        Assert.Equal(Footing.Cells, LeftOutGround.Under(graph, At(39, 45)));
        Assert.Equal(Footing.Border, LeftOutGround.Under(graph, At(40, 45)));
        Assert.Equal(Footing.Border, LeftOutGround.Under(graph, At(45, 45)));
        Assert.Equal(Footing.LeftOut, LeftOutGround.Under(graph, At(46, 45)));
        Assert.Equal(Footing.LeftOut, LeftOutGround.Under(graph, At(51, 45)));
        Assert.Equal(Footing.Border, LeftOutGround.Under(graph.Without(cell => cell.X < 40), At(39, 45)));
        // Past the edge of a ledge whose margin, three cells, the graph blocks: a border still, and no further in.
        var ledged = graph.Without(cell => cell.X is >= 37 and < 40);
        Assert.Equal(Footing.Border, LeftOutGround.Under(ledged, At(44, 45)));
        Assert.Equal(Footing.LeftOut, LeftOutGround.Under(ledged, At(46, 45)));
    }
}
