using System.Numerics;
using Metaphor.Core.Navigation;

namespace Metaphor.Core.Tests.Navigation;

/// <summary>Where a plan leads when no path joins the player's area to the target's (#2021): on f_0151_005 (map 143,
/// game build 548ddc95) pointing straight led into a wall 14,000 units short of where the player's area ends. A made-up
/// tile of 10-unit cells: the player's area (columns 0 to 12, with a wall along row 5 open only at column 12), a break
/// (columns 13 to 15) and the target's area beyond; no game data.</summary>
[Trait("Category", "Unit")]
public sealed class NoPathLeadTests
{
    private const int Size = 32;

    private static readonly Vector3 Target = new(225, 0, 95);

    [Fact]
    public void ItLeadsRoundTheWallToThePlayersAreasCellNearestTheTarget()
    {
        var plan = Planner(Broken).Plan(12, new(15, 0, 15), Target);

        Assert.Equal(RouteOutcome.NoPath, plan.Outcome);
        Assert.Equal(new Vector3(125, 0, 95), plan.Edge);
        // Round the wall's open end, then on toward the target: what lies in the break isn't known.
        Assert.Contains(plan.Corners, corner => corner is { X: 125, Z: < 55 });
        Assert.Equal(new Vector3(125, 0, 95), plan.Corners[^2]);
        Assert.Equal(Target, plan.Corners[^1]);
        Assert.Contains(" lead=", plan.Detail, StringComparison.Ordinal);
    }

    // A clear way to the area's end still aims at that end first, not across the edge at the target.
    [Fact]
    public void AStraightLeadAimsAtItsEndBeforeTheTarget()
    {
        var plan = Planner(Broken).Plan(12, new(125, 0, 305), Target);

        Assert.Equal([new Vector3(125, 0, 95), Target], plan.Corners);
    }

    // A replan round a spot that plugs the only corridor (#1755) leads nowhere else: the route is still through there.
    [Fact]
    public void AReplanRoundASpotGivesNoLead()
    {
        var planner = Planner((x, y) => x <= 12 || x >= 25 || y == 16);
        var target = new Vector3(285, 0, 165);

        Assert.Equal(RouteOutcome.Found, planner.Plan(12, new(15, 0, 15), target).Outcome);
        var avoiding = planner.Plan(12, new(15, 0, 15), target, avoid: new(185, 0, 165));

        Assert.Equal(RouteOutcome.NoPath, avoiding.Outcome);
        Assert.Empty(avoiding.Corners);
    }

    // Beside its area's nearest cell already, the player has nowhere nearer to be led.
    [Theory]
    [InlineData(125)]
    [InlineData(85)]
    public void AtTheAreasNearestCellThereIsNoLead(float x)
    {
        var plan = Planner(Broken).Plan(12, new(x, 0, 95), Target);

        Assert.Equal(RouteOutcome.NoPath, plan.Outcome);
        Assert.Empty(plan.Corners);
        Assert.Null(plan.Edge);
    }

    // A start on an island of a few cells isn't where the player stands (NavGaps.OtherStarts): its end leads nowhere.
    [Fact]
    public void AStartIslandGivesNoLead()
    {
        var plan = Planner((x, y) => (y == 9 && x < 8) || x >= 28).Plan(12, new(5, 0, 95), new(305, 0, 95));

        Assert.Equal(RouteOutcome.NoPath, plan.Outcome);
        Assert.Empty(plan.Corners);
    }

    private static bool Broken(int x, int y) => x >= 16 || (x <= 12 && (y != 5 || x == 12));

    private static NavRoutePlanner Planner(Func<int, int, bool> walkable)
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
        var graph = new WalkGraph(NavMeshFile.Parse(NavBytes.File([layer.Entry()], tileCells: Size))!);
        return new(map => (0, map), (_, _) => Task.FromResult<WalkGraph?>(graph));
    }
}
