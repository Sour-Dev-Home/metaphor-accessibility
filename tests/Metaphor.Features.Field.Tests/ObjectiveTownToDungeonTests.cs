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

    [Theory]
    [InlineData(15)]
    [InlineData(18)]
    public void OnTheRowsBesideTheyDontGuide(int row) =>
        Assert.All(Enumerable.Range(1, 3), map => Assert.Null(Shipped(row).Find(map, new FieldPose(0, 0, 0, 0)).Target));

    // The shipped waypoints with objective row `row` current.
    private static ObjectiveGuide Shipped(int row)
    {
        var json = File.ReadAllText(Path.Combine(ObjectiveDataTests.RepositoryRoot(), "data", "objectives",
            ObjectiveData.WaypointsFile));
        List<MainMissionRow> rows =
            [.. Enumerable.Range(0, 40).Select(index => new MainMissionRow(MainMissionFlags.First + index, $"A{index}"))];
        return new(
            flag => flag <= MainMissionFlags.First + row, () => rows, map => map is >= 1 and <= 3 ? (1, map) : null,
            new MapIconPointSource(_ => null, _ => { }, MapIconPointsTests.Inline), FittedMapToWorld.Empty,
            ObjectiveData.ParseWaypoints(json), markerGates: ObjectiveData.ParseMarkerGates(json));
    }
}
