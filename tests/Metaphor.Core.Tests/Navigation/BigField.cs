using System.Globalization;
using System.Numerics;
using Metaphor.Core.Navigation;

namespace Metaphor.Core.Tests.Navigation;

/// <summary>A made-up flat mesh of 20-unit cells, a climb of 50 and tiles of 16 × 16 cells: a main area of
/// <c>MainColumns</c> × <c>Rows</c> tiles and, one missing tile column to its east, a second area of
/// <c>OtherColumns</c> × <c>OtherRows</c>, joined only by one crossable gap. <see cref="Build"/>'s defaults are
/// f_0150_001's size (data/fields/chapter1-geometry.json: 723,210 walkable cells, the biggest area 522,035): 522,240
/// cells and 198,400. No game data.</summary>
internal sealed record BigField(
    WalkGraph Graph, int Tiles, int Cells, int MainCells, FieldLinks Links, Vector3 OtherGoalAt)
{
    public const int Map = 137;
    private const int TileCells = 16;
    private const float CellSize = 20;

    /// <summary>The main area's corner cell.</summary>
    public static Vector3 MainStartAt => Centre(0, 0);

    public NavCell MainStart => Graph.CellAt(MainStartAt, 1)!.Value;

    /// <summary>The second area's far corner cell, a route's worst goal from <see cref="MainStartAt"/>.</summary>
    public NavCell OtherGoal => Graph.CellAt(OtherGoalAt, 1)!.Value;

    public static BigField Build(int mainColumns = 34, int rows = 60, int otherColumns = 25, int otherRows = 31)
    {
        var otherFirst = mainColumns + 1;
        var entries = new List<byte[]>();
        for (var ty = 0; ty < rows; ty++)
        {
            for (var tx = 0; tx < otherFirst + otherColumns; tx++)
            {
                if (tx < mainColumns || (tx >= otherFirst && ty < otherRows))
                {
                    entries.Add(NavBytes.Layer.Open(tx, ty, TileCells, CellSize)
                        .Entry(g => NavBytes.Compress(g, matches: false)));
                }
            }
        }
        var graph = new WalkGraph(NavMeshFile.Parse(NavBytes.File(
            entries, cellSize: CellSize, tileCells: TileCells, climb: 50))!);
        // The gap: from the main area's last column to the second's first, halfway up the second, across the missing
        // tile column.
        var row = otherRows * TileCells / 2;
        var json = $$"""
            {"fields":[{"field":"x","gaps":[{"start":[{{J((mainColumns * TileCells) - 1)}},0,{{J(row)}}],
            "end":[{{J(otherFirst * TileCells)}},0,{{J(row)}}],"crossable":true}]}]}
            """;
        using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(json));
        const int Cell = TileCells * TileCells;
        return new(graph, entries.Count, entries.Count * Cell, mainColumns * rows * Cell, FieldLinks.Parse(stream)["x"],
            Centre(((otherFirst + otherColumns) * TileCells) - 1, (otherRows * TileCells) - 1));
    }

    /// <summary>A planner for <see cref="Map"/> over <paramref name="mesh"/>, with its gap.</summary>
    public static NavRoutePlanner Planner(BigField mesh) =>
        new(map => map == Map ? (150, 1) : null, (_, _) => Task.FromResult<WalkGraph?>(mesh.Graph),
            (_, _) => mesh.Links);

    /// <summary>The cells a plan's searches closed, from its log detail.</summary>
    public static int Searched(RoutePlan plan)
    {
        var at = plan.Detail.IndexOf(" searched=", StringComparison.Ordinal) + " searched=".Length;
        var end = plan.Detail.IndexOf(' ', at);
        return int.Parse(plan.Detail[at..(end < 0 ? plan.Detail.Length : end)], CultureInfo.InvariantCulture);
    }

    private static Vector3 Centre(int column, int row) => new(X(column), 0, X(row));

    private static float X(int cell) => (cell + 0.5f) * CellSize;

    private static string J(int cell) => X(cell).ToString(CultureInfo.InvariantCulture);
}
