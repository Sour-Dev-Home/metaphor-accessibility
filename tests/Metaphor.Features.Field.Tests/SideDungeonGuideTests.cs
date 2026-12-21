namespace Metaphor.Features.Field.Tests;

/// <summary>The objective key in a side dungeon (#2420): with its setting on, a side dungeon's field with no marker for
/// the row leads to the game's kind-6 icon points there. Made-up flags, rows, field numbers and points only.</summary>
[Trait("Category", "Unit")]
public sealed class SideDungeonGuideTests
{
    private const int Map = 7;

    private readonly List<MainMissionRow> rows = [new(0x1165, "A0"), new(0x1166, "A1")];
    private readonly HashSet<int> set = [0x1165, 0x1166];
    private readonly Dictionary<string, byte[]> archive = [];
    private (int A, int B) file = (180, 99);
    private bool on = true;
    private List<ObjectiveWaypoint> waypoints = [];

    private ObjectiveGuide Guide() => new(
        flag => set.Contains(flag), () => rows, map => map == Map ? file : null,
        new MapIconPointSource(path => archive.GetValueOrDefault(path), _ => { }, MapIconPointsTests.Inline),
        new FittedMapToWorld(new Dictionary<string, MapConversion>
        {
            [MapIconPoints.FieldName(file.A, file.B)] = new(0, 0, 10, 10),
        }),
        waypoints, sideDungeons: () => on);

    private void Points(params (int X, int Y, int Kind, int Index)[] points) =>
        archive[MapIconPoints.ArchivePath(file.A, file.B, 0)] = MapIconPointsTests.File(points);

    private static FieldPose At(float x, float z) => new(x, 10, z, 0);

    [Fact]
    public void ASideDungeonsKindSixPointIsTheTarget()
    {
        Points((100, 100, 6, 0), (500, 500, 6, 0));

        var unit = Guide().Find(Map, At(0, 0)).Target!.Unit;

        Assert.Equal((1000f, 1000f), (unit.X, unit.Z));
        Assert.Equal(ObjectiveGuide.TargetName, unit.Name);
    }

    [Fact]
    public void WithTheSettingOffAKindSixPointIsNotTheTarget()
    {
        on = false;
        Points((100, 100, 6, 0));

        Assert.Equal(ObjectiveGuide.NoMarkerText, Guide().Find(Map, At(0, 0)).Text);
    }

    [Fact]
    public void AMainDungeonsKindSixPointIsNotTheTarget()
    {
        // A story dungeon's field (DungeonMissionFlags.IsStoryDungeon) keeps its guidance: kind-6 points there lead nowhere.
        file = (155, 99);
        Points((100, 100, 6, 0));

        Assert.Equal(ObjectiveGuide.NoMarkerText, Guide().Find(Map, At(0, 0)).Text);
    }

    [Fact]
    public void TheRowsOwnMarkerWinsOverAKindSixPoint()
    {
        Points((100, 100, 6, 0), (300, 300, 4, 1));

        var unit = Guide().Find(Map, At(0, 0)).Target!.Unit;

        Assert.Equal((3000f, 3000f), (unit.X, unit.Z));
    }

    [Fact]
    public void TheRowsWaypointWinsOverAKindSixPoint()
    {
        // A hand-written waypoint for the current row (row 1) on a side dungeon's field still leads.
        Points((100, 100, 6, 0));
        waypoints = [new(MapIconPoints.FieldName(file.A, file.B), 1, 4000, 4000)];

        var unit = Guide().Find(Map, At(0, 0)).Target!.Unit;

        Assert.Equal((4000f, 4000f), (unit.X, unit.Z));
    }

    [Theory]
    [InlineData(170, true)]
    [InlineData(186, true)]
    [InlineData(176, false)]
    [InlineData(169, false)]
    [InlineData(187, false)]
    [InlineData(155, false)]
    public void TheSideDungeonsAreFilesOneSeventyToOneEightySixButOneSeventySix(int fileA, bool side) =>
        Assert.Equal(side, SideDungeons.Holds(fileA));
}
