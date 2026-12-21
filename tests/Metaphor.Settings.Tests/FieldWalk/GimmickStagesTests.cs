namespace Metaphor.Settings.Tests.FieldWalk;

/// <summary>Dungeon stages a gimmick or a battle ends (#2397): a <c>.gmk</c> record the player uses by a confirm, a
/// gimmick script's helper its records call, and an entry script's battle taken as won on arrival at its map. Made-up
/// maps, events and flags; the rows are the repository's.</summary>
[Trait("Category", "Unit")]
public sealed class GimmickStagesTests
{
    private const string Lever = "COMMON/field/source/script/gimmick/gimmick_0009_001.cnut";
    private const string Fights = "COMMON/field/source/script/entry/entry_0009_002.cnut";

    [Fact]
    public void AGimmickIsUsedByAConfirmWithinReach()
    {
        const int Pulled = 0x3c30;
        var graph = new InMemoryFlagGraph([], new FlagEvent(1, "s_1", TriggerKind.Interact, [new FlagChange(Pulled, true)]));
        FakeFieldGame Game(float x) => new(
            new InMemoryWorldModel(new WorldMap(1, "Sluice", 9001, 1, [new Ground(-1000, -1000, 1000, 1000, 0)],
                [new("s_1", ThingKind.Gimmick, 0, 0, 0)])),
            graph, new Arrival(1, x, 0, 0));
        var near = Game(-200);
        var far = Game(-400);

        near.Frame([WalkKeys.Confirm], 20);
        far.Frame([WalkKeys.Confirm], 20);

        Assert.True(near.Has(Pulled));
        Assert.False(far.Has(Pulled));
    }

    [Fact]
    public void ADoorInReachIsUsedBeforeANearerGimmick()
    {
        // The sweep's first run let a lever by map 219's door10 take the confirm, and the warship's last stage failed.
        var graph = new InMemoryFlagGraph([],
            new FlagEvent(1, "door10", TriggerKind.Interact, [new FlagChange(0x2e08, true)]),
            new FlagEvent(1, "s_1", TriggerKind.Interact, [new FlagChange(0x3c30, true)]));
        var game = new FakeFieldGame(
            new InMemoryWorldModel(new WorldMap(1, "Deck", 9001, 1, [new Ground(-1000, -1000, 1000, 1000, 0)],
                [new("door10", ThingKind.Door, 100, 0, 0), new("s_1", ThingKind.Gimmick, 50, 0, 0)])),
            graph, new Arrival(1, 0, 0, 0));

        game.Frame([WalkKeys.Confirm], 20);

        Assert.True(game.Has(0x2e08));
        Assert.False(game.Has(0x3c30));
    }

    [Fact]
    public void AGimmickWhoseStoryHasRunLeavesTheConfirmToTheMenu()
    {
        var graph = new InMemoryFlagGraph([0x3c30], new FlagEvent(1, "s_1", TriggerKind.Interact, [new FlagChange(0x3c30, true)]));
        var game = new FakeFieldGame(
            new InMemoryWorldModel(
                new WorldMap(1, "Sluice", 9001, 1, [new Ground(-1000, -1000, 1000, 1000, 0)],
                    [new("s_1", ThingKind.Gimmick, 50, 0, 0), new("rest menu", ThingKind.Menu, 0, 0, 0, Leads: new Arrival(2, 0, 0, 0))]),
                new WorldMap(2, "Camp", 9001, 2, [new Ground(-1000, -1000, 1000, 1000, 0)], [])),
            graph, new Arrival(1, 0, 0, 0));

        game.Frame([WalkKeys.Confirm], 20);

        Assert.Equal(2, game.Map.Id);
    }

    [Fact]
    public void ABattleIsTakenAsWonOnArrivalAtItsMap()
    {
        StoryTriggerRecord[] battles = [new("f_0009_002", "battle", "foe_hit_1", [], [], [0x3c31])];
        var graph = new StoryFlagGraph([], battles, [], map => map == 8 ? "f_0009_002" : "f_0009_001", (_, _) => null);
        FakeFieldGame Game(int map) => new(
            new InMemoryWorldModel(new WorldMap(map, "Hall", 9001, map, [new Ground(-1000, -1000, 1000, 1000, 0)], [])),
            graph, new Arrival(map, 0, 0, 0));

        Assert.True(Game(8).Has(0x3c31));
        Assert.False(Game(7).Has(0x3c31));
    }

    [Fact]
    public void AFieldFileReadsItsGmkRecordsAsGimmicks()
    {
        using var folder = new Folder();
        WriteMaps(folder.Path);

        var map = FieldFilesWorld.Load(folder.Path, (_, _) => null).Map(7)!;

        Assert.Equal(["s_1", "shu_1"], map.Things.Where(thing => thing.Kind == ThingKind.Gimmick).Select(thing => thing.Id));
    }

    [Fact]
    public void TheStoryEventsPlaceAHelperOnEveryRecordThatRunsItAndABattleThatSetsADungeonFlag()
    {
        using var folder = new Folder();
        var file = Path.Combine(folder.Path, "story-events.json");
        File.WriteAllText(file, $$"""
            {"events": [
              {"id": "{{Lever}}:check#1", "trigger": "gimmick", "field": "f_0009_001", "object": "gimmick", "key": "s_1",
               "names": ["s_1", "s_2"], "needs": [], "needsOff": [], "sets": ["0x3c30"]},
              {"id": "{{Fights}}:foe_hit_1", "trigger": "entry", "field": "f_0009_002", "object": null, "key": null,
               "needs": [], "needsOff": [], "sets": ["0x3c31"]},
              {"id": "{{Fights}}:Hakken1", "trigger": "entry", "field": "f_0009_002", "object": null, "key": null,
               "needs": [], "needsOff": [], "sets": ["0x2e00"]},
              {"id": "*:DNG_G_END", "trigger": "call", "field": null, "object": null, "key": null,
               "needs": [], "needsOff": [], "sets": ["0x3c33"]}]}
            """);

        var records = StoryData.Events(file);
        var unplaced = StoryData.Unplaced(file);

        Assert.Equal(["gimmick s_1", "gimmick s_2", "battle foe_hit_1"], records.Select(record => $"{record.Kind} {record.Function}"));
        Assert.Equal(["DNG_G_END"], unplaced[0x3c33]);
        // An entry script's function that sets no dungeon flag is no battle the walk fights.
        Assert.Equal(["Hakken1"], unplaced[0x2e00]);
        Assert.False(unplaced.ContainsKey(0x3c31));
    }

    [Fact]
    public void AStageEndsAtTheGimmickThenAtTheBattlesMapThenWalksToWhatItsLastBattleNeeds()
    {
        // Map 7: c_1 sets 0x3c2f, lever s_1 0x3c30, and DOOR_B leads to map 8, where foe_hit_1 is fought (0x3c31). e_end
        // needs 0x2fff, which lever s_9 sets; nothing sets 0x3c33; c_end ends the last stage.
        var plans = Plans(
        [
            new("f_0009_001", "entry", "init", [], [], [0x3c2e]),
            new("f_0009_001", "collision", "c_1", [], [], [0x3c2f]),
            new("f_0009_001", "gimmick", "s_1", [], [], [0x3c30]),
            new("f_0009_002", "battle", "foe_hit_1", [], [], [0x3c31]),
            new("f_0009_002", "battle", "e_end", [0x2fff], [], [0x3c32]),
            new("f_0009_002", "gimmick", "s_9", [], [], [0x2fff]),
            new("f_0009_002", "collision", "c_end", [], [], [0x2f00]),
        ]);

        var lever = plans.Single(plan => plan.Flag == 0x3c2f);
        Assert.Equal(("interact", 7, 600f, true), (lever.Trigger, lever.Goal!.Map, lever.Goal.X, lever.Goal.Confirm));
        Assert.Equal((7, 100f), (lever.Start!.Map, lever.Start.X));
        var fight = plans.Single(plan => plan.Flag == 0x3c30);
        Assert.Equal(("battle", 0x3c31, 8, 50f), (fight.Trigger, fight.Goal!.Flag, fight.Goal.Map, fight.Goal.X));
        // Since #2397's follow-ups the stage walks to s_9 first, then wins e_end on the arrival its last walk starts with.
        var chained = plans.Single(plan => plan.Flag == 0x3c31);
        Assert.Equal(("s_9", 0x2fff, 0x3c32), (chained.Legs!.Single().Thing, chained.Legs![0].Goal.Flag, chained.Goal!.Flag));
        Assert.Equal("no script sets 0x3c33 with a constant", plans.Single(plan => plan.Flag == 0x3c32).Problem);
    }

    [Fact]
    public void ABattleOnAnotherMapWalksToWhatItNeedsBeforeIt()
    {
        // foe_hit_1 on map 8 needs 0x2fff, which lever s_9 there sets: the stage goes to s_9, not only to the map.
        var plans = Plans(
        [
            new("f_0009_001", "entry", "init", [], [], [0x3c2e]),
            new("f_0009_001", "collision", "c_1", [], [], [0x3c2f]),
            new("f_0009_001", "gimmick", "s_1", [], [], [0x3c30]),
            new("f_0009_002", "battle", "foe_hit_1", [0x2fff], [], [0x3c31]),
            new("f_0009_002", "gimmick", "s_9", [], [], [0x2fff]),
            new("f_0009_002", "collision", "c_end", [], [], [0x2f00]),
        ]);

        var fight = plans.Single(plan => plan.Flag == 0x3c30);

        Assert.Equal(("s_9", 0x2fff, 8), (fight.Legs!.Single().Thing, fight.Legs![0].Goal.Flag, fight.Legs[0].Goal.Map));
        Assert.DoesNotContain(0x2fff, fight.Flags);
    }

    [Fact]
    public void AStageWhoseSetterIsOnNoMapsThingNamesIt()
    {
        // s_7 sets 0x3c31, but map 8 has no record s_7.
        var plans = Plans(
        [
            new("f_0009_001", "entry", "init", [], [], [0x3c2e]),
            new("f_0009_001", "collision", "c_1", [], [], [0x3c2f]),
            new("f_0009_001", "gimmick", "s_1", [], [], [0x3c30]),
            new("f_0009_002", "gimmick", "s_7", [], [], [0x3c31]),
            new("f_0009_002", "collision", "c_end", [], [], [0x2f00]),
        ], lastFlag: 0x3c31);

        Assert.Equal("no map's thing or entry runs what sets 0x3c31: s_7", plans.Single(plan => plan.Flag == 0x3c30).Problem);
    }

    [Fact]
    public void ABattleOnTheMapTheStageBeforeArrivesAtEndsOnArrival()
    {
        var plans = Plans(
        [
            new("f_0009_001", "entry", "init", [], [], [0x3c2e]),
            new("f_0009_001", "collision", "c_1", [], [], [0x3c2f]),
            new("f_0009_001", "gimmick", "s_1", [], [], [0x3c30]),
            new("f_0009_002", "battle", "foe_hit_1", [], [], [0x3c31]),
            new("f_0009_002", "battle", "e_end", [], [], [0x3c32]),
            new("f_0009_002", "collision", "c_pass", [], [], [0x3c33]),
            new("f_0009_002", "collision", "c_end", [], [], [0x2f00]),
        ]);

        var arrived = plans.Single(plan => plan.Flag == 0x3c31);
        Assert.True(arrived.OnArrival);
        Assert.Equal("the battle that sets it is fought on map 8, where the stage before arrives", arrived.Problem);
    }

    [Fact]
    public void AnEventThatSetsTheNextFlagsTooEndsTheirStagesBeforeAnotherThatSetsOne()
    {
        // c_1 sets 0x3c2f and 0x3c30 at once and is spent by its own 0x2d00; lever s_9 on map 8 sets 0x3c30 as well, as
        // map 186's s_1 sets 0x3c33, which map 187's e_1 sets with 0x3c32 and 0x3c34.
        var plans = Plans(
        [
            new("f_0009_001", "entry", "init", [], [], [0x3c2e]),
            new("f_0009_001", "collision", "c_1", [], [0x2d00], [0x2d00, 0x3c2f, 0x3c30]),
            new("f_0009_002", "gimmick", "s_9", [], [], [0x3c30]),
            new("f_0009_002", "collision", "c_end", [], [], [0x2f00]),
        ], lastFlag: 0x3c30);

        var stage = plans.Single(plan => plan.Flag == 0x3c2f);
        Assert.Equal([0x3c2e, 0x3c2f, 0x3c30], plans.Select(plan => plan.Flag));
        Assert.Equal(("walk-in", 7), (stage.Trigger, stage.Goal!.Map));
    }

    private static IReadOnlyList<StagePlan> Plans(IReadOnlyList<StoryTriggerRecord> events, int lastFlag = 0x3c33)
    {
        using var folder = new Folder();
        WriteMaps(folder.Path);
        var world = FieldFilesWorld.Load(folder.Path, (_, _) => null);
        var dungeon = new Dungeon(
            "made up", 0x3c2e, lastFlag, [.. Enumerable.Repeat(41, lastFlag - 0x3c2e + 1)], "f_0009_002", "c_end", "made_up_clear");
        return new StageWalks(new RealWalks(RealMapsTests.DataFolder(), world, null, events), dungeon).Plans;
    }

    // Map 7 (f_0009_001): volume c_1 at x 100, lever s_1 at x 600, a prop and a .obj gimmick, and DOOR_B to map 8's
    // x 50. Map 8 (f_0009_002): volumes c_pass and c_end, lever s_9.
    private static void WriteMaps(string folder)
    {
        File.WriteAllText(Path.Combine(folder, "index.json"), """
            {"maps": [{"map": 7, "field": "f_0009_001", "status": "parsed", "reasons": []},
                      {"map": 8, "field": "f_0009_002", "status": "parsed", "reasons": []}]}
            """);
        File.WriteAllText(Path.Combine(folder, "f_0009_001.json"), """
            {"format": 2, "fields": [{"field": "f_0009_001", "maps": [7],
              "doors": [{"name": "DOOR_B", "at": [900, 0, 0], "to": {"map": 8, "at": [50, 0, 0]}}],
              "volumes": [{"name": "c_1", "function": "c_1", "at": [100, 0, 0], "size": [100, 100, 100], "turn": 0, "to": null}],
              "objects": [{"kind": "examine", "source": ".gmk", "name": "s_1", "at": [600, 0, 0]},
                          {"kind": "gimmick", "source": ".gmk", "name": "shu_1", "at": [700, 0, 0]},
                          {"kind": "gimmick", "source": ".obj", "name": "obj_1", "at": [800, 0, 0]}],
              "arrivals": [{"index": 0, "at": [0, 0, 0], "area": 0}]}]}
            """);
        File.WriteAllText(Path.Combine(folder, "f_0009_002.json"), """
            {"format": 2, "fields": [{"field": "f_0009_002", "maps": [8], "doors": [],
              "volumes": [{"name": "c_pass", "function": "c_pass", "at": [300, 0, 0], "size": [100, 100, 100], "turn": 0, "to": null},
                          {"name": "c_end", "function": "c_end", "at": [500, 0, 0], "size": [100, 100, 100], "turn": 0, "to": null}],
              "objects": [{"kind": "examine", "source": ".gmk", "name": "s_9", "at": [400, 0, 0]}],
              "arrivals": [{"index": 0, "at": [50, 0, 0], "area": 0}]}]}
            """);
    }

    private sealed class Folder : IDisposable
    {
        public string Path { get; } = Directory.CreateTempSubdirectory("metaphor-gimmick-stages-").FullName;

        public void Dispose() => Directory.Delete(Path, recursive: true);
    }
}
