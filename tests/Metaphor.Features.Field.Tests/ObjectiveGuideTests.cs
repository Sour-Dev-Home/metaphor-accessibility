using Metaphor.Core.Navigation;
using Metaphor.Core.Tests.Navigation;

namespace Metaphor.Features.Field.Tests;

/// <summary>"Guide me to the objective" (#652): the current field objective's row picks its markers on the map's field,
/// converted to world by a fitted conversion, plus hand-written waypoints; the nearest is the beacon's target. Made-up
/// flags, rows, fields and points only.</summary>
[Trait("Category", "Unit")]
public sealed class ObjectiveGuideTests
{
    private const int Map = 7;

    // Rows 0 to 2 start with flags 0x1165 to 0x1167; the top set flag picks the row.
    private readonly List<MainMissionRow> rows =
        [new(0x1165, "A0"), new(0x1166, "A1"), new(0x1167, "A2")];

    private readonly HashSet<int> set = [0x1165, 0x1166];
    private readonly Dictionary<string, byte[]> archive = [];
    private IMapToWorld conversion = FittedMapToWorld.Empty;
    private List<ObjectiveWaypoint> waypoints = [];
    private Func<Func<FieldIconPoints?>, Task<FieldIconPoints?>> run = MapIconPointsTests.Inline;
    private WalkGraph? graph;

    private ObjectiveGuide Guide() => new(
        flag => set.Contains(flag), () => rows, map => map == Map ? (1, 2) : null,
        new MapIconPointSource(path => archive.GetValueOrDefault(path), _ => { }, run), conversion, waypoints,
        (a, b) => (a, b) == (1, 2) ? graph : null);

    // Map 7's minimap record, as the default conversion: x = 1000 - 10 px, z = 2000 - 10 py.
    private static MiniMapFrameSource Minimap(Func<Action, Task>? run = null) => new(
        () => (MiniMapFramesTests.Sets((Map, [(5, 0)])), MiniMapFramesTests.Data((5, 1000, 2000, 10))), _ => { },
        run ?? MiniMapFramesTests.Inline);

    private void Points(params (int X, int Y, int Kind, int Index)[] points) =>
        archive[MapIconPoints.ArchivePath(1, 2, 0)] = MapIconPointsTests.File(points);

    private static FittedMapToWorld Fit(double originX, double originZ, double scaleX, double scaleZ) =>
        new(new Dictionary<string, MapConversion> { ["f_0001_002"] = new(originX, originZ, scaleX, scaleZ) });

    private static FieldPose At(float x, float z) => new(x, 10, z, 0);

    [Fact]
    public void TheNearestMarkerForTheCurrentRowIsTheTarget()
    {
        Points((100, 100, 4, 1), (500, 500, 4, 1), (110, 110, 4, 2), (120, 120, 5, 1));
        conversion = Fit(0, 0, 10, 10);

        var answer = Guide().Find(Map, At(4000, 4000));

        var unit = answer.Target!.Unit;
        Assert.Equal((5000f, 5000f), (unit.X, unit.Z));
        Assert.Equal(10, unit.Y);
        Assert.Equal(ObjectiveGuide.TargetName, unit.Name);
    }

    [Fact]
    public void TheMapCursorGetsEveryIconPointInWorldWithTheCurrentObjectivesMarked()
    {
        // #877: every kind, not only the objective's; row 1 is the current one.
        Points((100, 100, 4, 1), (110, 110, 4, 2), (120, 120, 5, 1));
        conversion = Fit(0, 0, 10, 10);

        var marks = Guide().Marks(Map, 10);

        Assert.Equal([(1000f, 1000f, true), (1100f, 1100f, false), (1200f, 1200f, false)], marks);
        Assert.Empty(Guide().Marks(Map + 1, 10));
        Assert.Empty(Guide().Marks(null, 10));
    }

    [Fact]
    public void AMarkerWithNoConversionIsNotReady()
    {
        Points((100, 100, 4, 1));

        Assert.Equal(new ObjectiveAnswer(null, ObjectiveGuide.NotReadyText), Guide().Find(Map, At(0, 0)));
    }

    [Fact]
    public void TheMapsMinimapRecordPlacesItsMarkersByDefault()
    {
        Points((10, 20, 4, 1));
        conversion = new OverriddenMapToWorld(FittedMapToWorld.Empty, Minimap());

        var unit = Guide().Find(Map, At(0, 0)).Target!.Unit;

        Assert.Equal((900f, 1800f), (unit.X, unit.Z));
    }

    [Fact]
    public void AnOverrideForTheFieldWinsOverTheRecord()
    {
        Points((10, 20, 4, 1));
        conversion = new OverriddenMapToWorld(Fit(0, 0, 1, 1), Minimap());

        var unit = Guide().Find(Map, At(5000, 5000)).Target!.Unit;

        Assert.Equal((10f, 20f), (unit.X, unit.Z));
    }

    [Fact]
    public void AMapWithNoRecordIsNotReady()
    {
        Points((10, 20, 4, 1));
        conversion = new OverriddenMapToWorld(FittedMapToWorld.Empty, new MiniMapFrameSource(
            () => (MiniMapFramesTests.Sets((Map + 1, [(5, 0)])), MiniMapFramesTests.Data((5, 1000, 2000, 10))), _ => { },
            MiniMapFramesTests.Inline));

        Assert.Equal(new ObjectiveAnswer(null, ObjectiveGuide.NotReadyText), Guide().Find(Map, At(0, 0)));
    }

    [Fact]
    public void FramesStillLoadingAreSaid()
    {
        Points((10, 20, 4, 1));
        var gate = new TaskCompletionSource();
        conversion = Minimap(_ => gate.Task);

        Assert.Equal(ObjectiveGuide.LoadingText, Guide().Find(Map, At(0, 0)).Text);
    }

    [Fact]
    public void PollStartsTheFramesRead()
    {
        var started = 0;
        conversion = Minimap(load =>
        {
            started++;
            return MiniMapFramesTests.Inline(load);
        });

        Guide().Poll(() => null, 0);

        Assert.Equal(1, started);
    }

    [Fact]
    public void DescribeLogsEachMarkersWorldPointAndItsDistanceToTheMesh()
    {
        // Two 4 x 4 tiles of 10-unit cells, x 0 to 80, z 0 to 40: marker (97, 198) is at (30, 20), a cell corner, 7
        // units from each of its cells' middles; (0, 0) is at (1000, 2000), off the mesh and past the search.
        graph = new WalkGraph(NavMeshFile.Parse(NavBytes.File(
            [NavBytes.Layer.Open(0, 0).Entry(), NavBytes.Layer.Open(1, 0).Entry()], climb: 2))!);
        Points((97, 198, 4, 1), (0, 0, 4, 1), (5, 5, 4, 2));
        conversion = Minimap();

        var line = Guide().Describe("key", Map, new FieldPose(0, 0, 0, 0));

        Assert.EndsWith(" conversion=minimap:5(1000,2000,10) waypoints=0 variants=0 " +
            "points=(97,198 k=4 i=1) (0,0 k=4 i=1) (5,5 k=4 i=2) world=(97,198)->(30,20)r=7 (0,0)->(1000,2000)r=far",
            line, StringComparison.Ordinal);
    }

    [Fact]
    public void DescribeSaysTheMeshIsStillLoading()
    {
        Points((97, 198, 4, 1));
        conversion = Minimap();

        Assert.EndsWith(" world=(97,198)->(30,20)r=?", Guide().Describe("key", Map, null), StringComparison.Ordinal);
    }

    // #1097's capture on f_0150_004 (game build 548ddc95…, Steam 18330018): minimap record 161 (15119,3145,20), a
    // kind-5 point (1784,1264) index 1, dungeon flags 0x3c0d and 0x3c0c set, field row 1.
    private void LoggedDungeonArea()
    {
        set.UnionWith([0x3c0c, 0x3c0d]);
        conversion = new MiniMapFrameSource(
            () => (MiniMapFramesTests.Sets((Map, [(161, 0)])), MiniMapFramesTests.Data((161, 15119, 3145, 20))), _ => { },
            MiniMapFramesTests.Inline);
    }

    [Fact]
    public void WhereTheFloorsDifferTheMarkerLandsInThePlayersPartOfTheMap()
    {
        // #1871 row 26: map 114's two minimap floors (records 1421 and 1422, game build 548ddc95…) lay the row's marker
        // 4,930 units apart; the player in the ship's lower part, at the deck height of both, is guided to the near one.
        conversion = new MiniMapFrameSource(
            () => (MiniMapFramesTests.Sets((Map, [(1421, -1000), (1422, 0)])),
                MiniMapFramesTests.Data((1421, 3294, -2747, 3), (1422, 3294, 2183, 3))), _ => { },
            MiniMapFramesTests.Inline);
        Points((1097, 1198, 4, 1));

        var unit = Guide().Find(Map, new FieldPose(-113.2f, 400.8f, -5547.2f, 0)).Target!.Unit;

        Assert.Equal((3f, -6341f), (unit.X, unit.Z));
    }

    [Fact]
    public void AKindFivePointOfTheCurrentDungeonRowIsTheTarget()
    {
        LoggedDungeonArea();
        Points((1784, 1264, 5, 1));

        var unit = Guide().Find(Map, At(3175.9f, -19265.4f)).Target!.Unit;

        Assert.Equal((-20561f, -22135f), (unit.X, unit.Z));
    }

    [Fact]
    public void ADungeonRowsPointInAnotherListedVariantIsTheTarget()
    {
        // #652: the fort (f_0150_002) keeps dungeon row 2 in _000 and rows 3 and 4 in _002, and the game loads both.
        LoggedDungeonArea();
        set.UnionWith([0x3c0e, 0x3c0f]);
        Points((824, 1145, 5, 2));
        archive[MapIconPoints.ArchivePath(1, 2, 2)] = MapIconPointsTests.File((1108, 698, 5, 3), (1588, 762, 5, 4));
        archive[MapIconPoints.ExistingPath] = MapIconPointsTests.Existing((1, 2, 0), (1, 2, 2));

        var unit = Guide().Find(Map, At(3175.9f, -19265.4f)).Target!.Unit;

        Assert.Equal((15119f - (1108 * 20), 3145f - (698 * 20)), (unit.X, unit.Z));
    }

    [Fact]
    public void AKindFivePointOfAnEarlierDungeonRowIsNotTheTarget()
    {
        LoggedDungeonArea();
        Points((1784, 1264, 5, 0), (10, 10, 4, 2));

        Assert.Equal(ObjectiveGuide.NoMarkerText, Guide().Find(Map, At(0, 0)).Text);
    }

    [Fact]
    public void AKindFivePointWithNoDungeonFlagSetIsNotTheTarget()
    {
        Points((1784, 1264, 5, 1));
        conversion = Fit(0, 0, 1, 1);

        Assert.Equal(ObjectiveGuide.NoMarkerText, Guide().Find(Map, At(0, 0)).Text);
    }

    [Fact]
    public void TheMapCursorAndTheLogMarkTheCurrentKindFivePoint()
    {
        LoggedDungeonArea();
        Points((1784, 1264, 5, 1), (1784, 1264, 5, 0));

        Assert.Equal([(-20561f, -22135f, true), (-20561f, -22135f, false)], Guide().Marks(Map, 10));
        Assert.EndsWith(" world=(1784,1264)->(-20561,-22135)r=?", Guide().Describe("key", Map, null),
            StringComparison.Ordinal);
    }

    [Fact]
    public void AFieldWithNoIconPointsSaysToExplore()
    {
        // f_0150_001 has no icon point file: "0 icon points (no file)".
        conversion = Fit(0, 0, 1, 1);

        Assert.Equal(ObjectiveGuide.NoPointsText, Guide().Find(Map, At(0, 0)).Text);
    }

    [Fact]
    public void AnUnknownFieldIsNotReady() =>
        Assert.Equal(ObjectiveGuide.NotReadyText, Guide().Find(Map + 1, At(0, 0)).Text);

    [Fact]
    public void NoMarkerAndNoWaypointForTheRowIsSaid()
    {
        Points((100, 100, 4, 2));
        conversion = Fit(0, 0, 1, 1);

        Assert.Equal(ObjectiveGuide.NoMarkerText, Guide().Find(Map, At(0, 0)).Text);
    }

    [Fact]
    public void AHandWrittenWaypointGuidesARowWithNoMarker()
    {
        waypoints = [new("f_0001_002", 1, 900, -900), new("f_0001_002", 2, 1, 1), new("f_0001_003", 1, 1, 1)];

        var unit = Guide().Find(Map, At(0, 0)).Target!.Unit;

        Assert.Equal((900f, -900f), (unit.X, unit.Z));
    }

    // #1097: a draft guides as a hand-placed waypoint does, with the same name and target.
    [Fact]
    public void ADraftWaypointGuidesARowWithNoMarkerAsAnyWaypointDoes()
    {
        waypoints = [new("f_0001_002", 1, 900, -900, Draft: true)];
        var draft = Guide().Find(Map, At(0, 0));
        waypoints = [new("f_0001_002", 1, 900, -900)];
        var placed = Guide().Find(Map, At(0, 0));

        Assert.Equal((900f, -900f), (draft.Target!.Unit.X, draft.Target.Unit.Z));
        Assert.Equal(placed.Target!.Unit, draft.Target.Unit);
        Assert.Equal(placed.Text, draft.Text);
    }

    // #1097: a draft is our guess; the game's own marker for the row wins even when the draft is nearer.
    [Fact]
    public void TheGamesMarkerWinsOverANearerDraft()
    {
        Points((500, 500, 4, 1));
        conversion = Fit(0, 0, 10, 10);
        waypoints = [new("f_0001_002", 1, 10, 10, Draft: true)];

        var unit = Guide().Find(Map, At(0, 0)).Target!.Unit;

        Assert.Equal((5000f, 5000f), (unit.X, unit.Z));
    }

    // #1871 row 23: the game's marker is a building icon far off the ground (f_0001_003); an "off" marker gate leaves it
    // out, so the draft at the door guides.
    [Fact]
    public void AMarkerGateSetOffLetsADraftGuideInsteadOfTheGamesMarker()
    {
        Points((500, 500, 4, 1));
        conversion = Fit(0, 0, 10, 10);
        waypoints = [new("f_0001_002", 1, 900, -900, Draft: true)];

        var unit = new ObjectiveGuide(
            flag => set.Contains(flag), () => rows, map => map == Map ? (1, 2) : null,
            new MapIconPointSource(path => archive.GetValueOrDefault(path), _ => { }, run), conversion, waypoints,
            markerGates: [new MarkerGate("f_0001_002", 1, FlagGate.Off)]).Find(Map, At(0, 0)).Target!.Unit;

        Assert.Equal((900f, -900f), (unit.X, unit.Z));
    }

    [Fact]
    public void NoCurrentObjectiveIsSaid()
    {
        set.Clear();

        Assert.Equal(ObjectiveGuide.NoObjectiveText, Guide().Find(Map, At(0, 0)).Text);
    }

    [Fact]
    public void StandingOnTheNearestOneIsSaid()
    {
        waypoints = [new("f_0001_002", 1, 100, 100)];

        Assert.Equal(ObjectiveGuide.ArrivedText, Guide().Find(Map, At(150, 150)).Text);
    }

    [Fact]
    public void MarkersStillLoadingAreSaid()
    {
        var gate = new TaskCompletionSource<FieldIconPoints?>();
        run = _ => gate.Task;

        Assert.Equal(ObjectiveGuide.LoadingText, Guide().Find(Map, At(0, 0)).Text);
    }

    [Fact]
    public void PollStartsTheFieldsReadAtMostOnceASecond()
    {
        var starts = 0;
        run = load =>
        {
            starts++;
            return Task.FromResult(load());
        };
        var guide = Guide();
        var mapReads = 0;
        int? Read()
        {
            mapReads++;
            return Map;
        }

        guide.Poll(Read, 1000);
        guide.Poll(Read, 1500);
        guide.Poll(Read, 2000);

        Assert.Equal(1, starts);
        Assert.Equal(2, mapReads);
    }

    [Fact]
    public void DescribeLogsWhatAMarkerWalkNeeds()
    {
        Points((1478, 1025, 4, 1), (7, 8, 5, 0));
        waypoints = [new("f_0001_002", 1, 1, 1)];

        var line = Guide().Describe("place", Map, new FieldPose(-2269.44f, 24, 8609.8f, 0));

        Assert.Equal("objective place map=7 field=f_0001_002 player=(-2269.4,24,8609.8) row=1 flag=0x1166 " +
            "dungeonFlags=none kind5=i=0->0x3c0c:0 conversion=none waypoints=1 variants=0 points=(1478,1025 k=4 i=1) (7,8 k=5 i=0) " +
            "world=(1478,1025)->none", line);
    }

    // #652, #1097: the record key's line holds an entry the waypoints file reads back as this spot for the row.
    [Fact]
    public void RecordLogsAWaypointEntryTheWaypointsFileReadsBack()
    {
        var record = Guide().Record(Map, new FieldPose(-2269.44f, 24, 8609.8f, 0));

        Assert.Equal("waypoint map=7 field=f_0001_002 row=1 flag=0x1166 dungeonFlags=none player=(-2269.4,24,8609.8) " +
            "entry={ \"field\": \"f_0001_002\", \"row\": 1, \"x\": -2269.4, \"z\": 8609.8 }", record.Line);
        var entry = record.Line[(record.Line.IndexOf("entry=", StringComparison.Ordinal) + "entry=".Length)..];
        var read = Assert.Single(ObjectiveData.ParseWaypoints($$"""{ "waypoints": [ {{entry}} ] }"""));
        Assert.Equal(new ObjectiveWaypoint("f_0001_002", 1, -2269.4f, 8609.8f), read);
        Assert.Equal(read, record.Entry);
    }

    // The F9 line names the dungeon flags too, so two spots on one row tell apart (#652).
    [Fact]
    public void RecordNamesTheDungeonFlags()
    {
        set.Add(0x3c98);
        set.Add(0x3c10);

        Assert.Contains(" flag=0x1166 dungeonFlags=0x3c98,0x3c10 player=", Guide().Record(Map, At(1, 2)).Line,
            StringComparison.Ordinal);
    }

    // A scene-start candidate is the F9 line under its own head (#652).
    [Fact]
    public void RecordUnderAnotherHeadKeepsTheLine()
    {
        var record = Guide().Record(Map, At(1, 2), "waypoint-candidate why=scene scene=e01_004_001 age=40");

        Assert.Equal("waypoint-candidate why=scene scene=e01_004_001 age=40 map=7 field=f_0001_002 row=1 flag=0x1166 " +
            "dungeonFlags=none player=(1,10,2) entry={ \"field\": \"f_0001_002\", \"row\": 1, \"x\": 1, \"z\": 2 }",
            record.Line);
    }

    // The trail's read of where the player is in the objective's terms (#652).
    [Fact]
    public void SpotNamesTheFieldRowFlagAndDungeonFlags()
    {
        set.Add(0x3c0c);

        Assert.Equal(new ObjectiveSpot("f_0001_002", 1, "0x1166", "0x3c0c"), Guide().Spot(Map));
        Assert.Equal(new ObjectiveSpot(null, 1, "0x1166", "0x3c0c"), Guide().Spot(null));
    }

    [Fact]
    public void RecordWithNoObjectiveLogsNoEntry()
    {
        set.Clear();

        var record = Guide().Record(Map, At(1, 2));

        Assert.Null(record.Entry);
        Assert.Equal("waypoint map=7 field=f_0001_002 row=? flag=? dungeonFlags=none player=(1,10,2) entry=none", record.Line);
    }

    [Fact]
    public void RecordOnAnUnknownFieldOrWithNoPoseLogsNoEntry()
    {
        Assert.Equal("waypoint map=8 field=? row=1 flag=0x1166 dungeonFlags=none player=(1,10,2) entry=none",
            Guide().Record(Map + 1, At(1, 2)).Line);
        Assert.Null(Guide().Record(Map, null).Entry);
    }

    // A position the waypoints file would refuse is no entry.
    [Fact]
    public void RecordAtANonFinitePositionLogsNoEntry()
    {
        var record = Guide().Record(Map, At(float.NaN, 2));

        Assert.Null(record.Entry);
        Assert.EndsWith("entry=none", record.Line, StringComparison.Ordinal);
    }

    // #1215: f_0150_001's one script exit, collision_002, loads map 151; map 7 stands in for map 137.
    private bool exitsOn = true;
    private Func<Func<FieldScripts?>, Task<FieldScripts?>> exitRun = load => Task.FromResult(load());

    private void Exits(params (string Volume, float X, float Z, int Map)[] exits) =>
        Exits([.. exits.Select(exit => (exit.Volume, exit.X, exit.Z, exit.Map, 0xffff, 0xffff))]);

    private void Exits(params (string Volume, float X, float Z, int Map, int Requires, int Done)[] exits)
    {
        archive[FieldExits.HitPath(1, 2)] = FieldExitsTests.Hits([.. exits.Select(exit => (exit.Volume, exit.X, 0f, exit.Z))]);
        archive[FieldExits.TablePath(1, 2)] = FieldExitsTests.Table(0,
            [.. exits.Select(exit => (exit.Volume, "f" + exit.Volume, exit.Requires, exit.Done))]);
        archive[FieldExits.ScriptPath(1, 2)] = SquirrelMapCallsTests.Script(new("main", [], [],
            [.. exits.Select(exit => SquirrelMapCallsTests.Exit("f" + exit.Volume, exit.Map, 0))]));
    }

    // Map 8 is field f_0001_003 and map 9 f_0001_004, each a destination an exit can lead to.
    private ObjectiveGuide GuideWithExits(bool lookAhead = false)
    {
        var points = new MapIconPointSource(path => archive.GetValueOrDefault(path), _ => { }, run);
        return new(
            flag => set.Contains(flag), () => rows, map => map switch { Map => (1, 2), 8 => (1, 3), 9 => (1, 4), _ => null },
            points, conversion, waypoints, (a, b) => (a, b) == (1, 2) ? graph : null,
            new ExitFallback(new FieldExitSource((path, _) => archive.GetValueOrDefault(path), _ => { }, exitRun), () => exitsOn),
            ahead: lookAhead ? new ObjectiveFieldIndex(points, waypoints, []) : null);
    }

    [Fact]
    public void WithNoMarkerTheExitThatLeadsOnIsTheTarget()
    {
        conversion = Fit(0, 0, 1, 1);
        Exits(("collision_002", 9409, -19198.8f, 151));

        var target = GuideWithExits().Find(Map, At(24272.8f, -13257.2f)).Target!.Unit;

        Assert.Equal((9409f, -19198.8f, FieldExits.TargetName), (target.X, target.Z, target.Name));
    }

    [Fact]
    public void TheExitFallbackIsOffWithItsSetting()
    {
        conversion = Fit(0, 0, 1, 1);
        Exits(("collision_002", 9409, -19198.8f, 151));
        exitsOn = false;

        Assert.Equal(ObjectiveGuide.NoPointsText, GuideWithExits().Find(Map, At(0, 0)).Text);
    }

    [Fact]
    public void AMarkerForTheObjectiveWinsOverTheExit()
    {
        conversion = Fit(0, 0, 10, 10);
        Points((100, 100, 4, 1));
        Exits(("collision_002", 10, 10, 151));

        Assert.Equal(ObjectiveGuide.TargetName, GuideWithExits().Find(Map, At(0, 0)).Target!.Unit.Name);
    }

    [Fact]
    public void AMarkerThatCantBePlacedSaysSoRatherThanGuidingToAnExit()
    {
        Points((100, 100, 4, 1));
        Exits(("collision_002", 10, 10, 151));

        Assert.Equal(ObjectiveGuide.NotReadyText, GuideWithExits().Find(Map, At(0, 0)).Text);
    }

    [Fact]
    public void ExitsToDifferentMapsKeepTheNoMarkerLine()
    {
        conversion = Fit(0, 0, 1, 1);
        Exits(("a", 10, 10, 1), ("b", 20, 20, 2));

        Assert.Equal(ObjectiveGuide.NoPointsText, GuideWithExits().Find(Map, At(0, 0)).Text);
    }

    [Fact]
    public void AShutExitIsPassedOverForTheOpenOne()
    {
        // Row 1's flag 0x1166 is on and 0x1167 off: "locked" needs 0x1167, "used" is done by 0x1165.
        conversion = Fit(0, 0, 1, 1);
        Exits(("locked", 300, 300, 8, 0x1167, 0xffff), ("used", 400, 400, 9, 0xffff, 0x1165), ("open", 900, 900, 9, 0x1166, 0x2928));

        var target = GuideWithExits().Find(Map, At(0, 0)).Target!.Unit;

        Assert.Equal((900f, 900f), (target.X, target.Z));
    }

    [Fact]
    public void TheExitToAFieldWithTheObjectivesMarkerLeadsOnAmongExitsToDifferentMaps()
    {
        conversion = Fit(0, 0, 1, 1);
        archive[MapIconPoints.ArchivePath(1, 4, 0)] = MapIconPointsTests.File((5, 5, 4, 1));
        Exits(("near", 300, 300, 8), ("toward", 900, 900, 9));

        var guide = GuideWithExits();
        var target = guide.Find(Map, At(0, 0)).Target!.Unit;

        Assert.Equal((900f, 900f), (target.X, target.Z));
        Assert.EndsWith(" exits=near->8/0@(300,0,300) toward->9/0@(900,0,900) leadsOn=toward", guide.Describe("key", Map, At(0, 0)),
            StringComparison.Ordinal);
    }

    // #1593: row 1 has no marker here or anywhere, so the look-ahead rule picks the exit into row 2's field where two
    // exits to different maps would leave none leading on.
    [Fact]
    public void TheExitIntoALaterRowsFieldLeadsOnByTheLookAhead()
    {
        conversion = Fit(0, 0, 1, 1);
        waypoints = [new("f_0001_004", 2, 5, 5)];
        Exits(("near", 300, 300, 8), ("toward", 900, 900, 9));

        var without = GuideWithExits().Find(Map, At(0, 0));
        var with = GuideWithExits(lookAhead: true).Find(Map, At(0, 0)).Target!.Unit;

        Assert.Null(without.Target);
        Assert.Equal((900f, 900f), (with.X, with.Z));
    }

    // A field with a marker for the current row still wins over the look-ahead's, even when the later one is nearer.
    [Fact]
    public void TheExitIntoTheCurrentRowsFieldWinsOverALaterRows()
    {
        conversion = Fit(0, 0, 1, 1);
        archive[MapIconPoints.ArchivePath(1, 3, 0)] = MapIconPointsTests.File((5, 5, 4, 1));
        waypoints = [new("f_0001_004", 2, 5, 5)];
        Exits(("current", 900, 900, 8), ("later", 300, 300, 9));

        var target = GuideWithExits(lookAhead: true).Find(Map, At(0, 0)).Target!.Unit;

        Assert.Equal((900f, 900f), (target.X, target.Z));
    }

    // #2023: mid-dungeon a later row's field may lie behind the player, so only the current row's marker counts for an
    // exit through a shared function.
    [Fact]
    public void AnExitThroughASharedFunctionLeadsToTheCurrentRowsFieldButNotToALaterRows()
    {
        conversion = Fit(0, 0, 1, 1);
        waypoints = [new("f_0001_004", 2, 5, 5)];
        Exits(("w_1", 900, 900, 9));
        archive[FieldExits.ScriptPath(1, 2)] = SquirrelMapCallsTests.Script(new("main", [], [],
            SquirrelMapCallsTests.Wrapper("DNG_G_callfield", "Func_CallField_MapID"),
            SquirrelMapCallsTests.Exit("fw_1", 9, 0, "DNG_G_callfield")));

        Assert.Null(GuideWithExits(lookAhead: true).Find(Map, At(0, 0)).Target);

        archive[MapIconPoints.ArchivePath(1, 4, 0)] = MapIconPointsTests.File((5, 5, 4, 1));

        Assert.Equal(900f, GuideWithExits(lookAhead: true).Find(Map, At(0, 0)).Target!.Unit.X);
    }

    [Fact]
    public void TheSonarHearsTheExitThatLeadsOnAsAnExitOnlyWithTheFallback()
    {
        conversion = Fit(0, 0, 1, 1);
        Exits(("collision_002", 9409, -19198.8f, 151));

        var unit = GuideWithExits().ExitLeadingOn(Map, At(0, 0));

        Assert.Equal((9409f, -19198.8f, NearbyKind.Exit), (unit!.X, unit.Z, unit.Says));
        exitsOn = false;
        Assert.Null(GuideWithExits().ExitLeadingOn(Map, At(0, 0)));
        exitsOn = true;
        Points((100, 100, 4, 1));
        Assert.Null(GuideWithExits().ExitLeadingOn(Map, At(0, 0)));
    }

    [Fact]
    public void ExitsStillLoadingSayLoading()
    {
        conversion = Fit(0, 0, 1, 1);
        Exits(("collision_002", 10, 10, 151));
        exitRun = _ => new TaskCompletionSource<FieldScripts?>().Task;

        Assert.Equal(ObjectiveGuide.LoadingText, GuideWithExits().Find(Map, At(0, 0)).Text);
    }

    [Fact]
    public void AMarkerFileThatCantBeReadDoesntGuideToAnExit()
    {
        conversion = Fit(0, 0, 1, 1);
        archive[MapIconPoints.ArchivePath(1, 2, 0)] = [1, 2];
        Exits(("collision_002", 10, 10, 151));

        Assert.Equal(ObjectiveGuide.NoMarkerText, GuideWithExits().Find(Map, At(0, 0)).Text);
    }

    [Fact]
    public void ExitsThatCantBeReadKeepTheNoMarkerLine()
    {
        conversion = Fit(0, 0, 1, 1);
        archive[FieldExits.HitPath(1, 2)] = [1, 2];
        archive[FieldExits.TablePath(1, 2)] = [1, 2];
        archive[FieldExits.ScriptPath(1, 2)] = [1, 2];
        var guide = GuideWithExits();

        Assert.Equal(ObjectiveGuide.NoPointsText, guide.Find(Map, At(0, 0)).Text);
        Assert.EndsWith(" exits=unreadable", guide.Describe("key", Map, null), StringComparison.Ordinal);
        Assert.EndsWith(" exits=no field", guide.Describe("key", null, null), StringComparison.Ordinal);
    }

    [Fact]
    public void StandingAtTheExitSaysSoAndNotThatTheObjectiveIsReached()
    {
        conversion = Fit(0, 0, 1, 1);
        Exits(("collision_002", 10, 10, 151));

        Assert.Equal("Already at the exit that leads on", GuideWithExits().Find(Map, At(10, 10)).Text);
    }

    [Fact]
    public void DescribeListsTheFieldsExitsWhenTheFallbackIsOn()
    {
        Exits(("collision_002", 9409, -19198.8f, 151));

        Assert.EndsWith(" exits=collision_002->151/0@(9409,0,-19199)", GuideWithExits().Describe("key", Map, null),
            StringComparison.Ordinal);
        exitsOn = false;
        Assert.EndsWith(" world=none exits=off", GuideWithExits().Describe("key", Map, null), StringComparison.Ordinal);
    }

    [Fact]
    public void PollReadsTheFieldsExitsAheadWhenTheFallbackIsOn()
    {
        var reads = 0;
        exitRun = load =>
        {
            reads++;
            return Task.FromResult(load());
        };
        var guide = GuideWithExits();
        exitsOn = false;

        guide.Poll(() => Map, 0);
        var whileOff = reads;
        exitsOn = true;
        guide.Poll(() => Map, 5000);

        Assert.Equal((0, 1), (whileOff, reads));
    }

    [Fact]
    public void DescribeSaysWhatIsUnknown() =>
        Assert.Equal("objective key map=? field=? player=? row=1 flag=0x1166 dungeonFlags=none kind5=none " +
            "conversion=none waypoints=0 " +
            "variants=? points=no field world=none", Guide().Describe("key", null, null));
}
