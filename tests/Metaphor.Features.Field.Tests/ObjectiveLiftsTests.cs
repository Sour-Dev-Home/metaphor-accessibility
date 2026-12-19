using System.Numerics;

namespace Metaphor.Features.Field.Tests;

/// <summary>The setting <c>field.objectiveLifts</c> (#2224, testing): with no marker for the objective on this map, the
/// objective key leads to a lift of <c>data/fields/mechanisms.json</c> that stops on the objective's map, once the
/// story flag it waits for is on, and says at it what to do. Made-up maps, fields, flags and points only.</summary>
[Trait("Category", "Unit")]
public sealed class ObjectiveLiftsTests
{
    private const int Map = 7;
    private const int LiftFlag = 0x2000;

    // Rows 0 to 2 start with flags 0x1165 to 0x1167; the top set flag picks the row (1).
    private readonly List<MainMissionRow> rows = [new(0x1165, "A0"), new(0x1166, "A1"), new(0x1167, "A2")];
    private readonly HashSet<int> set = [0x1165, 0x1166, LiftFlag];
    private readonly Dictionary<string, byte[]> archive = [];
    private readonly Dictionary<int, string> names = [];
    private StoryTriggers table = StoryTriggers.Empty;
    private bool liftsOn = true;
    private string lifts = Lift(LiftFlag);

    // Map 7 (field f_0001_002) has a lift at (300, 50, 300) waiting for flag, stopping at maps 7, 8 and 9 (fields
    // f_0001_003 and f_0001_004).
    private static string Lift(int? flag, bool side = false) => $$"""
        {"kind": "lift", "source": ".gmk", "name": "gimmick_002", "at": [300.0, 50.0, 300.0], "area": 0,
         "script": "gimmick/gimmick_0001_002", "function": "gimmick_002",
         "needs": {"flags": [{{(flag is { } f ? $"\"0x{f:x}\"" : "")}}], "items": [], "quests": [], "side": {{(side ? "true" : "false")}}},
         "sets": [], "targets": [], "maps": [7, 8, 9]}
        """;

    private FieldMechanisms Data() => FieldMechanisms.Parse($$"""
        {"format": 1, "build": "test", "unverified": ["needs"],
         "fields": [{"field": "f_0001_002", "maps": [7], "mechanisms": [{{lifts}}]}]}
        """);

    private ObjectiveGuide Guide(bool exits = true, bool story = false) => new(
        flag => set.Contains(flag), () => rows, map => map switch { Map => (1, 2), 8 => (1, 3), 9 => (1, 4), _ => null },
        new MapIconPointSource(path => archive.GetValueOrDefault(path), _ => { }, MapIconPointsTests.Inline),
        new FittedMapToWorld(new Dictionary<string, MapConversion>()), [],
        exits: new ExitFallback(
            new FieldExitSource((path, _) => archive.GetValueOrDefault(path), _ => { }, load => Task.FromResult(load())),
            () => exits, new FieldLifts(Data(), () => liftsOn, names.GetValueOrDefault)),
        story: new StoryTriggerGuess(table, (_, _) => new Dictionary<string, IReadOnlyList<Vector3>>(), () => story));

    // The objective's marker is on map 9's field.
    private void MarkerOnMap9() => archive[MapIconPoints.ArchivePath(1, 4, 0)] = MapIconPointsTests.File((5, 5, 4, 1));

    private static FieldPose At(float x, float y, float z) => new(x, y, z, 0);

    [Fact]
    public void TheLiftToTheMarkersMapIsTheTarget()
    {
        MarkerOnMap9();

        var guide = Guide();
        var target = guide.Find(Map, At(0, 50, 0)).Target!;

        Assert.Equal((300f, 50f, 300f, FieldLifts.TargetName), (target.Unit.X, target.Unit.Y, target.Unit.Z, target.Unit.Name));
        Assert.Equal(50f, target.Height);
        Assert.Contains(" lifts=gimmick_002->8/0@(300,50,300) gimmick_002->9/0@(300,50,300) leadsOn=gimmick_002",
            guide.Describe("key", Map, At(0, 50, 0)), StringComparison.Ordinal);
    }

    [Fact]
    public void AtTheLiftItSaysToChooseTheStopByName()
    {
        MarkerOnMap9();
        names[9] = "Upper Hall";

        var answer = Guide().Find(Map, At(300, 50, 300));

        Assert.Null(answer.Target);
        Assert.Equal("Lift here. Interact and choose Upper Hall", answer.Text);
        Assert.Equal(FieldLifts.TargetName, answer.Exit!.Unit.Name);
    }

    [Fact]
    public void AtTheLiftWithTheStopsNameUnknownItSaysToChooseTheObjectivesArea()
    {
        MarkerOnMap9();

        Assert.Equal("Lift here. Interact and choose the objective's area", Guide().Find(Map, At(300, 50, 300)).Text);
    }

    // Reaching the lift on the walk says the same line, as the way on an exit is, not the objective.
    [Fact]
    public void ReachingTheLiftIsReachingAWayOnNotTheObjective()
    {
        MarkerOnMap9();
        names[9] = "Upper Hall";
        var target = Guide().Find(Map, At(0, 50, 0)).Target!;

        var there = ObjectiveAnswer.Arrived(target);

        Assert.Equal(("Lift here. Interact and choose Upper Hall", target), (there.Text, there.Exit));
    }

    // CrossingFlags.Usable's rule: a lift whose flag isn't on, or can't be read, isn't a way on.
    [Fact]
    public void ALiftWhoseFlagIsOffIsNoWayOn()
    {
        MarkerOnMap9();
        set.Remove(LiftFlag);

        var answer = Guide().Find(Map, At(0, 50, 0));

        Assert.Null(answer.Target);
        Assert.Equal(ObjectiveGuide.NoPointsText, answer.Text);
    }

    [Fact]
    public void ALiftThatAlsoWantsASideIsLeftOut()
    {
        MarkerOnMap9();
        lifts = Lift(LiftFlag, side: true);

        Assert.Null(Guide().Find(Map, At(0, 50, 0)).Target);
    }

    [Fact]
    public void WithNoLiftItIsAsBefore()
    {
        MarkerOnMap9();
        lifts = """{"kind": "drop", "source": ".act", "name": "down_001", "at": [1.0, 0.0, 1.0], "area": 0, "land": [2.0, 0.0, 2.0], "landArea": 0, "flag": null}""";

        var answer = Guide().Find(Map, At(0, 50, 0));

        Assert.Null(answer.Target);
        Assert.Equal(ObjectiveGuide.NoPointsText, answer.Text);
    }

    [Fact]
    public void OffItIsAsBefore()
    {
        MarkerOnMap9();
        liftsOn = false;

        var guide = Guide();

        Assert.Null(guide.Find(Map, At(0, 50, 0)).Target);
        Assert.DoesNotContain("lifts=", guide.Describe("key", Map, At(0, 50, 0)), StringComparison.Ordinal);
    }

    // A lift goes both ways, so with no marker on any of its stops' maps it leads nowhere in particular.
    [Fact]
    public void WithNoMarkerOnAStopsMapNoLiftLeads() => Assert.Null(Guide().Find(Map, At(0, 50, 0)).Target);

    [Fact]
    public void TheStoryGuessTakesTheLiftTowardTheFieldOfTheNextTrigger()
    {
        table = new(0x1165, 0x1170,
            [new("Col_there", "f_0001_003", StoryTriggerKind.Collision, "Col_there", [0x1166], [], [0x1167], 0x1167)]);

        var target = Guide(exits: false, story: true).Find(Map, At(0, 50, 0)).Target!;

        Assert.Equal((new Vector3(300, 50, 300), FieldLifts.TargetName),
            (new Vector3(target.Unit.X, target.Unit.Y, target.Unit.Z), target.Unit.Name));
    }

    [Fact]
    public void ALiftsStopsAreReadFromTheData() =>
        Assert.Equal([7, 8, 9], Data().OnMap(Map).Single().Maps!);

    // The shipped data (docs/findings/map-169-lift-changes-maps-static.md): map 169's lift waits for no flag; map 168's
    // waits for 0x2b3c and for 0x2b3e, which its first ride sets, so it is offered only after that ride.
    [Theory]
    [InlineData(169, new int[0], new[] { 164, 165, 168 })]
    [InlineData(168, new[] { 0x2b3c }, new int[0])]
    [InlineData(168, new[] { 0x2b3c, 0x2b3e }, new[] { 164, 165, 169 })]
    [InlineData(164, new int[0], new int[0])]
    [InlineData(164, new[] { 0x2b3c }, new[] { 165, 168, 169 })]
    public void TheShippedLiftsLeadToTheirOtherStopsOnceTheirFlagsAreOn(int map, int[] on, int[] stops)
    {
        var shipped = new FieldLifts(FieldMechanisms.Shipped(problem => Assert.Fail(problem)), () => true, _ => null);

        Assert.Equal(stops, shipped.From(map, id => on.Contains(id)).Select(exit => exit.To.Map));
    }
}
