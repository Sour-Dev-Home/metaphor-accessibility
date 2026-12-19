namespace Metaphor.Features.Field.Tests;

/// <summary>Gating a waypoint or a field's markers by a dungeon mission flag (#1582): one row can have several targets
/// on one map, one per step of the story, so <c>O</c> guides only to those valid for the flags. Made-up rows, fields
/// and points; the flags are the dungeon table's range.</summary>
[Trait("Category", "Unit")]
public sealed class ObjectiveGatingTests
{
    private const int Map = 7;
    private const int Step = 0x3c0f;

    private readonly List<MainMissionRow> rows = [new(0x1165, "A0"), new(0x1166, "A1")];
    private readonly HashSet<int> set = [0x1165, 0x1166];
    private readonly Dictionary<int, bool?> unread = [];
    private readonly Dictionary<string, byte[]> archive = [];
    private List<ObjectiveWaypoint> waypoints = [];
    private List<MarkerGate> gates = [];

    private ObjectiveGuide Guide() => new(
        flag => unread.TryGetValue(flag, out var state) ? state : set.Contains(flag), () => rows,
        map => map == Map ? (1, 2) : null,
        new MapIconPointSource(path => archive.GetValueOrDefault(path), _ => { }, MapIconPointsTests.Inline),
        new FittedMapToWorld(new Dictionary<string, MapConversion> { ["f_0001_002"] = new(0, 0, 10, 10) }),
        waypoints, markerGates: gates);

    private static FieldPose At(float x, float z) => new(x, 10, z, 0);

    private (float X, float Z) Target(float x, float z) =>
        Guide().Find(Map, At(x, z)).Target is { } target ? (target.Unit.X, target.Unit.Z) : (float.NaN, float.NaN);

    // A row-1 marker at world (1000, 1000), gated off once the step's flag is set; an "after" waypoint far away.
    private void MarkerThenWaypoint()
    {
        archive[MapIconPoints.ArchivePath(1, 2, 0)] = MapIconPointsTests.File((100, 100, 4, 1));
        gates = [new("f_0001_002", 1, new(null, Step))];
        waypoints = [new("f_0001_002", 1, 9000, 9000, new(Step, null))];
    }

    // #1698: the fort's shipped waypoints after the camp scene (0x3c0f), replayed from the 2026-12-05 run 3: the O press
    // after the scene and the one after the first fight. The fire-scene spot was skippable and is gone, so O leads to
    // the stairs from both: the first point of the route up to the door (#1582, 2026-12-08).
    [Theory]
    [InlineData(568f, 4036f)]
    [InlineData(73.6f, 6602.9f)]
    public void AfterTheFortsCampSceneOLeadsToTheStairs(float x, float z)
    {
        var json = File.ReadAllText(Path.Combine(ObjectiveDataTests.RepositoryRoot(), "data", "objectives",
            ObjectiveData.WaypointsFile));
        List<MainMissionRow> fortRows =
            [new(0x1165, "A0"), new(0x1166, "A1"), new(0x1168, "A2"), new(0x116a, "A3"), new(0x116c, "A4"), new(0x116e, "A5")];
        HashSet<int> fortFlags = [0x1165, 0x1166, 0x1168, 0x116a, 0x116c, 0x116e, 0x3c0c, 0x3c0d, 0x3c0e, 0x3c0f];
        var guide = new ObjectiveGuide(
            flag => fortFlags.Contains(flag), () => fortRows, map => map == 138 ? (150, 2) : null,
            new MapIconPointSource(_ => null, _ => { }, MapIconPointsTests.Inline),
            new FittedMapToWorld(new Dictionary<string, MapConversion>()),
            ObjectiveData.ParseWaypoints(json), markerGates: ObjectiveData.ParseMarkerGates(json));

        var target = guide.Find(138, At(x, z)).Target;

        Assert.NotNull(target);
        Assert.Equal((1198.1f, 9910.4f), (target.Unit.X, target.Unit.Z));
    }

    // #1708: a late-game side mission's first door, from the by-ear capture of 2026-12-05 (game build 548ddc95, report
    // log line quoted on issue #1708; no saved log, [NEEDS VERIFICATION by ear]). f_0178 is outside the f_015x story dungeons (DungeonMissionFlags.IsStoryDungeon), so the row is a main
    // mission row and the waypoint needs no dungeon gate.
    [Fact]
    public void MapThreeSevenOneRowEightyNineLeadsToTheSideMissionsFirstDoor()
    {
        var json = File.ReadAllText(Path.Combine(ObjectiveDataTests.RepositoryRoot(), "data", "objectives",
            ObjectiveData.WaypointsFile));
        var missionRows = Enumerable.Range(0, 90).Select(row => new MainMissionRow(MainMissionFlags.First + row, $"R{row}")).ToList();
        var guide = new ObjectiveGuide(
            flag => flag is >= MainMissionFlags.First and < MainMissionFlags.First + 90, () => missionRows, map => map == 371 ? (178, 41) : null,
            new MapIconPointSource(_ => null, _ => { }, MapIconPointsTests.Inline),
            new FittedMapToWorld(new Dictionary<string, MapConversion>()),
            ObjectiveData.ParseWaypoints(json), markerGates: ObjectiveData.ParseMarkerGates(json));

        var target = guide.Find(371, At(0, 0)).Target;

        Assert.NotNull(target);
        Assert.Equal((36.3f, 1438.1f), (target.Unit.X, target.Unit.Z));
    }

    // Chapter 10 (#2236, docs/findings/chapter10-story-steps-static.md, game build 548ddc95; not heard): row 89, the
    // capital's dungeon. By day O leads from map 1 to the runner's prompt, by night to the inn.
    [Theory]
    [InlineData(false, 3200f, -4091.1f)]
    [InlineData(true, -6606.8f, 2256.6f)]
    public void ChapterTenLeadsToTheRunnerByDayAndTheInnByNight(bool night, float x, float z)
    {
        var target = ChapterTen(1, 1, 1, 0x3c0c, night ? [0x1c2a] : []).Find(1, At(0, 0)).Target;

        Assert.NotNull(target);
        Assert.Equal((x, z), (target.Unit.X, target.Unit.Z));
    }

    // In the dungeon the game's kind-5 marker leads until its step's dungeon flag shuts its gate; then the draft at the
    // door leads, not the marker standing past it. Marker points at the shipped markers' places, made up in the test's
    // own map frame (world = -30000 + 10 * map).
    [Theory]
    // Map 574: #82 by the west door at row 82; at row 83 the last door, not #83 past it.
    [InlineData(574, 10, 0x3c5e, 1254, 3000, 82, -17460f, 0f)]
    [InlineData(574, 10, 0x3c5f, 1000, 5522, 83, -20000f, 23521.8f)]
    // Map 567: at row 77 the door on, not #77 on the high floor past it.
    [InlineData(567, 3, 0x3c59, 3000, 4395, 77, 0f, 12125f)]
    // Map 571: at row 79 the door on, its #79 turned off.
    [InlineData(571, 7, 0x3c5b, 5641, 3354, 79, 24420.6f, 3500f)]
    public void ChapterTensDoorsLeadOnceTheMarkerIsPastThem(
        int map, int b, int top, int markerX, int markerZ, int marker, float x, float z)
    {
        var points = new Dictionary<string, byte[]>
        {
            [MapIconPoints.ArchivePath(161, b, 0)] = MapIconPointsTests.File((markerX, markerZ, 5, marker)),
        };

        var target = ChapterTen(map, 161, b, top, [], points).Find(map, At(0, 0)).Target;

        Assert.NotNull(target);
        Assert.Equal((x, z), (target.Unit.X, target.Unit.Z));
    }

    // Chapter 11 (#2237, docs/findings/chapter11-story-steps-static.md, game build 548ddc95; not heard): on the last
    // night (rows 91 and 92) O leads to the inn on maps 2 and 3, not to the #92 markers turned off there; on the last
    // day (row 93) to the runner's map table, and once the boss floor sets dungeon row 85, to the exit of map 58.
    [Theory]
    [InlineData(91, 1, 1, 1, -6606.8f, 2256.6f)]
    [InlineData(91, 2, 1, 2, -26042.7f, 6250.8f)]
    [InlineData(91, 3, 1, 3, -18196.1f, 26300.7f)]
    // Map 20, the inn: the first part of the chain to the bed.
    [InlineData(91, 20, 11, 1, 300f, 345.3f)]
    [InlineData(92, 20, 11, 1, 300f, 345.3f)]
    [InlineData(92, 2, 1, 2, -26042.7f, 6250.8f)]
    [InlineData(92, 3, 1, 3, -18196.1f, 26300.7f)]
    [InlineData(93, 114, 30, 1, 0f, 110f)]
    public void ChapterElevensLastNightAndDayLead(int row, int map, int a, int b, float x, float z)
    {
        // On maps 2 and 3 a #92 kind-4 marker, as the game's, made up in the test's frame (world = -30000 + 10 * map);
        // map 20 has none.
        var points = a == 1 && b is 2 or 3
            ? new Dictionary<string, byte[]>
            {
                [MapIconPoints.ArchivePath(a, b, 0)] = MapIconPointsTests.File((1000, 3000, 4, 92)),
            }
            : null;

        var target = ChapterEleven(row, map, a, b, 0x3c0c, points).Find(map, At(0, 0)).Target;

        Assert.NotNull(target);
        Assert.Equal((x, z), (target.Unit.X, target.Unit.Z));
    }

    // Once the dungeon's first floor sets dungeon row 84, the runner's table no longer leads.
    [Fact]
    public void ChapterElevensRunnerTableShutsInTheDungeon() =>
        Assert.Null(ChapterEleven(93, 114, 30, 1, 0x3c60).Find(114, At(0, 0)).Target);

    [Theory]
    [InlineData(0x3c60, false)]
    [InlineData(0x3c61, true)]
    public void ChapterElevensAcademyExitWaitsForTheBossFloor(int topDungeonFlag, bool leads)
    {
        var target = ChapterEleven(93, 58, 16, 1, topDungeonFlag).Find(58, At(0, 0)).Target;

        Assert.Equal(leads, target is { } t && (t.Unit.X, t.Unit.Z) == (-656.2f, 213.2f));
    }

    // Field rows 0 to row set, dungeon rows up to topDungeonFlag, and the given points.
    private static ObjectiveGuide ChapterEleven(
        int row, int map, int a, int b, int topDungeonFlag, Dictionary<string, byte[]>? points = null)
    {
        var json = File.ReadAllText(Path.Combine(ObjectiveDataTests.RepositoryRoot(), "data", "objectives",
            ObjectiveData.WaypointsFile));
        var missionRows = Enumerable.Range(0, row + 1)
            .Select(r => new MainMissionRow(MainMissionFlags.First + r, $"R{r}")).ToList();
        var field = $"f_{a:0000}_{b:000}";
        return new ObjectiveGuide(
            flag => flag is >= MainMissionFlags.First && flag <= MainMissionFlags.First + row ||
                flag is >= DungeonMissionFlags.FirstFlag && flag <= topDungeonFlag,
            () => missionRows, m => m == map ? (a, b) : null,
            new MapIconPointSource(path => points?.GetValueOrDefault(path), _ => { }, MapIconPointsTests.Inline),
            new FittedMapToWorld(new Dictionary<string, MapConversion> { [field] = new(-30000, -30000, 10, 10) }),
            ObjectiveData.ParseWaypoints(json), markerGates: ObjectiveData.ParseMarkerGates(json));
    }

    // Field rows 0 to 89 set, as in the #1708 test above, dungeon rows up to topDungeonFlag, and the given points.
    private static ObjectiveGuide ChapterTen(
        int map, int a, int b, int topDungeonFlag, int[] more, Dictionary<string, byte[]>? points = null)
    {
        var json = File.ReadAllText(Path.Combine(ObjectiveDataTests.RepositoryRoot(), "data", "objectives",
            ObjectiveData.WaypointsFile));
        var missionRows = Enumerable.Range(0, 90)
            .Select(row => new MainMissionRow(MainMissionFlags.First + row, $"R{row}")).ToList();
        var field = $"f_{a:0000}_{b:000}";
        return new ObjectiveGuide(
            flag => flag is >= MainMissionFlags.First and < MainMissionFlags.First + 90 ||
                flag is >= DungeonMissionFlags.FirstFlag && flag <= topDungeonFlag || more.Contains(flag),
            () => missionRows, m => m == map ? (a, b) : null,
            new MapIconPointSource(path => points?.GetValueOrDefault(path), _ => { }, MapIconPointsTests.Inline),
            new FittedMapToWorld(new Dictionary<string, MapConversion> { [field] = new(-30000, -30000, 10, 10) }),
            ObjectiveData.ParseWaypoints(json), markerGates: ObjectiveData.ParseMarkerGates(json));
    }

    [Fact]
    public void BeforeTheStepTheMarkerLeadsAndTheLaterWaypointWaits()
    {
        MarkerThenWaypoint();

        Assert.Equal((1000f, 1000f), Target(0, 0));
        // Standing on the marker is arriving, not a turn toward the waypoint that isn't due yet.
        Assert.Equal(ObjectiveGuide.ArrivedText, Guide().Find(Map, At(1000, 1000)).Text);
    }

    [Fact]
    public void AfterTheStepTheDoneMarkerIsDroppedForTheWaypoint()
    {
        MarkerThenWaypoint();
        set.Add(Step);

        // The marker is nearer, but its step is done.
        Assert.Equal((9000f, 9000f), Target(1000, 1000));
    }

    [Fact]
    public void TheMapCursorStopsMarkingADoneMarkerAsTheObjective()
    {
        MarkerThenWaypoint();

        Assert.Equal([(1000f, 1000f, true)], Guide().Marks(Map, 10));
        set.Add(Step);
        Assert.Equal([(1000f, 1000f, false)], Guide().Marks(Map, 10));
    }

    [Fact]
    public void AMarkerGateOnAnotherRowOrFieldLeavesTheMarker()
    {
        archive[MapIconPoints.ArchivePath(1, 2, 0)] = MapIconPointsTests.File((100, 100, 4, 1));
        gates = [new("f_0001_002", 2, new(null, Step)), new("f_0001_003", 1, new(null, Step))];
        set.Add(Step);

        Assert.Equal((1000f, 1000f), Target(0, 0));
    }

    [Fact]
    public void WithEveryTargetGatedOffNoMarkerIsSaid()
    {
        archive[MapIconPoints.ArchivePath(1, 2, 0)] = MapIconPointsTests.File((100, 100, 4, 1));
        gates = [new("f_0001_002", 1, new(null, Step))];
        waypoints = [new("f_0001_002", 1, 9000, 9000, new(Step + 1, null))];
        set.Add(Step);

        Assert.Equal(ObjectiveGuide.NoMarkerText, Guide().Find(Map, At(0, 0)).Text);
    }

    [Fact]
    public void AWaypointWithBothBoundsGuidesOnlyBetweenThem()
    {
        waypoints = [new("f_0001_002", 1, 500, 500, new(Step, Step + 1)), new("f_0001_002", 1, 9000, 9000)];

        Assert.Equal((9000f, 9000f), Target(0, 0));
        set.Add(Step);
        Assert.Equal((500f, 500f), Target(0, 0));
        set.Add(Step + 1);
        Assert.Equal((9000f, 9000f), Target(0, 0));
    }

    [Fact]
    public void AFlagThatCantBeReadLeavesTheTargetOpen()
    {
        waypoints = [new("f_0001_002", 1, 500, 500, new(Step, null))];
        unread[Step] = null;

        Assert.Equal((500f, 500f), Target(0, 0));
    }
}
