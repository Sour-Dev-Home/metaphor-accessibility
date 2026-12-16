using System.Numerics;
using Metaphor.Core.Navigation;

namespace Metaphor.Core.Tests.Navigation;

/// <summary>Routes over an area larger than the old search limit of 200,000 cells (#2035: map 168's main area has
/// 362,195, and the way to its <c>door_0002</c> doubles back over most of them). A made-up mesh of 30 × 64 tiles of 16 ×
/// 16 cells, a wall down its middle open only at the far end; no game data.</summary>
[Trait("Category", "Unit")]
public sealed class LargeAreaRouteTests
{
    private const int Columns = 30;
    private const int Rows = 64;
    private const int TileCells = 16;
    private const float CellSize = 20;
    private const int WallColumn = Columns * TileCells / 2;
    private const int LastRow = (Rows * TileCells) - 1;

    private static readonly WalkGraph Halves = Build(open: true);

    [Fact]
    public void ARouteThatDoublesBackOverALargeAreaIsFound()
    {
        var plan = Planner(Halves).Plan(1, Centre(WallColumn - 4, LastRow), Centre(WallColumn + 4, LastRow));

        Assert.Equal(RouteOutcome.Found, plan.Outcome);
        Assert.InRange(BigField.Searched(plan), 200_001, Columns * Rows * TileCells * TileCells);
        // Round the wall's open end, not through it.
        Assert.Contains(plan.Corners, corner => corner.Z < CellSize * 2);
    }

    // With no way round, the halves are two areas: nothing is flooded to learn it. A flood of the start's half (245,760
    // cells) allocates over 10 MB.
    [Fact]
    public void ATargetInAnotherAreaIsNotSearchedFor()
    {
        var graph = Build(open: false);
        var (from, to) = (Cell(graph, WallColumn - 4), Cell(graph, WallColumn + 4));
        _ = AreaLabels.For(graph);
        var before = GC.GetAllocatedBytesForCurrentThread();

        Assert.Null(PathFinder.Path(graph, from, to));

        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, 1_000_000);
    }

    private static NavCell Cell(WalkGraph graph, int column) => graph.CellAt(Centre(column, LastRow), 1)!.Value;

    private static NavRoutePlanner Planner(WalkGraph graph) =>
        new(_ => (150, 1), (_, _) => Task.FromResult<WalkGraph?>(graph));

    private static WalkGraph Build(bool open)
    {
        var entries = new List<byte[]>();
        for (var ty = 0; ty < Rows; ty++)
        {
            for (var tx = 0; tx < Columns; tx++)
            {
                var layer = NavBytes.Layer.Open(tx, ty, TileCells, CellSize);
                for (var y = open && ty == 0 ? 1 : 0; tx == WallColumn / TileCells && y < TileCells; y++)
                {
                    layer = layer.Blocked(WallColumn % TileCells, y);
                }
                entries.Add(layer.Entry(g => NavBytes.Compress(g, matches: false)));
            }
        }
        return new(NavMeshFile.Parse(NavBytes.File(entries, cellSize: CellSize, tileCells: TileCells, climb: 50))!);
    }

    private static Vector3 Centre(int column, int row) => new((column + 0.5f) * CellSize, 0, (row + 0.5f) * CellSize);
}
