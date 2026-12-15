using System.Numerics;
using System.Text;
using Metaphor.Core.Navigation;

namespace Metaphor.Core.Tests.Navigation;

/// <summary>Routes from a start on an island the mesh left (#1580,
/// docs/findings/navmesh-gaps-island-stairs-edge-static.md): on f_0150_004 the player walked over a hole in the cells
/// whose only cells are an 8-cell island, the road 8 cells off, past the 6 the planner looked. A made-up tile of 10-unit
/// cells: the island (row 10, from column 10), the road (every row, from a given column) and a strip between them in the
/// other direction that leads nowhere; no game data.</summary>
[Trait("Category", "Unit")]
public sealed class StartIslandRouteTests
{
    private const int Size = 32;

    private static readonly Vector3 OnIsland = new(105, 0, 105);
    private static readonly Vector3 OnRoad = new(255, 0, 255);
    private static readonly Vector3 PastGap = new(315, 0, 105);

    // 18: the road is past the start radius. 15: it is within it, but the strip is nearer.
    [Theory]
    [InlineData(18)]
    [InlineData(15)]
    public void ARouteStartsFromTheRoadNearTheIsland(int road)
    {
        var plan = Planner(Mesh(island: 3, road)).Plan(12, OnIsland, OnRoad);

        Assert.True(plan.Outcome == RouteOutcome.Found, plan.Detail);
        // The way onto the road comes first, so the beacon doesn't aim over the hole at a corner further on.
        Assert.Equal(new Vector3((road * 10) + 5, 0, 105), plan.Corners[0]);
        Assert.Equal(OnRoad, plan.Corners[^1]);
    }

    [Fact]
    public void ARouteFromTheIslandGoesOnOverADecodedGap()
    {
        const string Json = """{"fields":[{"field":"f_0000_012","gaps":[{"start":[265,0,55],"end":[295,0,55],"crossable":true}]}]}""";
        var links = FieldLinks.Parse(new MemoryStream(Encoding.UTF8.GetBytes(Json)))["f_0000_012"];

        var plan = Planner(Mesh(island: 3, road: 18), links).Plan(12, OnIsland, PastGap);

        Assert.True(plan.Outcome == RouteOutcome.Found, plan.Detail);
        Assert.Contains(" gaps=", plan.Detail, StringComparison.Ordinal);
        Assert.Equal(new Vector3(185, 0, 105), plan.Corners[0]);
        Assert.Contains(new Vector3(265, 0, 55), plan.Corners);
        Assert.Contains(new Vector3(295, 0, 55), plan.Corners);
        Assert.Equal(PastGap, plan.Corners[^1]);
    }

    // A room 8 cells from the island holds only fallback goals: a wall (row 13) stands between it and the target, in a
    // corridor (row 14) 12 cells away. The corridor, the target's own area, comes first.
    [Fact]
    public void TheTargetsOwnAreaComesBeforeANearerOne()
    {
        var graph = Mesh((x, y) => (y == 2 && x is >= 10 and <= 12) || y is >= 10 and <= 12 or 14);

        var plan = Planner(graph).Plan(12, new(105, 0, 25), new(155, 0, 145));

        Assert.True(plan.Outcome == RouteOutcome.Found, plan.Detail);
        Assert.Contains(" goal=0:15,14 ", plan.Detail, StringComparison.Ordinal);
    }

    // 16 cells off, past the widest gap a bridge crosses (15), nothing says the road is the player's way: no path, and a straight beacon.
    [Fact]
    public void ARoadTooFarFromTheIslandIsNotJumpedTo()
    {
        var plan = Planner(Mesh(island: 3, road: 26)).Plan(12, OnIsland, OnRoad with { X = 275 });

        Assert.Equal(RouteOutcome.NoPath, plan.Outcome);
    }

    // A replan round a blocked object leaves out the cells about it (#1755): what is left of the player's side may be as
    // small as an island, and a jump over the hole would lead through the object.
    [Fact]
    public void AReplanRoundABlockedSpotDoesNotJumpOverIt()
    {
        var planner = Planner(Mesh(island: 12, road: 22));

        Assert.Equal(RouteOutcome.Found, planner.Plan(12, OnIsland, OnRoad).Outcome);
        Assert.Equal(RouteOutcome.NoPath, planner.Plan(12, OnIsland, OnRoad, avoid: new(205, 0, 105)).Outcome);
    }

    // A real area, more than 8 cells, is where the player stands: its walls hold.
    [Fact]
    public void AStartOnARealAreaDoesNotJumpToTheRoad()
    {
        var plan = Planner(Mesh(island: 9, road: 22)).Plan(12, OnIsland, OnRoad);

        Assert.Equal(RouteOutcome.NoPath, plan.Outcome);
    }

    private static NavRoutePlanner Planner(WalkGraph graph, FieldLinks? links = null) =>
        new(map => (0, map), (_, _) => Task.FromResult<WalkGraph?>(graph), (_, _) => links);

    // Column 28 is a wall, so the cells from 29 on are an area of their own.
    private static WalkGraph Mesh(int island, int road) => Mesh((x, y) =>
        (y == 10 && x >= 10 && x < 10 + island) || (y == 14 && x < 13) || (x >= road && x != 28));

    private static WalkGraph Mesh(Func<int, int, bool> walkable)
    {
        var layer = NavBytes.Layer.Open(0, 0, Size);
        for (var y = 0; y < Size; y++)
        {
            for (var x = 0; x < Size; x++)
            {
                if (!walkable(x, y))
                {
                    layer = layer.Blocked(x, y);
                }
            }
        }
        return new(NavMeshFile.Parse(NavBytes.File([layer.Entry()], tileCells: Size))!);
    }
}
