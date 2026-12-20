using Metaphor.Core.Navigation;
using Metaphor.Core.Tests.Navigation;

namespace Metaphor.Settings.Tests.FieldWalk;

/// <summary>Why a map's ways on aren't reached from its first arrival (#2349), on a made-up map whose ground is bands
/// of X a thousand units wide: two points are joined when they lie in the same band.</summary>
[Trait("Category", "Unit")]
public sealed class WayCausesTests
{
    private static bool SameBand(WorldMap map, float x, float y, float z, float toX, float toY, float toZ) =>
        MathF.Floor(x / 1000) == MathF.Floor(toX / 1000);

    private static PlacedThing Way(string id, float x) =>
        new(id, ThingKind.Door, x, 0, 0, Leads: new Arrival(2, 0, 0, 0));

    private static PlacedThing Spot(string id, float x, float y, float landX, float landY) =>
        new(id, ThingKind.Crossing, x, y, 0, Lands: new Arrival(1, landX, landY, 0));

    [Fact]
    public void EachWayOnNotReachedSaysWhatJoinsIt()
    {
        var map = new WorldMap(1, "test", 1, 1, [], [
            Way("near", 100),
            Spot("up_1", 200, 0, 1100, 320),
            Way("up_there", 1500),
            Spot("down_1", 1600, 320, 2100, 0),
            Way("past_the_drop", 2500),
            new("move_1", ThingKind.Trigger, 300, 0, 0, Leads: new Arrival(1, 3100, 0, 0)),
            Way("moved_to", 3500),
            Way("own_arrival", 4500),
            Way("entered", 5500),
            Way("nothing", 6500),
            Spot("level_1", 400, 0, 7100, 20),
            Way("over_the_gap", 7500),
        ]);
        var start = new Arrival(1, 0, 0, 0);

        var unreached = map.Things.Where(thing => thing.Leads is not null && !SameBand(map, 0, 0, 0, thing.X, 0, 0)).ToList();

        var causes = WayCauses.Of(map, start, unreached, [start, new Arrival(1, 4100, 0, 0), new Arrival(1, 5100, 0, 0)],
            [new Arrival(1, 5200, 0, 0)], SameBand);

        Assert.Equal(
            [
                ("up_there", WayCauses.Climb),
                ("past_the_drop", $"{WayCauses.Climb}+{WayCauses.Drop}"),
                ("moved_to", WayCauses.Move),
                ("own_arrival", WayCauses.UnusedArrival),
                ("entered", WayCauses.EnteredElsewhere),
                ("nothing", WayCauses.NoneFound),
                ("over_the_gap", WayCauses.Jump),
            ],
            causes.Select(found => (found.Way.Id, found.Cause)));
    }

    [Fact]
    public void TheCoverageTableCountsEachCauseByMapsAndWays()
    {
        const string Some = "some ways on not reached";
        MapCoverage[] maps =
        [
            new(9, "f_0003_002", "parsed", true, 3, 2, Some) { Causes = [("door-1", WayCauses.Drop)] },
            new(10, "f_0003_003", "parsed", true, 2, 0, Some) { Causes = [("a", WayCauses.Drop), ("b", WayCauses.OffTheGround)] },
        ];

        var table = CoverageTable.Of([], maps, "548ddc95", "route");

        Assert.Contains("| drop | 2 | 2 | 9, 10 |", table, StringComparison.Ordinal);
        Assert.Contains("| off the ground | 1 | 1 | 10 |", table, StringComparison.Ordinal);
        Assert.True(table.IndexOf("| drop |", StringComparison.Ordinal) < table.IndexOf("| off the ground |", StringComparison.Ordinal));
    }

    [Fact]
    public void ADoorOnItsOwnStepPastTheFloorsEdgeIsReachedFromTheFloorWithinItsReach()
    {
        var door = new PlacedThing("door", ThingKind.Door, 160, 0, 270, Leads: new Arrival(2, 0, 0, 0), Rise: 100);
        var far = door with { Id = "far", Z = 315 };
        var map = new WorldMap(1, "test", 0, 0, [], [door, far],
            Surface: new NavSurface(() => new WalkGraph(NavMeshFile.Parse(StepNav())!), null));
        var start = new Arrival(1, 160, 0, 50);

        Assert.False(RealWalks.Reaches(map, start.X, start.Y, start.Z, door.X, door.Y, door.Z));
        Assert.True(RealWalks.ReachesThing(map, start, door));
        Assert.False(RealWalks.ReachesThing(map, start, far));
    }

    [Fact]
    public void ARowWhoseDoorStandsOnItsOwnStepIsPlannedToTheGroundsEndWithinTheDoorsReach()
    {
        // Row 52's setter, f_0001_001's KING01_CHURCH01, placed on the step of StepNav: as ReachesThing calls such a door
        // reached, the row's plan aims for where the floor ends, which the fake game opens it from (#2349).
        var folder = Directory.CreateTempSubdirectory("metaphor-door-step-").FullName;
        try
        {
            File.WriteAllText(Path.Combine(folder, "index.json"), """
                {"maps": [{"map": 1, "field": "f_0001_001", "status": "parsed", "reasons": []}]}
                """);
            File.WriteAllText(Path.Combine(folder, "f_0001_001.json"), """
                {"format": 2, "fields": [{"field": "f_0001_001", "maps": [1],
                  "doors": [{"name": "KING01_CHURCH01", "at": [160, 0, 270], "to": null}],
                  "arrivals": [{"index": 0, "at": [160, 0, 50]}]}]}
                """);
            var bytes = StepNav();
            var world = FieldFilesWorld.Load(folder, (_, _) => new WalkGraph(NavMeshFile.Parse(bytes)!));
            var walks = new RealWalks(RealMapsTests.DataFolder(), world, archive: null);

            var plan = walks.Plan(walks.Rows.Single(row => row.Row == 52));

            Assert.True(plan.Goal is not null, plan.Problem);
            Assert.Equal(1, plan.Goal.Map);
            Assert.InRange(270 - plan.Goal.Z, 0, FakeFieldGame.DoorReach);
            Assert.True(plan.Goal.Z < 170);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    // Rows 8 to 12 of 20-unit cells are wall: the floor ends at z 160, a door's step starts at z 260 (#2349, map 21).
    private static byte[] StepNav()
    {
        var layer = NavBytes.Layer.Open(0, 0, 16, 20);
        for (var y = 8; y <= 12; y++)
        {
            for (var x = 0; x < 16; x++)
            {
                layer = layer.Blocked(x, y);
            }
        }
        return NavBytes.File([layer.Entry()], cellSize: 20, tileCells: 16, climb: 50);
    }

    [Fact]
    public void AMapWhoseWaysOnAreAllReachedHasNoCauses() =>
        Assert.Empty(WayCauses.Of(new WorldMap(1, "test", 1, 1, [], [Way("near", 100)]), new Arrival(1, 0, 0, 0), [], [], [], SameBand));
}
