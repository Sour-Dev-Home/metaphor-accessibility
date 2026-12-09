using System.Numerics;
using Metaphor.Core.Navigation;

namespace Metaphor.Core.Tests.Navigation;

/// <summary>Routes out of the f_0150_002 camp through its gate (#1580, docs/findings/camp-gate-route-gap-static.md). The
/// cells leave out a flat strip 420 units deep at the gate (x about 1100, z 8626 to 9046, floor 1.8), wider than the
/// 300 units the shipped data's gap search reached, so no route led from the camp to the waypoints beyond it. A made-up
/// mesh at the file's own grid (origin x -12554.434, z -5723.623, 20-unit cells, a climb of 50) with that strip, and
/// the shipped data's gaps; no game data.</summary>
[Trait("Category", "Unit")]
public sealed class CampGateRouteTests
{
    private const int TileCells = 32;
    private const float CellSize = 20;
    private const float Floor = 1.8f;

    private static readonly Vector3 Origin = new(-12554.434f, 0, -5723.623f);

    // The gate's two edge cells in the shipped data (finding, Evidence).
    private static readonly NavLink Gate = new(new(1095.6f, Floor, 8626.4f), new(1135.6f, Floor, 9046.4f));

    // door_0004's, between the upper walkway's two areas (finding, Evidence).
    private static readonly NavLink Door = new(new(-4204.4f, 2176.8f, 8726.4f), new(-4204.4f, 2176.8f, 9086.4f));

    private static readonly Vector3 InCamp = new(1100, 0, 8400);
    private static readonly Vector3 PastGate = new(1136, 0, 9300);

    [Fact]
    public void TheShippedDataCrossesTheGateAndDoor0004()
    {
        var gaps = FieldLinks.For(150, 2)!.Gaps;

        Assert.Contains(Gate, gaps);
        Assert.Contains(Door, gaps);
    }

    // The by-ear session's "no path": the camp's area and the gate's far side share no cell link and no gap.
    [Fact]
    public void TheCampRoutesThroughTheGate()
    {
        var plan = Planner(FieldLinks.For).Plan(138, InCamp, PastGate);

        Assert.Equal(RouteOutcome.Found, plan.Outcome);
        Assert.Contains(" gaps=", plan.Detail, StringComparison.Ordinal);
        Assert.Contains(plan.Corners, c => Near(c.X, Gate.Start.X) && Near(c.Z, Gate.Start.Z));
        Assert.Contains(plan.Corners, c => Near(c.X, Gate.End.X) && Near(c.Z, Gate.End.Z));
        Assert.Equal(PastGate, plan.Corners[^1]);
    }

    // A route with no path names its best goal and how many were tried, not the last one tried (the session's log
    // named a goal on another floor, the last of twelve).
    [Fact]
    public void NoPathNamesTheFirstGoalAndTheTries()
    {
        var plan = Planner((_, _) => null).Plan(138, InCamp, PastGate);

        Assert.Equal(RouteOutcome.NoPath, plan.Outcome);
        Assert.Contains($" goal=1:684,751 goalY=1.8 tried={NavRoutePlanner.MaxGoalTries} ", plan.Detail, StringComparison.Ordinal);
    }

    private static bool Near(float a, float b) => MathF.Abs(a - b) < 0.5f;

    private static NavRoutePlanner Planner(Func<int, int, FieldLinks?> links) =>
        new(map => map == 138 ? (150, 2) : null, (_, _) => Task.FromResult<WalkGraph?>(Camp()), links);

    // Columns 672 to 703 (x 885.6 to 1525.6), rows 704 to 767 (z 8356.4 to 9636.4). Rows 718 to 737 are the strip the
    // cells leave out: the camp below, the road past the gate above.
    private static WalkGraph Camp()
    {
        var layers = new List<NavBytes.Layer>();
        for (var ty = 22; ty <= 23; ty++)
        {
            var layer = NavBytes.Layer.Open(21, ty, TileCells, CellSize) with
            {
                Min = Origin + new Vector3(21 * TileCells * CellSize, Floor, ty * TileCells * CellSize),
            };
            for (var y = 0; y < TileCells; y++)
            {
                if ((ty * TileCells) + y is >= 718 and <= 737)
                {
                    for (var x = 0; x < TileCells; x++)
                    {
                        layer = layer.Blocked(x, y);
                    }
                }
            }
            layers.Add(layer);
        }
        return new(NavMeshFile.Parse(NavBytes.File(
            layers.Select(l => l.Entry()), cellSize: CellSize, tileCells: TileCells, climb: 50, origin: Origin))!);
    }
}
