namespace Metaphor.Settings.Tests.FieldWalk;

/// <summary>Ways on reached across maps (#2349), on made-up maps whose ground is bands of X a thousand units wide: a
/// player reaches a thing in the same band.</summary>
[Trait("Category", "Unit")]
public sealed class WaysReachedTests
{
    private static bool SameBand(WorldMap map, Arrival at, PlacedThing thing) =>
        MathF.Floor(at.X / 1000) == MathF.Floor(thing.X / 1000);

    private static PlacedThing Way(string id, float x, int map, float toX) =>
        new(id, ThingKind.Door, x, 0, 0, Leads: new Arrival(map, toX, 0, 0));

    private static IEnumerable<Arrival> Itself(Arrival at) => [at];

    private static IEnumerable<(PlacedThing, Arrival)> NoJoins(WorldMap map) => [];

    [Fact]
    public void APartOfAMapEnteredFromAnotherIsReachedWhenTheWayOnIntoItIs()
    {
        // Map 1's door leads into map 2's second band, which map 2's first arrival doesn't reach; map 3's way into map
        // 2's third band stands where nothing reaches it.
        var one = new WorldMap(1, "one", 1, 1, [], [Way("into_two", 100, 2, 1100)]);
        var two = new WorldMap(2, "two", 1, 2, [], [Way("first", 100, 1, 0), Way("entered", 1500, 1, 0), Way("behind", 2500, 1, 0)]);
        var three = new WorldMap(3, "three", 1, 3, [], [Way("unreached", 1500, 2, 2100)]);

        var reached = WaysReached.Of(
            [(one, new Arrival(1, 0, 0, 0)), (two, new Arrival(2, 0, 0, 0)), (three, new Arrival(3, 0, 0, 0))],
            Itself, NoJoins, SameBand);

        Assert.Equal(["entered", "first"], reached[2].Select(way => way.Id).Order(StringComparer.Ordinal));
        Assert.Empty(reached[3]);
    }

    [Fact]
    public void AnEntryThatLoadsAnotherMapPutsThePlayerThere()
    {
        // Map 1's door leads into map 2, whose entry script loads map 3 at a spot in its second band (#2377's loads).
        var one = new WorldMap(1, "one", 1, 1, [], [Way("into_two", 100, 2, 0)]);
        var three = new WorldMap(3, "three", 1, 3, [], [Way("loaded_to", 1500, 1, 0)]);
        IEnumerable<Arrival> Loads(Arrival at) => at.Map == 2 ? [new Arrival(3, 1100, 0, 0)] : [at];

        var reached = WaysReached.Of([(one, new Arrival(1, 0, 0, 0)), (three, new Arrival(3, 0, 0, 0))], Loads, NoJoins, SameBand);

        Assert.Equal("loaded_to", Assert.Single(reached[3]).Id);
    }

    [Fact]
    public void AVolumeThatMovesThePlayerWithinTheMapJoinsThePartItMovesThemTo()
    {
        // Map 1's volume in the first band moves the player to an arrival in the third, as map 114's collision_011 calls
        // FldPlayerSetPos(6) (docs/findings/chapter3-story-steps-static.md); its way in the second band stays unreached.
        var move = new PlacedThing("move", ThingKind.Trigger, 200, 0, 0);
        var one = new WorldMap(1, "one", 1, 1, [], [Way("second", 1500, 2, 0), Way("third", 2500, 2, 0), move]);
        IEnumerable<(PlacedThing, Arrival)> Moves(WorldMap map) => [(move, new Arrival(1, 2100, 0, 0))];

        var reached = WaysReached.Of([(one, new Arrival(1, 0, 0, 0))], Itself, Moves, SameBand);

        Assert.Equal("third", Assert.Single(reached[1]).Id);
    }

    [Fact]
    public void TheJoinsAreAVolumesMoveToOneOfItsMapsArrivalsAndEachWayOverACrossableGap()
    {
        var folder = Directory.CreateTempSubdirectory("metaphor-moves-").FullName;
        try
        {
            File.WriteAllText(Path.Combine(folder, "index.json"), """
                {"maps": [{"map": 7, "field": "f_0009_001", "status": "parsed", "reasons": []}]}
                """);
            File.WriteAllText(Path.Combine(folder, "f_0009_001.json"), """
                {"format": 2, "fields": [{"field": "f_0009_001", "maps": [7],
                  "volumes": [
                    {"name": "moving", "at": [10, 0, 20], "size": [400, 100, 100], "moves": 1, "to": null},
                    {"name": "away", "at": [30, 0, 40], "size": [400, 100, 100], "moves": 0,
                     "to": {"map": 8, "position": 0, "at": [0, 0, 0]}},
                    {"name": "past_the_end", "at": [50, 0, 60], "size": [400, 100, 100], "moves": 2, "to": null}],
                  "gaps": [
                    {"from": 0, "to": 1, "start": [1, 0, 2], "end": [3, 0, 4], "crossable": true},
                    {"from": 0, "to": 2, "start": [5, 0, 6], "end": [7, 0, 8], "crossable": false}],
                  "arrivals": [{"index": 0, "at": [0, 0, 0]}, {"index": 1, "at": [500, 0, 900]}]}]}
                """);

            var world = FieldFilesWorld.Load(folder, (_, _) => null);

            var (volume, to) = Assert.Single(world.Moves(7));
            Assert.Equal("moving", volume.Id);
            Assert.Equal(new Arrival(7, 500, 0, 900), to);
            Assert.Equal(
                [("moving", new Arrival(7, 500, 0, 900)), ("gap", new Arrival(7, 3, 0, 4)), ("gap", new Arrival(7, 1, 0, 2))],
                Sweep.Joins(world, world.Map(7)!).Select(join => (join.Thing.Id, join.To)));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
