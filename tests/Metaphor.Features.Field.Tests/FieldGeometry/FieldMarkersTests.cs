using System.Text.Json;
using Metaphor.FieldGeometry;

namespace Metaphor.Features.Field.Tests.FieldGeometry;

/// <summary>The world model's markers (#1869, the guidance report): each minimap icon point in world <c>x, z</c>, with
/// the walkable floors under it. Made-up points, frames and floors only.</summary>
[Trait("Category", "Unit")]
public sealed class FieldMarkersTests
{
    // x = 1000 - 2·px, z = 2000 - 2·py.
    private static readonly MiniMapFrame Frame = new(0, 1000, 2000, 2);

    [Fact]
    public void AMarkerLandsByTheFrameStandsOnNearGroundAndCountsTheFloorsAround()
    {
        var floors = new Dictionary<(float, float), IReadOnlyList<(float Y, int Area, float Across)>>
        {
            [(980, 1960)] = [(0, 0, 0), (40, 1, 20), (600, 2, 350)],
            [(800, 1800)] = [(10, 3, 300)],
        };

        var markers = FieldMarkers.Build(
            [(0, new MapIconPoint(10, 20, 5, 1)), (1, new MapIconPoint(100, 100, 4, 9)), (0, new MapIconPoint(0, 0, 2, 0))],
            Frame, (x, z) => floors.GetValueOrDefault((x, z)) ?? []);

        Assert.Equal(
        [
            "5 #1 v0 (980, 1960) ground [0,1,2] levels 2",
            "4 #9 v1 (800, 1800) off [3] levels 1",
            "2 #0 v0 (1000, 2000) off [] levels 0",
        ], markers.Select(m => $"{m.Kind} #{m.Index} v{m.Variant} ({m.X}, {m.Z}) {(m.Ground ? "ground" : "off")} " +
            $"[{string.Join(",", m.Areas)}] levels {m.Levels}"));
    }

    [Theory]
    [InlineData(new float[0], 0)]
    [InlineData(new float[] { 0, 50, 150, 200 }, 1)]
    [InlineData(new float[] { 0, 201 }, 2)]
    [InlineData(new float[] { 900, 0, 450 }, 3)]
    public void LevelsStartOnlyMoreThanTheGapAboveTheLast(float[] heights, int levels) =>
        Assert.Equal(levels, FieldMarkers.Levels(heights));

    [Fact]
    public void TheFieldFileListsMarkersOnlyWhenThereAreSome()
    {
        var bare = FieldGeometryBuilder.Build(1, 1, _ => null, null);
        var marked = bare with { Markers = [new FieldMarker(5, 1, 0, 980, 1960, true, [0, 2], 2)] };

        Assert.DoesNotContain("markers", WorldModel.WriteField(bare), StringComparison.Ordinal);
        using var json = JsonDocument.Parse(WorldModel.WriteField(marked));
        var row = Assert.Single(json.RootElement.GetProperty("fields")[0].GetProperty("markers").EnumerateArray());
        Assert.Equal("""{"kind": 5, "index": 1, "variant": 0, "x": 980.0, "z": 1960.0, "ground": true, "areas": [0, 2], "levels": 2}""",
            row.GetRawText());
    }
}
