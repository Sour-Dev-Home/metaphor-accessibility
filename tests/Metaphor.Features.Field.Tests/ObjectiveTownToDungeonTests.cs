namespace Metaphor.Features.Field.Tests;

/// <summary>On rows 16 and 17 the town leads to the dungeon's way in on map 3 (#2110): the shipped drafts, from the game's
/// files (build 548ddc95, docs/findings/objective-draft-waypoints-chapter-1-static.md). No ear has checked them.</summary>
public class ObjectiveTownToDungeonTests
{
    [Theory]
    [InlineData(16, 1, -135.5f, 2f, 14990f)]
    [InlineData(17, 1, -135.5f, 2f, 14990f)]
    [InlineData(16, 2, -14093f, -713f, 21475.9f)]
    [InlineData(17, 2, -14093f, -713f, 21475.9f)]
    [InlineData(16, 3, -15592f, 24f, 38100f)]
    [InlineData(17, 3, -15592f, 24f, 38100f)]
    public void OLeadsTowardTheDungeon(int row, int map, float x, float y, float z)
    {
        var target = Shipped(row).Find(map, new FieldPose(0, 0, 0, 0)).Target;

        Assert.Equal((x, (float?)y, z), (target!.Unit.X, target.Height, target.Unit.Z));
    }

    // At night the dungeon is shut (0x1c2a): toward the inn's door on map 2 instead (#2111).
    [Theory]
    [InlineData(16, 1, -6606.8f, -187.2f, 2256.6f)]
    [InlineData(17, 1, -6606.8f, -187.2f, 2256.6f)]
    [InlineData(16, 2, -26042.7f, -2143f, 6250.8f)]
    [InlineData(17, 2, -26042.7f, -2143f, 6250.8f)]
    [InlineData(16, 3, -18196.1f, 0f, 26300.7f)]
    [InlineData(17, 3, -18196.1f, 0f, 26300.7f)]
    public void AtNightOLeadsTowardTheInn(int row, int map, float x, float y, float z)
    {
        var target = Shipped(row, night: true).Find(map, new FieldPose(0, 0, 0, 0)).Target;

        Assert.Equal((x, (float?)y, z), (target!.Unit.X, target.Height, target.Unit.Z));
    }

    // Row 20 on map 2: the way to map 3, whose volume ends the row, whichever of the game's two markers is nearer (#2111).
    [Theory]
    [InlineData(-25744, 5934)]
    [InlineData(-16490, 17098)]
    public void OnRowTwentyOLeadsToMapThree(float x, float z)
    {
        var markers = MapIconPointsTests.File((814, 497, 4, 20), (971, 816, 4, 20));

        Assert.Equal((-14093f, 21475.9f), Shipped(20, markers: markers).Find(2, new FieldPose(x, 0, z, 0)).Target is { } target
            ? (target.Unit.X, target.Unit.Z) : default);
    }

    [Theory]
    [InlineData(15)]
    [InlineData(18)]
    public void OnTheRowsBesideTheyDontGuide(int row) =>
        Assert.All(Enumerable.Range(1, 3), map => Assert.Null(Shipped(row).Find(map, new FieldPose(0, 0, 0, 0)).Target));

    // The shipped waypoints with objective row `row` current.
    private static ObjectiveGuide Shipped(int row, bool night = false, byte[]? markers = null)
    {
        var json = File.ReadAllText(Path.Combine(ObjectiveDataTests.RepositoryRoot(), "data", "objectives",
            ObjectiveData.WaypointsFile));
        List<MainMissionRow> rows =
            [.. Enumerable.Range(0, 40).Select(index => new MainMissionRow(MainMissionFlags.First + index, $"A{index}"))];
        return new(
            flag => flag <= MainMissionFlags.First + row || (night && flag == CalendarFlags.Night), () => rows, map => map is >= 1 and <= 3 ? (1, map) : null,
            new MapIconPointSource(_ => markers, _ => { }, MapIconPointsTests.Inline),
            new FittedMapToWorld(new Dictionary<string, MapConversion> { ["f_0001_002"] = new(988, 31786, -18, -18) }),
            ObjectiveData.ParseWaypoints(json), markerGates: ObjectiveData.ParseMarkerGates(json));
    }
}
