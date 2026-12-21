using System.Numerics;

namespace Metaphor.Features.Field.Tests;

/// <summary>The setting <c>field.objectiveFerries</c> (#2440, testing): with no marker for the objective on this map, the
/// objective key leads to a talk volume of a person whose script gives a ride onto the objective's map, and says at it to
/// take the ride; only rides between released fields count. Made-up maps, fields, volumes, scripts and points only.
/// </summary>
[Trait("Category", "Unit")]
public sealed class ObjectiveFerriesTests
{
    private const int Map = 7;
    private const string Script = "npc/npc_boat";

    // Rows 0 to 2 start with flags 0x1165 to 0x1167; the top set flag picks the row (1).
    private readonly List<MainMissionRow> rows = [new(0x1165, "A0"), new(0x1166, "A1"), new(0x1167, "A2")];
    private readonly HashSet<int> set = [0x1165, 0x1166];
    private readonly Dictionary<string, byte[]> archive = [];
    private readonly HashSet<string> released = ["f_0001_002", "f_0001_003", "f_0001_004"];
    private readonly List<RideBoarding> boardings = [new("f_0001_002", "collision_009", new(300, 50, 300), Script)];

    // The boat's script lands on map 9 (f_0001_004) at arrival 2, and on map 7 itself, both by boat.
    private readonly List<RideLanding> landings =
        [new("f_0001_004", 9, 2, Script, FerryRides.FerryCall), new("f_0001_002", Map, 0, Script, FerryRides.FerryCall)];

    // The game's name for each map; none known by default.
    private readonly Dictionary<int, string> names = [];

    private StoryTriggers table = StoryTriggers.Empty;
    private bool ridesOn = true;

    private static (int A, int B)? FieldOf(int map) => map switch { Map => (1, 2), 8 => (1, 3), 9 => (1, 4), _ => null };

    private ObjectiveGuide Guide(bool exits = true, bool story = false) => new(
        flag => set.Contains(flag), () => rows, FieldOf,
        new MapIconPointSource(path => archive.GetValueOrDefault(path), _ => { }, MapIconPointsTests.Inline),
        new FittedMapToWorld(new Dictionary<string, MapConversion>()), [],
        exits: new ExitFallback(
            new FieldExitSource((path, _) => archive.GetValueOrDefault(path), _ => { }, load => Task.FromResult(load())),
            () => exits, Rides: new FerryRides(
                () => (boardings, landings), FieldOf, released.Contains, () => ridesOn, names.GetValueOrDefault)),
        story: new StoryTriggerGuess(table, (_, _) => new Dictionary<string, IReadOnlyList<Vector3>>(), () => story));

    // The objective's marker is on map 9's field.
    private void MarkerOnMap9() => archive[MapIconPoints.ArchivePath(1, 4, 0)] = MapIconPointsTests.File((5, 5, 4, 1));

    private static FieldPose At(float x, float y, float z) => new(x, y, z, 0);

    [Fact]
    public void TheFerryToTheMarkersMapIsTheTarget()
    {
        MarkerOnMap9();

        var guide = Guide();
        var target = guide.Find(Map, At(0, 50, 0)).Target!;

        Assert.Equal((300f, 50f, 300f, FerryRides.TargetName), (target.Unit.X, target.Unit.Y, target.Unit.Z, target.Unit.Name));
        Assert.Contains(" rides=collision_009->9/2@(300,50,300) leadsOn=collision_009",
            guide.Describe("key", Map, At(0, 50, 0)), StringComparison.Ordinal);
    }

    [Fact]
    public void AtTheFerryItSaysToTalkAndRide()
    {
        MarkerOnMap9();

        var answer = Guide().Find(Map, At(300, 50, 300));

        Assert.Null(answer.Target);
        Assert.Equal("Ferry here. Talk and ride toward the objective", answer.Text);
        Assert.Equal(FerryRides.TargetName, answer.Exit!.Unit.Name);
    }

    [Fact]
    public void AtTheFerryItNamesTheStop()
    {
        MarkerOnMap9();
        names[9] = "Made-up Quay";

        var answer = Guide().Find(Map, At(300, 50, 300));

        Assert.Equal("Ferry here. Ride to Made-up Quay", answer.Text);
    }

    // A ride the same person gives by another call (a dungeon's way back) isn't the ferry, so O doesn't offer it.
    [Fact]
    public void ARideByAnotherCallIsNotTheFerry()
    {
        MarkerOnMap9();
        landings[0] = landings[0] with { Call = "MAP_CHANGE" };

        var guide = Guide();

        Assert.Null(guide.Find(Map, At(0, 50, 0)).Target);
        Assert.DoesNotContain("collision_009->9", guide.Describe("key", Map, At(0, 50, 0)), StringComparison.Ordinal);
    }

    [Fact]
    public void ARideWhoseCallIsUnknownIsNotTheFerry()
    {
        MarkerOnMap9();
        landings[0] = landings[0] with { Call = null };

        Assert.Null(Guide().Find(Map, At(0, 50, 0)).Target);
    }

    // Reaching the ferry on the walk says the same line: it is a way on, not the objective.
    [Fact]
    public void ReachingTheFerryIsReachingAWayOnNotTheObjective()
    {
        MarkerOnMap9();
        var target = Guide().Find(Map, At(0, 50, 0)).Target!;

        var there = ObjectiveAnswer.Arrived(target);

        Assert.Equal((FerryRides.HereText, target), (there.Text, there.Exit));
    }

    [Fact]
    public void ARideOntoAFieldNotReleasedIsNoWayOn()
    {
        MarkerOnMap9();
        released.Remove("f_0001_004");

        var answer = Guide().Find(Map, At(0, 50, 0));

        Assert.Null(answer.Target);
        Assert.Equal(ObjectiveGuide.NoPointsText, answer.Text);
    }

    [Fact]
    public void ARideFromAFieldNotReleasedIsNoWayOn()
    {
        MarkerOnMap9();
        released.Remove("f_0001_002");

        Assert.Null(Guide().Find(Map, At(0, 50, 0)).Target);
    }

    [Fact]
    public void AnotherPersonsRideIsNotOffered()
    {
        MarkerOnMap9();
        landings[0] = landings[0] with { Script = "npc/npc_other" };

        Assert.Null(Guide().Find(Map, At(0, 50, 0)).Target);
    }

    [Fact]
    public void OffItIsAsBefore()
    {
        MarkerOnMap9();
        ridesOn = false;

        var guide = Guide();

        Assert.Equal(ObjectiveGuide.NoPointsText, guide.Find(Map, At(0, 50, 0)).Text);
        Assert.DoesNotContain("rides=", guide.Describe("key", Map, At(0, 50, 0)), StringComparison.Ordinal);
    }

    // A ride's list offers several places, so with no marker on a landing's map it leads nowhere in particular.
    [Fact]
    public void WithNoMarkerOnALandingsMapNoRideLeads() => Assert.Null(Guide().Find(Map, At(0, 50, 0)).Target);

    [Fact]
    public void TheStoryGuessTakesTheFerryTowardTheFieldOfTheNextTrigger()
    {
        table = StoryTowardMap9();

        var target = Guide(exits: false, story: true).Find(Map, At(0, 50, 0)).Target!;

        Assert.Equal((new Vector3(300, 50, 300), FerryRides.TargetName),
            (new Vector3(target.Unit.X, target.Unit.Y, target.Unit.Z), target.Unit.Name));
    }

    // The main story's guess is as before with the setting off: no way on here, so it says what it said.
    [Fact]
    public void OffTheStoryGuessIsAsBefore()
    {
        table = StoryTowardMap9();
        ridesOn = false;

        Assert.Null(Guide(exits: false, story: true).Find(Map, At(0, 50, 0)).Target);
    }

    [Fact]
    public void TheRidesAreReadFromTheQuestsFile()
    {
        var (readBoardings, readLandings) = FerryRides.Parse("""
            {"format": 1, "quests": [],
             "boardings": [{"field": "f_0001_002", "volume": "collision_009", "at": [300.0, 50.0, 300.0], "script": "npc/npc_boat"}],
             "landings": [{"field": "f_0001_004", "map": 9, "position": 2, "script": "npc/npc_boat", "function": "go", "call": "MAP_CHANGE_BOAT"},
                          {"field": "f_0001_003", "map": 8, "position": 0, "script": "npc/npc_boat", "function": "back", "call": null}]}
            """);

        Assert.Equal([new RideBoarding("f_0001_002", "collision_009", new(300, 50, 300), Script)], readBoardings);
        Assert.Equal([new RideLanding("f_0001_004", 9, 2, Script, FerryRides.FerryCall), new RideLanding("f_0001_003", 8, 0, Script, null)],
            readLandings);
    }

    [Fact]
    public void ALandingWithoutItsCallIsRefused() => Assert.Throws<FormatException>(() => FerryRides.Parse("""
        {"boardings": [], "landings": [{"field": "f_0001_004", "map": 9, "position": 2, "script": "npc/npc_boat"}]}
        """));

    [Fact]
    public void AQuestsFileWithoutBoardingsIsRefused() =>
        Assert.Throws<FormatException>(() => FerryRides.Parse("""{"format": 1, "landings": []}"""));

    // The shipped data (#2440): map 10's boardings ride to map 11 at arrival 1, and every ride lands on a released field.
    [Fact]
    public void TheShippedFerryLeadsFromMap10ToMap11AndOnlyOntoReleasedFields()
    {
        var shipped = FerryRides.Shipped(problem => Assert.Fail(problem));
        static bool Released(string name) =>
            MapIconPoints.FileOf(name) is { } file && Metaphor.Core.Navigation.FieldLinks.For(file.A, file.B) is not null;
        var rides = new FerryRides(() => shipped, map => map == 10 ? (3, 3) : null, Released, () => true, _ => null);

        var from10 = rides.From(10);

        Assert.Contains(from10, ride => ride.To == new MapCall(11, 1));
        Assert.All(shipped.Boardings, boarding => Assert.True(Released(boarding.Field), boarding.Field));
        Assert.All(from10, ride => Assert.Contains(shipped.Landings, landing => landing.Map == ride.To.Map && Released(landing.Field)));
        Assert.Contains(shipped.Landings, landing => landing.Call == FerryRides.FerryCall);
        Assert.Contains(shipped.Landings, landing => landing.Call is not null && landing.Call != FerryRides.FerryCall);
    }

    private static StoryTriggers StoryTowardMap9() => new(0x1165, 0x1170,
        [new("Col_there", "f_0001_004", StoryTriggerKind.Collision, "Col_there", [0x1166], [], [0x1167], 0x1167)]);
}
