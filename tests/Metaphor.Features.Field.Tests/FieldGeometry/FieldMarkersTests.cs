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

    // The floor the mod aims a marker at (MarkerFloors, #2048): its mip variant's slot, on a map of two or more floors
    // that share one frame.
    [Theory]
    [InlineData(0, 2, false, 0f)]
    [InlineData(1, 2, false, 3090f)]
    [InlineData(5, 2, false, null)]
    [InlineData(1, 1, false, null)]
    [InlineData(1, 2, true, null)]
    public void AMarkersFloorIsItsVariantsSlotOnAMapOfFloorsSharingOneFrame(int variant, int count, bool differ, float? floor)
    {
        var frame = new MiniMapFrame(1, 0, 0, 1);
        var floors = Enumerable.Range(0, count).Select(slot => new MiniMapFloor(
            differ && slot > 0 ? frame with { Scale = 2 } : frame, slot == 1 ? 3090 : 0, slot)).ToList();

        Assert.Equal(floor, FieldMarkers.FloorOf(variant, floors)?.Height);
        Assert.Equal(floor == 0 ? 3090f : null, FieldMarkers.FloorOf(variant, floors)?.Top);
        Assert.Equal(floor == 0, FieldMarkers.FloorOf(variant, floors)?.Lowest ?? false);
    }

    [Fact]
    public void MarkersTakeTheirFloorsWhereTheirVariantNamesOne()
    {
        var frame = new MiniMapFrame(1, 0, 0, 1);
        MiniMapFloor[] floors = [new(frame, 0, 0), new(frame, 3090, 1)];

        var marked = FieldMarkers.WithFloors(
            [new FieldMarker(5, 1, 1, 0, 0, true, [0], 2), new FieldMarker(5, 2, 7, 0, 0, true, [0], 2)], floors);

        Assert.Equal([(3090f, (float?)null, false), (null, null, false)], marked.Select(m => (m.Floor, m.FloorTop, m.Lowest)));
    }

    // #2229: on a map whose floors have frames of their own (map 114, the runner: its two parts at one height), a
    // marker lands by its variant's floor's frame, not the first floor's
    // (docs/findings/chapter3-story-steps-static.md).
    [Theory]
    [InlineData(0, false, null)]
    [InlineData(1, false, null)]
    [InlineData(0, true, 0)]
    [InlineData(1, true, 1)]
    [InlineData(7, true, null)]
    public void AMarkerLandsByItsVariantsFrameWhereTheFloorsFramesDiffer(int variant, bool differ, int? slot)
    {
        var frame = new MiniMapFrame(1, 0, 0, 1);
        MiniMapFloor[] floors = [new(frame, -1000, 0), new(differ ? frame with { Record = 2, OriginZ = 4930 } : frame, 0, 1)];

        Assert.Equal(slot is { } s ? floors[s].Frame : null, FieldMarkers.FrameOf(variant, floors));
    }

    [Fact]
    public void EachMarkerIsPlacedByTheFrameItsVariantGives()
    {
        var other = Frame with { Record = 1, OriginZ = 6930 };

        var markers = FieldMarkers.Build(
            [(0, new MapIconPoint(10, 20, 4, 26)), (1, new MapIconPoint(10, 20, 4, 32))],
            variant => variant == 1 ? other : Frame, (_, _) => []);

        Assert.Equal([(980f, 1960f), (980f, 6890f)], markers.Select(m => (m.X, m.Z)));
    }

    [Fact]
    public void TheFieldFileGivesAMarkersFloorWhenItIsKnown()
    {
        var bare = FieldGeometryBuilder.Build(1, 1, _ => null, null);
        var marked = bare with { Markers = [new FieldMarker(5, 1, 1, 980, 1960, true, [0, 2], 2, 3090.5f, 4000f)] };

        using var json = JsonDocument.Parse(WorldModel.WriteField(marked));
        var row = Assert.Single(json.RootElement.GetProperty("fields")[0].GetProperty("markers").EnumerateArray());
        Assert.Equal(3090.5f, row.GetProperty("floor").GetSingle());
        Assert.Equal(4000f, row.GetProperty("floorTop").GetSingle());
    }
}
