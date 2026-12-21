using System.Numerics;
using System.Text.Json;
using Metaphor.Core.Navigation;
using Metaphor.FieldGeometry;
using Metaphor.GuidanceDemo;

namespace Metaphor.Features.Field.Tests.FieldGeometry;

/// <summary>Tracing a demo level from a map (#2408), on a made-up map: the demo's own level reader makes its walk graph
/// of 20-unit cells, a ground floor (area 0, with a far island of clutter) and an upper floor (area 1), joined by a
/// ladder and an auto-jump, with a jump-off spot on the ground. No game data.</summary>
[Trait("Category", "Unit")]
public sealed class DemoLevelExportTests
{
    // Ground: x 0 to 800, z 0 to 400, and an island at x 1400 to 1600 (z 0 to 200). Upper: x 0 to 400, z 600 to 800, at height 1000.
    private static readonly WalkGraph Fine = DemoLevel.Parse(Level()).Graph;

    private static readonly DemoLevelSpec Spec = new(
        "made-up.json", "A made-up level", 9001, "f_9001_001", 100, 0.5f, [[0], [1]], new(150, 0, 150), 0,
        [new("up", FieldKind.Door, "Door", new(250, 1000, 750))]);

    [Fact]
    public void TheFloorsAreTheAreasCellsCoarsenedWithTheClutterDroppedAndTheRowsTrimmed()
    {
        using var level = Export();
        var floors = level.RootElement.GetProperty("floors");
        var ground = Rows(floors[0]);

        Assert.Equal(new Vector3(-100, 0, -100), Point(level.RootElement.GetProperty("origin")));
        Assert.Equal(100, level.RootElement.GetProperty("cellSize").GetSingle());
        // Columns 1 to 8 (x 0 to 800) on rows 1 to 4 (z 0 to 400); the island (columns 15 and 16) is gone.
        Assert.Equal(["", "#........", "#........", "#........", "#........", "", "", "", "", ""], ground);
        Assert.Equal(["", "", "", "", "", "", "", "#....", "#....", ""], Rows(floors[1]));
    }

    [Fact]
    public void ACrossableGapBetweenAFloorsAreasIsDrawnInSoWhatItReachesStays()
    {
        var world = JsonDocument.Parse(/*lang=json,strict*/ """
            {"field": "f_9001_001", "gaps": [{"from": 0, "to": 2, "start": [790, 0, 110], "end": [1410, 0, 110],
                                              "crossable": true}]}
            """).RootElement;
        int Areas(NavCell cell) => Fine.Centre(cell) is { Y: > 500 } ? 1 : Fine.Centre(cell).X > 1000 ? 2 : 0;
        using var level = JsonDocument.Parse(DemoLevelExport.Build(Spec with { Floors = [[0, 2], [1]] }, Fine, Areas, world));

        var ground = Rows(level.RootElement.GetProperty("floors")[0]);

        Assert.Equal("#........######..", ground[1]);
        Assert.Equal("#................", ground[2]);
    }

    [Fact]
    public void FloorsKeepTheirHeightsAndTheClimbPassesTheRiseBetweenNearOnes()
    {
        using var level = Export();
        var floors = level.RootElement.GetProperty("floors");

        Assert.Equal(0, floors[0].GetProperty("height").GetSingle());
        Assert.Equal(1000, floors[1].GetProperty("height").GetSingle());
        // The floors are within the planner's 15 cells, so the step between them is no missing stairs to it.
        Assert.Equal(1001, level.RootElement.GetProperty("climb").GetSingle());
    }

    [Fact]
    public void FloorsFarApartLeaveTheDefaultClimb()
    {
        using var level = JsonDocument.Parse(DemoLevelExport.Build(Spec with { CellSize = 10 }, Fine, AreaOf, World()));

        // At 10-unit cells the floors are 20 cells apart: past where the planner looks.
        Assert.Equal(DemoLevelExport.DefaultClimb, level.RootElement.GetProperty("climb").GetSingle());
    }

    [Fact]
    public void LaddersAndJumpsLandOnTheFloorsOpenAndJumpOffsAreWidenedByACell()
    {
        using var level = Export();
        var field = level.RootElement.GetProperty("world").GetProperty("fields")[0];
        var ladder = Assert.Single(field.GetProperty("ladders").EnumerateArray());
        var crossings = field.GetProperty("crossings").EnumerateArray().ToList();

        Assert.Equal(JsonValueKind.Null, ladder.GetProperty("flag").ValueKind);
        Assert.Equal(JsonValueKind.Null, ladder.GetProperty("until").ValueKind);
        Assert.Equal(new Vector3(110, 0, 110), Point(ladder.GetProperty("bottom")));
        Assert.Equal(new Vector3(110, 1000, 710), Point(ladder.GetProperty("top")));
        var jump = crossings.Single(c => c.TryGetProperty("land", out _));
        // The spot past the ground's edge goes to the nearest walkable cell's middle.
        Assert.Equal(new Vector3(750, 0, 350), Point(jump.GetProperty("at")));
        Assert.Equal(new Vector3(310, 1000, 710), Point(jump.GetProperty("land")));
        var off = crossings.Single(c => !c.TryGetProperty("land", out _));
        Assert.Equal(new Vector3(190, 190, 100), Point(off.GetProperty("size")));
        Assert.Equal(new Vector3(410, 0, 210), Point(off.GetProperty("at")));
    }

    [Fact]
    public void TheLevelReadsAndItsThingsAndStartStandOnItsFloors()
    {
        var json = DemoLevelExport.Build(Spec, Fine, AreaOf, World());
        var level = DemoLevel.Parse(json);

        Assert.Equal(new Vector3(250, 1000, 750), new Vector3(level.Things[0].Unit.X, level.Things[0].Unit.Y, level.Things[0].Unit.Z));
        Assert.Equal((150f, 0f, 150f), (level.Start.X, level.Start.Y, level.Start.Z));
        Assert.Equal(2, level.Links.Ladders.Count); // one ladder, up and down
        Assert.Single(level.Links.JumpOffs);
        Assert.Single(level.Links.Crossings);
    }

    [Fact]
    public void ALevelOverTheFormatsCellsIsRefused() =>
        Assert.Throws<InvalidOperationException>(() => DemoLevelExport.Build(Spec with { CellSize = 5 }, Fine, AreaOf, World()));

    private static JsonDocument Export() => JsonDocument.Parse(DemoLevelExport.Build(Spec, Fine, AreaOf, World()));

    private static int AreaOf(NavCell cell) => Fine.Centre(cell).Y > 500 ? 1 : 0;

    private static List<string> Rows(JsonElement floor) =>
        [.. floor.GetProperty("rows").EnumerateArray().Select(r => r.GetString()!)];

    private static Vector3 Point(JsonElement value) => new(value[0].GetSingle(), value[1].GetSingle(), value[2].GetSingle());

    private static JsonElement World() => JsonDocument.Parse(/*lang=json,strict*/ """
        {"field": "f_9001_001", "maps": [9001],
         "ladders": [{"on": true, "flag": "0x10", "until": "0x20", "area": 0, "topArea": 1,
                      "bottom": [110, 0, 110], "top": [110, 1000, 710]}],
         "crossings": [{"kind": 6, "flag": "0x30", "at": [900, 0, 300], "land": [310, 1000, 710], "size": [200, 200, 100],
                        "area": 0, "landArea": 1},
                       {"kind": 6, "flag": null, "at": [410, 0, 210], "size": [40, 40, 100], "area": 0, "landArea": null}]}
        """).RootElement;

    private static string Level()
    {
        var ground = Enumerable.Range(0, 20).Select(z => new string('.', 40) + new string('#', 30) +
            (z < 10 ? new string('.', 10) : "")).ToList();
        var upper = Enumerable.Range(0, 40).Select(z => z >= 30 ? new string('.', 20) : "").ToList();
        static string List(IEnumerable<string> rows) => JsonSerializer.Serialize(rows);
        return $$$"""
            {"map": 9001, "origin": [0, 0, 0], "cellSize": 20,
             "floors": [{"height": 0, "rows": {{{List(ground)}}}}, {"height": 1000, "rows": {{{List(upper)}}}}],
             "world": {"fields": [{"field": "f_9001_001", "maps": [9001]}]}, "things": [],
             "start": {"at": [10, 0, 10], "heading": 0}}
            """;
    }
}
