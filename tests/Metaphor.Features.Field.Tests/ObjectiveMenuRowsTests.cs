namespace Metaphor.Features.Field.Tests;

/// <summary>#1863: an objective row that advances through a menu says to use it, not "no marker".</summary>
public sealed class ObjectiveMenuRowsTests
{
    private const int Map = 7;

    // Rows 0 to 2 start with flags 0x1165 to 0x1167; the top set flag, 0x1166, makes row 1 current.
    private readonly List<MainMissionRow> rows = [new(0x1165, "A0"), new(0x1166, "A1"), new(0x1167, "A2")];
    private readonly HashSet<int> set = [0x1165, 0x1166];
    private readonly Dictionary<string, byte[]> archive = [];
    private bool on = true;

    private ObjectiveGuide Guide(IReadOnlyList<MenuRow> menus, params ObjectiveWaypoint[] waypoints) => new(
        flag => set.Contains(flag), () => rows, map => map == Map ? (1, 2) : null,
        new MapIconPointSource(path => archive.GetValueOrDefault(path), _ => { }, MapIconPointsTests.Inline),
        FittedMapToWorld.Empty, waypoints, menus: new ObjectiveMenuRows(menus, () => on));

    private static FieldPose At() => new(0, 10, 0, 0);

    [Fact]
    public void ARowThatAdvancesThroughAMenuSaysToUseIt()
    {
        var answer = Guide([new("f_0001_002", 1, "rest")]).Find(Map, At());

        Assert.Equal("Use the rest menu", answer.Text);
        Assert.Null(answer.Target);
    }

    [Fact]
    public void WithTheSettingOffOrAnotherRowItSaysWhatItDidBefore()
    {
        on = false;
        Assert.Equal(ObjectiveGuide.NoPointsText, Guide([new("f_0001_002", 1, "rest")]).Find(Map, At()).Text);
        on = true;
        Assert.Equal(ObjectiveGuide.NoPointsText, Guide([new("f_0001_002", 2, "rest")]).Find(Map, At()).Text);
        Assert.Equal(ObjectiveGuide.NoPointsText, Guide([new("f_0001_003", 1, "rest")]).Find(Map, At()).Text);
    }

    [Fact]
    public void AWaypointForTheRowStillLeads()
    {
        var answer = Guide([new("f_0001_002", 1, "rest")], new ObjectiveWaypoint("f_0001_002", 1, 500, 500)).Find(Map, At());

        Assert.NotNull(answer.Target);
    }

    [Fact]
    public void TheMenusListParsesAndAFileWithoutOneHasNone()
    {
        const string json = """
            { "waypoints": [], "menus": [ { "field": "f_3020_001", "row": 7, "menu": "rest", "build": "548ddc95" } ] }
            """;

        Assert.Equal([new MenuRow("f_3020_001", 7, "rest")], ObjectiveData.ParseMenuRows(json));
        Assert.Empty(ObjectiveData.ParseMenuRows("""{ "waypoints": [] }"""));
    }

    [Theory]
    [InlineData("""{ "waypoints": [], "menus": [ { "field": "f_3020_001", "row": 7 } ] }""")]
    [InlineData("""{ "waypoints": [], "menus": [ { "field": "f_3020_001", "row": 7, "menu": "Rest!" } ] }""")]
    [InlineData("""{ "waypoints": [], "menus": [ { "field": "f_3020_001", "menu": "rest" } ] }""")]
    [InlineData("""{ "waypoints": [], "menus": [ { "field": "f_3020_001", "row": 7, "menu": "rest", "x": 1 } ] }""")]
    public void AMenuRowOutsideTheSchemaIsRefused(string json) =>
        Assert.Throws<FormatException>(() => ObjectiveData.ParseMenuRows(json));

    /// <summary>The wiring: the shipped file's rest-area row loads through <see cref="ObjectiveData.Load"/>, the way the
    /// field module reads it, and the guide built from it says to use the menu.</summary>
    [Fact]
    public void TheShippedRestAreaRowLoadsAndIsSpoken()
    {
        var data = ObjectiveData.Load(
            Path.Combine(ObjectiveDataTests.RepositoryRoot(), "data", "objectives"), problem => Assert.Fail(problem));

        Assert.Contains(new MenuRow("f_3020_001", 7, "rest"), data.MenuRows);
        Assert.Equal("Use the rest menu", new ObjectiveMenuRows(data.MenuRows, () => true).Says("f_3020_001", 7));
        Assert.Null(new ObjectiveMenuRows(data.MenuRows, () => false).Says("f_3020_001", 7));
    }
}
