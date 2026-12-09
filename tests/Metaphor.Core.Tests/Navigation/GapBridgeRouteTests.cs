using System.Numerics;
using System.Text;
using Metaphor.Core.Navigation;

namespace Metaphor.Core.Tests.Navigation;

/// <summary>A bridge into the target's area from an area only a decoded gap reaches (#1580,
/// docs/findings/objective-route-check-chapter-1-static.md): on f_0151_003 the kind-5 point is beside a ledge 72 below
/// area 1, which the far arrivals reach only over a decoded gap, so the bridge from their own area found nothing. A
/// made-up mesh of 10-unit cells and a climb of 2: the player's area (tile 0, columns 0 and 1), the middle area (tile 2,
/// columns 16 to 22, joined to the first by one decoded gap) and the ledge (tile 3, columns 24 to 31, 6 higher), the
/// target at its far side, beyond the goal retry's reach of the middle area; no game data.</summary>
[Trait("Category", "Unit")]
public sealed class GapBridgeRouteTests
{
    private const int Size = 8;

    private static readonly Vector3 Start = new(5, 0, 15);
    private static readonly Vector3 OnLedge = new(315, 6, 15);

    [Fact]
    public void WithGapBridgesOnTheRouteCrossesTheGapThenBridgesOntoTheLedge()
    {
        var plan = Planner(on: true).Plan(12, Start, OnLedge);

        Assert.Equal(RouteOutcome.Found, plan.Outcome);
        Assert.Contains(" gaps=", plan.Detail, StringComparison.Ordinal);
        Assert.Contains(" bridge=", plan.Detail, StringComparison.Ordinal);
        Assert.Contains(plan.Corners, corner => corner.X > 150 && corner.X < 230 && corner.Y == 0);
        Assert.Equal(OnLedge, plan.Corners[^1]);
    }

    // Off (the default), the route is as before: the bridge is looked for only from the player's own area.
    [Fact]
    public void WithGapBridgesOffThereIsNoPath()
    {
        var plan = Planner(on: false).Plan(12, Start, OnLedge);

        Assert.Equal(RouteOutcome.NoPath, plan.Outcome);
    }

    private static NavRoutePlanner Planner(bool on)
    {
        // One crossable gap from the player's area (column 1) to the middle one (column 16).
        const string Json = """{"fields":[{"field":"f_0000_012","gaps":[{"start":[15,0,15],"end":[165,0,15],"crossable":true}]}]}""";
        var links = FieldLinks.Parse(new MemoryStream(Encoding.UTF8.GetBytes(Json)))["f_0000_012"];
        return new(map => (0, map), (_, _) => Task.FromResult<WalkGraph?>(Mesh()), (_, _) => links, () => on);
    }

    private static WalkGraph Mesh()
    {
        var player = NavBytes.Layer.Open(0, 0, Size);
        var middle = NavBytes.Layer.Open(2, 0, Size);
        for (var y = 0; y < Size; y++)
        {
            for (var x = 2; x < Size; x++)
            {
                player = player.Blocked(x, y);
            }
            middle = middle.Blocked(7, y);
        }
        var ledge = NavBytes.Layer.Open(3, 0, Size) with { Heights = Enumerable.Repeat((byte)6, Size * Size).ToArray() };
        return new(NavMeshFile.Parse(NavBytes.File(
            [player.Entry(), middle.Entry(), ledge.Entry()], tileCells: Size, climb: 2))!);
    }
}
