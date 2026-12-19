namespace Metaphor.Features.Field.Tests;

/// <summary>A row's open waypoints on a field are a route in file order (#1582): <c>O</c> leads to the first point
/// after the last one the player reached, not to the nearest. The fort's route is the shipped
/// <c>data/objectives/waypoints.json</c>, logged with <c>F9</c> by ear on 2026-12-08 (game build 548ddc95); the
/// made-up routes use made-up fields and numbers.</summary>
[Trait("Category", "Unit")]
public sealed class ObjectiveRouteTests
{
    private const int FortMap = 138;

    // f_0150_002 row 5's route, in order: up the stairs to the door (dungeon flag 0x3c0f the top), then on from past
    // the door to the objective (0x3c10 the top, set by the door's scene).
    private static readonly (float X, float Y, float Z)[] ToTheDoor =
        [(1198.1f, 0, 9910.4f), (-1633.7f, 1050, 9577.9f), (-3460.2f, 1425, 9873.3f), (-4232.8f, 2194.9f, 9000.8f)];

    private static readonly (float X, float Y, float Z)[] PastTheDoor =
        [(-3866, 2174, 8089), (-10052, 2774, 7223), (-10797.1f, 2775, 7168.6f)];

    private static readonly List<MainMissionRow> FortRows =
        [new(0x1165, "A0"), new(0x1166, "A1"), new(0x1168, "A2"), new(0x116a, "A3"), new(0x116c, "A4"), new(0x116e, "A5"),
         new(0x116f, "A6"), new(0x1170, "A7")];

    private readonly HashSet<int> set = [0x1165, 0x1166, 0x1168, 0x116a, 0x116c, 0x116e, 0x3c0c, 0x3c0d, 0x3c0e, 0x3c0f];

    private ObjectiveGuide Shipped()
    {
        var json = File.ReadAllText(Path.Combine(ObjectiveDataTests.RepositoryRoot(), "data", "objectives",
            ObjectiveData.WaypointsFile));
        return new(
            flag => set.Contains(flag), () => FortRows,
            map => map switch { FortMap => (150, 2), 374 => (150, 6), 139 => (151, 1), _ => null },
            new MapIconPointSource(_ => null, _ => { }, MapIconPointsTests.Inline),
            new FittedMapToWorld(new Dictionary<string, MapConversion>()),
            ObjectiveData.ParseWaypoints(json), markerGates: ObjectiveData.ParseMarkerGates(json));
    }

    private static FieldPose At((float X, float Y, float Z) spot) => new(spot.X, spot.Y, spot.Z, 0);

    private static (float X, float Y, float Z)? Target(ObjectiveGuide guide, int map, (float X, float Y, float Z) at) =>
        guide.Find(map, At(at)).Target is { } target ? (target.Unit.X, target.Unit.Y, target.Unit.Z) : null;

    [Fact]
    public void FromTheBottomOThenLeadsUpTheFortPointByPointToTheDoor()
    {
        var guide = Shipped();

        // After the first fight, on the ground floor (2026-12-05 run 3's O press).
        Assert.Equal(ToTheDoor[0], Target(guide, FortMap, (568, 150, 4036)));
        for (var reached = 0; reached < ToTheDoor.Length - 1; reached++)
        {
            Assert.Equal(ToTheDoor[reached + 1], Target(guide, FortMap, ToTheDoor[reached]));
        }
        Assert.Equal(ObjectiveGuide.ArrivedText, guide.Find(FortMap, At(ToTheDoor[^1])).Text);
    }

    [Fact]
    public void PastTheDoorOLeadsOnToTheObjective()
    {
        var guide = Shipped();
        set.Add(0x3c10);

        Assert.Equal(PastTheDoor[0], Target(guide, FortMap, ToTheDoor[^1]));
        Assert.Equal(PastTheDoor[1], Target(guide, FortMap, PastTheDoor[0]));
        Assert.Equal(PastTheDoor[2], Target(guide, FortMap, PastTheDoor[1]));
        Assert.Equal(ObjectiveGuide.ArrivedText, guide.Find(FortMap, At(PastTheDoor[2])).Text);
    }

    [Fact]
    public void APointForAnotherDungeonFlagIsntChosen()
    {
        var guide = Shipped();

        // Before the door's scene the objective is ahead of the player, but only the stairs lead.
        Assert.Equal(ToTheDoor[0], Target(guide, FortMap, PastTheDoor[1]));
        set.Add(0x3c10);
        // After it, standing at the stairs' foot, the route past the door leads, not the stairs.
        Assert.Equal(PastTheDoor[0], Target(guide, FortMap, ToTheDoor[0]));
    }

    [Fact]
    public void StandingBelowAPointOnAnotherFloorIsntReachingIt()
    {
        var guide = Shipped();
        var (x, _, z) = ToTheDoor[3];

        // On the ground floor right under the door (the old target, #1580's NoPath).
        Assert.Equal(ToTheDoor[0], Target(guide, FortMap, (x + 25, 150, z)));
    }

    [Fact]
    public void TheCampfireIsTheTarget()
    {
        var guide = Shipped();
        set.Add(0x3c10);

        Assert.Equal((25.6f, -80f, -1091.9f), Target(guide, 374, (-159.9f, -80, -1446.1f)));
    }

    // #2049, f_0151_001 (map 139): row 7 leads to the volume c007 that loads map 140, not to the F9 spot short of it.
    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(-26133.5f, -4.7f, -819.8f)]
    [InlineData(-26336.7f, -4.5f, -270.6f)]
    public void InRowSevenTheNordForestTrailLeadsToTheVolumeIntoTheMine(float x, float y, float z)
    {
        var guide = Shipped();
        set.UnionWith([0x116f, 0x1170, 0x3c10, 0x3c11]);

        Assert.Equal((-27386.7f, 0f, -8.6f), Target(guide, 139, (x, y, z)));
    }

    // Map 140's entry sets 0x3c12, and c007 fires once: after it, the volume leads nowhere.
    [Fact]
    public void OnceInTheMineTheNordForestTrailsShutVolumeIsntATarget()
    {
        var guide = Shipped();
        set.UnionWith([0x116f, 0x1170, 0x3c10, 0x3c11, 0x3c12]);

        Assert.Null(Target(guide, 139, (0, 0, 0)));
    }

    // #2048, f_0153_009 (map 164), row 16: with 0x3c1d on top the game's marker stands on ground that leads nowhere, and
    // the volume c026 into map 165 opens by 0x2b21, set with it.
    [Fact]
    public void OnceTheDoorIsOpenMap164LeadsToTheVolumeIntoMap165()
    {
        var json = File.ReadAllText(Path.Combine(ObjectiveDataTests.RepositoryRoot(), "data", "objectives",
            ObjectiveData.WaypointsFile));

        var point = Assert.Single(ObjectiveData.ParseWaypoints(json), waypoint => waypoint.Field == "f_0153_009");
        var gate = Assert.Single(ObjectiveData.ParseMarkerGates(json), marker => marker.Field == "f_0153_009");

        Assert.Equal((16, 2457.4f, 89.8f, 9827.4f), (point.Row, point.X, point.Y, point.Z));
        Assert.Equal(new FlagGate(0x3c1d, 0x3c1e), point.Gate);
        Assert.Equal((16, new FlagGate(null, 0x3c1d)), (gate.Row, gate.Gate));
    }

    // #2186, f_0153_021 (map 176), row 17: the game's point for dungeon row 25 (0x3c25, set on entering) stands in the
    // last room, which no walkable ground joins; e_2's yes/no question at its door takes the party in. With the marker
    // off, O takes the story guess, e_2 (docs/findings/chapter2-story-steps-static.md).
    [Fact]
    public void OnMap176TheLastRoomsMarkerGivesWayToTheQuestionAtItsDoor()
    {
        var json = File.ReadAllText(Path.Combine(ObjectiveDataTests.RepositoryRoot(), "data", "objectives",
            ObjectiveData.WaypointsFile));

        var gate = Assert.Single(ObjectiveData.ParseMarkerGates(json), marker => marker.Field == "f_0153_021");

        Assert.Equal((17, FlagGate.Off), (gate.Row, gate.Gate));
        Assert.DoesNotContain(ObjectiveData.ParseWaypoints(json), waypoint => waypoint.Field == "f_0153_021");
    }

    [Fact]
    public void AReachedPointLaterOnSkipsTheOnesBefore()
    {
        var guide = Made(
            new ObjectiveWaypoint("f_0001_002", 1, 0, 1000), new ObjectiveWaypoint("f_0001_002", 1, 0, 2000),
            new ObjectiveWaypoint("f_0001_002", 1, 0, 3000));

        Assert.Equal((0f, 10f, 1000f), Target(guide, 7, (0, 10, 0)));
        Assert.Equal((0f, 10f, 3000f), Target(guide, 7, (0, 10, 2000)));
        // Walking back onto the first point leads on from there again.
        Assert.Equal((0f, 10f, 2000f), Target(guide, 7, (0, 10, 1000)));
    }

    [Fact]
    public void BetweenPointsOLeadsOnFromTheLastReached()
    {
        var guide = Made(
            new ObjectiveWaypoint("f_0001_002", 1, 0, 1000), new ObjectiveWaypoint("f_0001_002", 1, 0, 2000),
            new ObjectiveWaypoint("f_0001_002", 1, 0, 3000));

        Assert.Equal((0f, 10f, 3000f), Target(guide, 7, (0, 10, 2000)));
        // Off every point, nearer the first than the third: still the third.
        Assert.Equal((0f, 10f, 3000f), Target(guide, 7, (0, 10, 1400)));
    }

    [Fact]
    public void AnotherRouteStartsOver()
    {
        var guide = Shipped();
        Assert.Equal(ToTheDoor[3], Target(guide, FortMap, ToTheDoor[2]));
        set.Add(0x3c10);
        Assert.Equal(PastTheDoor[0], Target(guide, FortMap, (0, 5000, 0)));
        set.Remove(0x3c10);

        // Back on the stairs' route, off every point: its progress was dropped, so its first point.
        Assert.Equal(ToTheDoor[0], Target(guide, FortMap, (0, 5000, 0)));
    }

    [Fact]
    public void UnderTheLastPointOnAnotherFloorIsntArriving()
    {
        var guide = Shipped();
        set.Add(0x3c10);
        Assert.Equal(PastTheDoor[2], Target(guide, FortMap, PastTheDoor[1]));

        var (x, _, z) = PastTheDoor[2];
        Assert.Equal(PastTheDoor[2], Target(guide, FortMap, (x, 150, z)));
    }

    [Fact]
    public void AWaypointWithoutAHeightTakesThePlayersAsBefore()
    {
        var guide = Made(new ObjectiveWaypoint("f_0001_002", 1, 500, 500));

        Assert.Equal((500f, 42f, 500f), Target(guide, 7, (0, 42, 0)));
    }

    [Theory]
    [InlineData(500f)]
    [InlineData(null)]
    public void AWaypointsHeightRidesOnTheBeaconsTargetAndNoneStaysNone(float? y)
    {
        var guide = Made(new ObjectiveWaypoint("f_0001_002", 1, 5000, 0, Y: y));

        Assert.Equal(y, guide.Find(7, new FieldPose(0, 0, 0, 0)).Target?.Height);
    }

    private static ObjectiveGuide Made(params ObjectiveWaypoint[] route) => new(
        flag => flag is 0x1165 or 0x1166, () => [new(0x1165, "A0"), new(0x1166, "A1")],
        map => map == 7 ? (1, 2) : null,
        new MapIconPointSource(_ => null, _ => { }, MapIconPointsTests.Inline),
        new FittedMapToWorld(new Dictionary<string, MapConversion>()), route);
}
