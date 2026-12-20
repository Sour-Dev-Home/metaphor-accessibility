using Metaphor.Core;

namespace Metaphor.Features.Field.Tests;

/// <summary>The setting <c>field.objectivePeople</c> (#2247, testing): the objective key's target that stands at a
/// person of <c>data/people/placements.json</c> the game hasn't loaded leads to where they are placed now, or says when
/// they stand there; a loaded person, or a gate the mod can't read, changes nothing. Made-up fields, rows, flags,
/// positions and dates only.</summary>
[Trait("Category", "Unit")]
public sealed class ObjectivePeopleTests
{
    private const int Map = 7;
    private const string Field = "f_0001_002";
    private const int Day = 1;
    private const int Night = 5;

    // Rows 0 to 2 start with flags 0x1165 to 0x1167; the top set flag picks the row (1).
    private readonly List<MainMissionRow> rows = [new(0x1165, "A0"), new(0x1166, "A1"), new(0x1167, "A2")];
    private readonly HashSet<int> set = [0x1165, 0x1166];
    private readonly List<FieldUnit> loaded = [];
    private GameDate? date = GameDate.From(10, 0, Day);
    private bool on = true;
    private bool liveRead = true;

    // One person on the field, 100 units from the objective's waypoint at (1000, 1000).
    private string spot = Spot("[\"asa\", \"gozen\", \"hiru\", \"yugata\"]");

    private static string Spot(string slots, string weekdays = "11111", string weather = "1111", string from = "null",
        string hidden = "[]", string days = "null") => $$"""
        {"field": "f_0001_002", "row": 3, "name": "npc_test", "messages": "-", "talkScript": "-", "function": "#",
         "at": [1100.0, 40.0, 1000.0], "area": 0, "from": {{from}}, "until": null, "chapters": null, "slots": {{slots}},
         "weekdays": "{{weekdays}}", "weather": "{{weather}}", "hidden": {{hidden}}, "days": {{days}}, "hiddenDays": [],
         "holiday": 0, "proven": ["at"], "guessed": []}
        """;

    private PeoplePlacements Placements() => PeoplePlacements.Parse($$"""
        {"format": 1, "build": "test", "source": "test", "people": [{{spot}}], "followers": []}
        """);

    private ObjectivePeople People() => new(
        Placements, () => date, flag => set.Contains(flag), () => liveRead ? loaded : null, () => on);

    private ObjectiveGuide Guide() => new(
        flag => set.Contains(flag), () => rows, map => map == Map ? (1, 2) : null,
        new MapIconPointSource(_ => null, _ => { }, MapIconPointsTests.Inline),
        new FittedMapToWorld(new Dictionary<string, MapConversion>()), [new(Field, 1, 1000, 1000)], people: People());

    // The player stands past the units' read range from the spot unless told otherwise.
    private FieldPose player = new(-6000, 0, 0, 0);

    private BeaconTarget Target() => Guide().Find(Map, player).Target!;

    [Fact]
    public void APersonPlacedNowAndNotLoadedIsWhereTheTargetLeads()
    {
        var target = Target();

        Assert.Equal((1100f, 40f, 1000f, ObjectiveGuide.TargetName),
            (target.Unit.X, target.Unit.Y, target.Unit.Z, target.Unit.Name));
    }

    [Fact]
    public void APersonPlacedNowButNotLoadedWithinReadRangeChangesNothing()
    {
        player = new FieldPose(0, 0, 0, 0);

        var target = Target();

        Assert.Equal((1000f, 1000f, ObjectiveGuide.TargetName), (target.Unit.X, target.Unit.Z, target.Unit.Name));
    }

    [Fact]
    public void APersonThereOnlyAtNightSaysSoAndKeepsTheTarget()
    {
        date = GameDate.From(10, 0, Day);
        spot = Spot("[\"yoake\", \"yoru\", \"shinya\"]");

        var target = Target();

        Assert.Equal((1000f, 1000f, "the objective, there at night"), (target.Unit.X, target.Unit.Z, target.Unit.Name));
    }

    [Fact]
    public void APersonThereOnlyByDaySaysSoAtNight()
    {
        date = GameDate.From(10, 0, Night);

        Assert.Equal("the objective, there by day", Target().Unit.Name);
    }

    [Fact]
    public void APersonThereOnAnotherWeekdaySaysSo()
    {
        spot = Spot("[\"asa\", \"gozen\", \"hiru\", \"yugata\"]", weekdays: "01111");

        Assert.Equal("the objective, there on another day", Target().Unit.Name);
    }

    [Fact]
    public void AnUnreadDateSaysNothingExtra()
    {
        date = null;

        var target = Target();

        Assert.Equal((1000f, 1000f, ObjectiveGuide.TargetName), (target.Unit.X, target.Unit.Z, target.Unit.Name));
    }

    [Fact]
    public void AWeatherGateTheModCantReadSaysNothingExtra()
    {
        spot = Spot("[\"yoake\", \"yoru\", \"shinya\"]", weather: "1100");

        var target = Target();

        Assert.Equal((1000f, 1000f, ObjectiveGuide.TargetName), (target.Unit.X, target.Unit.Z, target.Unit.Name));
    }

    [Fact]
    public void AnUnreadStoryFlagSaysNothingExtra()
    {
        var people = new ObjectivePeople(
            () => PeoplePlacements.Parse($$"""
                {"format": 1, "people": [{{Spot("[\"yoake\", \"yoru\", \"shinya\"]", from: "\"0x2000\"")}}]}
                """),
            () => date, _ => null, () => loaded, () => true);

        Assert.Null(people.At(Field, 1000, 1000, new FieldPose(-6000, 0, 0, 0)));
    }

    [Fact]
    public void ALoadedPersonWinsAndChangesNothing()
    {
        loaded.Add(new FieldUnit(FieldKind.Person, 1090, 40, 1010));

        var target = Target();

        Assert.Equal((1000f, 1000f, ObjectiveGuide.TargetName), (target.Unit.X, target.Unit.Z, target.Unit.Name));
    }

    [Fact]
    public void UnreadUnitsChangeNothing()
    {
        liveRead = false;

        Assert.Equal((1000f, ObjectiveGuide.TargetName), (Target().Unit.X, Target().Unit.Name));
    }

    [Fact]
    public void ASpotOutOfReachOfTheTargetIsNotItsPerson()
    {
        spot = Spot("[\"yoake\", \"yoru\", \"shinya\"]").Replace("1100.0", "1400.0", StringComparison.Ordinal);

        Assert.Equal(ObjectiveGuide.TargetName, Target().Unit.Name);
    }

    [Fact]
    public void OffItChangesNothing()
    {
        on = false;

        Assert.Equal((1000f, ObjectiveGuide.TargetName), (Target().Unit.X, Target().Unit.Name));
    }

    [Fact]
    public void APersonGoneForThisStretchOfTheStorySaysNothingExtra()
    {
        spot = Spot("[\"yoake\", \"yoru\", \"shinya\"]", hidden: "[[\"0x1166\", null]]");

        Assert.Equal((1000f, ObjectiveGuide.TargetName), (Target().Unit.X, Target().Unit.Name));
    }

    [Fact]
    public void AFollowersRecordParsesWithItsFlagListsAndNoWeather()
    {
        var follower = PeoplePlacements.Parse("""
            {"format": 1, "people": [], "followers": [{"group": 2, "index": 0, "npc": 1862, "map": 26,
             "field": "f_0001_002", "name": "npc_test", "script": "-", "function": "-", "at": [1.0, 2.0, 3.0], "area": 0,
             "from": ["0x116a"], "until": ["0x116b"], "chapters": null, "slots": ["yoake"], "weekdays": "11111",
             "extra": "00", "unread": "", "proven": [], "guessed": []}]}
            """).On(Field).Single();

        Assert.Equal((1862, (int?)null, 1, PlacementGates.AllWeather),
            (follower.Npc, follower.Row, follower.Gates.Slots, follower.Gates.Weather));
        Assert.Equal((0x116a, 0x116b), (follower.Gates.From.Single(), follower.Gates.Until.Single()));
    }

    [Fact]
    public void TheShippedPlacementsParse()
    {
        var problems = new List<string>();

        var shipped = PeoplePlacements.Shipped(problems.Add);

        Assert.Empty(problems);
        Assert.NotEmpty(shipped.On("f_0001_001"));
    }
}
