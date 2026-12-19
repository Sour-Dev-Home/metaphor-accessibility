namespace Metaphor.Features.Field.Tests;

/// <summary>#2111: on a day the game leaves to the player the objective key says so and leads nowhere; a gap in our data
/// still says "no marker", and a target of the game's still leads. The shipped rows are read from the game's scripts
/// (build 548ddc95, docs/findings/objective-free-days-and-night-static.md); no ear has checked them.</summary>
public sealed class ObjectiveFreeTimeTests
{
    private const int Map = 7;
    private const int Extra = 0x914;

    // Rows 0 to 2 start with flags 0x1165 to 0x1167; the top set flag, 0x1166, makes row 1 current.
    private readonly List<MainMissionRow> rows = [new(0x1165, "A0"), new(0x1166, "A1"), new(0x1167, "A2")];
    private readonly Dictionary<int, bool?> flags = new() { [0x1165] = true, [0x1166] = true };
    private readonly Dictionary<string, byte[]> archive = new()
    {
        // A marker of another row, so the field has points.
        [MapIconPoints.ArchivePath(1, 2, 0)] = MapIconPointsTests.File((100, 100, 4, 2)),
    };
    private Func<Func<FieldIconPoints?>, Task<FieldIconPoints?>> run = MapIconPointsTests.Inline;

    private ObjectiveGuide Guide(IReadOnlyList<FreeRow> free, params ObjectiveWaypoint[] waypoints) => new(
        flag => flags.GetValueOrDefault(flag, false), () => rows, map => map == Map ? (1, 2) : null,
        new MapIconPointSource(path => archive.GetValueOrDefault(path), _ => { }, work => run(work)),
        new FittedMapToWorld(new Dictionary<string, MapConversion> { ["f_0001_002"] = new(0, 0, 10, 10) }), waypoints,
        free: free);

    private static FieldPose At() => new(0, 10, 0, 0);

    [Fact]
    public void OnAFreeDayItSaysSoAndLeadsNowhere()
    {
        var answer = Guide([new("f_0001_002", 1)]).Find(Map, At());

        Assert.Equal("Your time is free; no set place to go", answer.Text);
        Assert.Null(answer.Target);
        Assert.True(answer.Free);
        Assert.False(answer.Unread);
    }

    [Fact]
    public void ADraftSuchAsAShopsDoorOutDoesntLeadThen() =>
        Assert.True(Guide([new("f_0001_002", 1)], Waypoint(draft: true)).Find(Map, At()).Free);

    [Fact]
    public void AnUnlistedRowOrFieldIsAGapAndKeepsItsWords()
    {
        Assert.Equal(ObjectiveGuide.NoMarkerText, Guide([]).Find(Map, At()).Text);
        Assert.Equal(ObjectiveGuide.NoMarkerText, Guide([new("f_0001_002", 2)]).Find(Map, At()).Text);
        Assert.Equal(ObjectiveGuide.NoMarkerText, Guide([new("f_0001_003", 1)]).Find(Map, At()).Text);
    }

    [Fact]
    public void AMarkerOfTheGamesForTheRowStillLeads()
    {
        archive[MapIconPoints.ArchivePath(1, 2, 0)] = MapIconPointsTests.File((100, 100, 4, 1));

        Assert.Equal(1000, Guide([new("f_0001_002", 1)]).Find(Map, At()).Target!.Unit.X);
        Assert.Equal(1000, Guide([new("f_0001_002", 1)], Waypoint(draft: true)).Find(Map, At()).Target!.Unit.X);
    }

    [Fact]
    public void APlaceLoggedByHandStillLeads() =>
        Assert.Equal(500, Guide([new("f_0001_002", 1)], Waypoint(draft: false)).Find(Map, At()).Target!.Unit.X);

    // The game may have a marker here: what the file holds isn't known yet, or never is.
    [Fact]
    public void BeforeTheMarkersAreReadItIsntSaid()
    {
        run = _ => new TaskCompletionSource<FieldIconPoints?>().Task;
        Assert.Equal(ObjectiveGuide.LoadingText, Guide([new("f_0001_002", 1)], Waypoint(draft: true)).Find(Map, At()).Text);

        run = _ => Task.FromResult<FieldIconPoints?>(null);
        Assert.Equal(ObjectiveGuide.NoMarkerText, Guide([new("f_0001_002", 1)]).Find(Map, At()).Text);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(null, false)]
    public void ARowMayNeedAFlagThatReadsOn(bool? extra, bool free)
    {
        flags[Extra] = extra;

        Assert.Equal(free, Guide([new("f_0001_002", 1, Extra)]).Find(Map, At()).Free);
    }

    [Theory]
    [InlineData("""{ "field": "f_0001_002" }""")]
    [InlineData("""{ "field": "f_0001_002", "row": 19, "x": 1 }""")]
    [InlineData("""{ "field": "f_0001_002", "row": 19, "after": "0x1185" }""")]
    [InlineData("""{ "field": "f_0001_002", "row": 19, "build": "new" }""")]
    public void AFreeRowOutsideTheSchemaIsRefused(string row) =>
        Assert.Throws<FormatException>(() => ObjectiveData.ParseFreeRows($$"""{ "waypoints": [], "free": [ {{row}} ] }"""));

    [Fact]
    public void AFileWithoutFreeRowsHasNone() => Assert.Empty(ObjectiveData.ParseFreeRows("""{ "waypoints": [] }"""));

    /// <summary>The shipped rows, loaded as the field module does.</summary>
    [Fact]
    public void TheShippedFreeRowsAreTheChaptersFreeDays()
    {
        var data = ObjectiveData.Load(
            Path.Combine(ObjectiveDataTests.RepositoryRoot(), "data", "objectives"), problem => Assert.Fail(problem));

        string[] town = ["f_0001_001", "f_0001_002", "f_0001_003", "f_0011_001", "f_0011_002", "f_0011_003", "f_0011_004",
            "f_0011_005", "f_0011_006", "f_0011_007", "f_0011_008", "f_0011_010"];
        // Chapter 4 (#2230): the second town, its tavern and the runner before the sandworm, the runner after it.
        string[] second = ["f_0002_001", "f_0002_002", "f_0002_003", "f_0002_004", "f_0012_001", "f_0012_002", "f_0030_001",
            "f_0031_001"];
        // Chapter 7 (#2233): Brilhaven's three streets, the Spider's Den and the tavern.
        string[] brilhaven = ["f_0003_001", "f_0003_002", "f_0003_003", "f_0013_001", "f_0013_002"];
        // Chapter 8 (#2234): the village and its two inns.
        string[] village = ["f_0004_001", "f_0014_001", "f_0014_002"];
        // Chapter 9 (#2235): the mountain town's four maps and its tavern's two rooms.
        string[] mountain = ["f_0005_001", "f_0005_002", "f_0005_003", "f_0005_004", "f_0015_001", "f_0015_002"];
        Assert.Equal(
            [.. town.Select(field => new FreeRow(field, 19)), new("f_0030_001", 27, Extra), new("f_0031_001", 27, Extra),
                .. second.Select(field => new FreeRow(field, 33)), new("f_0030_001", 35), new("f_0031_001", 35),
                // Chapter 6 (#2232): the days after the waterway in the second town, then the runner's trip to Brilhaven.
                .. second.Select(field => new FreeRow(field, 42)), new("f_0030_001", 43, Extra), new("f_0031_001", 43, Extra),
                // Chapter 7 (#2233): the days after the warship and the day of its second night in Brilhaven, then the
                // runner's two trips to the village.
                .. brilhaven.Select(field => new FreeRow(field, 50)), new("f_0030_001", 50), new("f_0031_001", 50),
                .. brilhaven.Select(field => new FreeRow(field, 51)),
                new("f_0030_001", 56), new("f_0031_001", 56), new("f_0030_001", 58), new("f_0031_001", 58),
                // Chapter 8 (#2234): the days after the temple in the village, its two inns and the runner, then the
                // runner's trip to the mountain town.
                .. village.Select(field => new FreeRow(field, 65)), new("f_0030_001", 65), new("f_0031_001", 65),
                new("f_0030_001", 68), new("f_0031_001", 68),
                // Chapter 9 (#2235): the ten days before the trip back, in the mountain town and the runner.
                .. mountain.Select(field => new FreeRow(field, 78)), new("f_0030_001", 78), new("f_0031_001", 78),
                // Chapter 11 (#2237): the days from the capital's dungeon to the deadline, in the capital and the runner.
                .. town.Select(field => new FreeRow(field, 90)), new("f_0030_001", 90), new("f_0031_001", 90)],
            data.FreeRows);
    }

    private static ObjectiveWaypoint Waypoint(bool draft) => new("f_0001_002", 1, 500, 500, Draft: draft);
}
