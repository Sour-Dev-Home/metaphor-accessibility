using System.Numerics;
using Metaphor.Core.Navigation;

namespace Metaphor.Core.Tests.Navigation;

/// <summary>A plan to a target whose floor is known (#2048): on f_0153_004 (map 159, game build 548ddc95) the route to a
/// marker 1,137 units up read as found, to the ground below it. Made-up tiles of 10-unit cells; no game data.</summary>
[Trait("Category", "Unit")]
public sealed class KnownFloorRouteTests
{
    private const int Size = 16;

    private static readonly Vector3 Start = new(15, 0, 15);

    // A floor, and 500 above it one cell of another that nothing joins to it, the target's own.
    private static WalkGraph TwoFloors()
    {
        var above = NavBytes.Layer.Open(0, 0, Size, floor: 500, layer: 1);
        for (var at = 0; at < Size * Size; at++)
        {
            above = at == 10 + (10 * Size) ? above : above.Blocked(at % Size, at / Size);
        }
        return Graph(0, NavBytes.Layer.Open(0, 0, Size), above);
    }

    [Fact]
    public void GroundBelowATargetOnAKnownFloorIsNoWayThere()
    {
        var target = new Vector3(105, 500, 105);

        Assert.Equal(RouteOutcome.Found, Planner(TwoFloors()).Plan(12, Start, target, avoid: null).Outcome);
        Assert.Equal(RouteOutcome.NoPath, Planner(TwoFloors()).Plan(12, Start, target, avoid: null, floorKnown: true).Outcome);
        Assert.Equal(RouteOutcome.Found,
            Planner(TwoFloors()).Plan(12, target, target, avoid: null, floorKnown: true).Outcome);
    }

    // The height is off every floor (a volume whose position isn't on the ground): the nearest ground stands in, as before.
    [Fact]
    public void AKnownFloorWithNoGroundAtItsHeightKeepsTheNearestGround() =>
        Assert.Equal(RouteOutcome.Found,
            Planner(TwoFloors()).Plan(12, Start, new(105, 240, 105), avoid: null, floorKnown: true).Outcome);

    [Fact]
    public void ThePartWayLeadGoesTowardTheKnownFloorsHeight()
    {
        // A ramp, 20 up for each row, under a floor 500 up: the target stands over the ramp's foot.
        var heights = new byte[Size * Size];
        for (var at = 0; at < heights.Length; at++)
        {
            heights[at] = (byte)(Math.Min(at / Size, 12) * 20);
        }
        var graph = Graph(20, NavBytes.Layer.Open(0, 0, Size) with { Heights = heights }, NavBytes.Layer.Open(0, 0, Size, floor: 500, layer: 1));

        var plan = Planner(graph).Plan(12, Start, new(105, 500, 5), avoid: null, floorKnown: true);

        Assert.Equal(new Vector3(105, 240, 125), plan.Edge);
    }

    private static WalkGraph Graph(float climb, params NavBytes.Layer[] layers) => new(NavMeshFile.Parse(
        NavBytes.File(layers.Select(layer => layer.Entry()), tileCells: Size, climb: climb))!);

    private static NavRoutePlanner Planner(WalkGraph graph) =>
        new(_ => (1, 2), (_, _) => Task.FromResult<WalkGraph?>(graph));
}
