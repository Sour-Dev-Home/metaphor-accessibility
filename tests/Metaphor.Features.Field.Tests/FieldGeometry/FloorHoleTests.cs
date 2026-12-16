using System.Text.Json;
using Metaphor.Core.Navigation;
using Metaphor.Core.Tests.Navigation;
using Metaphor.FieldGeometry;

namespace Metaphor.Features.Field.Tests.FieldGeometry;

/// <summary>Holes in the floor across a gap (#1580), as at map 169's stair head
/// (docs/findings/map-169-lift-changes-maps-static.md): two floors with no cells between x 80 and 160, over a made-up
/// source mesh. No game data.</summary>
[Trait("Category", "Unit")]
public sealed class FloorHoleTests
{
    private const float Climb = 30;

    [Fact]
    public void ANarrowLevelHoleIsListedWithItsEdgesAndTheGapStaysUncrossable()
    {
        var gap = Gap([(-10, 0, 90, 0), (140, 0, 250, 0)]);

        Assert.Equal((false, false, false), (gap.Surface, gap.Wall, gap.Crossable));
        var hole = Assert.NotNull(gap.Hole);
        Assert.InRange(hole.From.X, 80, 90);
        Assert.InRange(hole.To.X, 140, 150);
        Assert.Contains("\"crossable\": false, \"hole\": {\"from\": [", Json([(-10, 0, 90, 0), (140, 0, 250, 0)]), StringComparison.Ordinal);
    }

    // Too wide; a step of 20 at its edges; a second hole; and a floor that never comes back at the far cell's height.
    public static TheoryData<float[][]> NotHoles => new(
        [[-10, 0, 85, 0], [155, 0, 250, 0]],
        [[-10, 0, 90, 0], [140, 20, 160, 20], [160, 0, 250, 0]],
        [[-10, 0, 90, 0], [105, 0, 125, 0], [140, 0, 250, 0]],
        [[-10, 0, 90, 0]]);

    [Theory]
    [MemberData(nameof(NotHoles))]
    public void AnyOtherBreakIsNot(float[][] floors) =>
        Assert.Null(Gap([.. floors.Select(f => (f[0], f[1], f[2], f[3]))]).Hole);

    [Fact]
    public void AHoleWithAWallAcrossIsNot()
    {
        var gap = Gap([(-10, 0, 90, 0), (140, 0, 250, 0)], wall: 115);

        Assert.True(gap.Wall);
        Assert.Null(gap.Hole);
    }

    [Fact]
    public void AWholeFloorHasNone()
    {
        Assert.Null(Gap([(-10, 0, 250, 0)]).Hole);
        Assert.DoesNotContain("hole", Json([(-10, 0, 250, 0)]), StringComparison.Ordinal);
    }

    private static AreaGap Gap((float X0, float Y0, float X1, float Y1)[] floors, float? wall = null)
    {
        var nav = Nav(floors, wall);
        return Assert.Single(AreaGraph.Build(new WalkGraph(NavMeshFile.Parse(nav)!)).Gaps(NavSourceMesh.Parse(nav)));
    }

    private static string Json((float X0, float Y0, float X1, float Y1)[] floors)
    {
        var text = GeometryJson.Write([FieldGeometryBuilder.Build(
            150, 2, path => path.EndsWith(".NAV", StringComparison.Ordinal) ? Nav(floors, null) : null, maps: null)]);
        using var parsed = JsonDocument.Parse(text);
        return text;
    }

    private static byte[] Nav((float X0, float Y0, float X1, float Y1)[] floors, float? wall)
    {
        var parts = floors.Select((f, i) => FieldGeometryTests.Quad(f.X0, f.Y0, f.X1, f.Y1, 4 * i)).ToList();
        if (wall is { } x)
        {
            parts.Add(FieldGeometryTests.Wall(x, 4 * parts.Count));
        }
        return NavBytes.File(
            [NavBytes.Layer.Open(0, 0, 8, 10).Entry(), NavBytes.Layer.Open(2, 0, 8, 10).Entry()], cellSize: 10, tileCells: 8,
            climb: Climb, gap: FieldGeometryTests.Source([.. parts.SelectMany(p => p.Vertices)], [.. parts.SelectMany(p => p.Indices)]));
    }
}
