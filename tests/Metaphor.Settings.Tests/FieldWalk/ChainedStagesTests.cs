namespace Metaphor.Settings.Tests.FieldWalk;

/// <summary>Dungeon stages whose ending event needs flags other things set (#2397): the walk goes to each setter in turn,
/// nearest first, then to the ending event; a helper an NPC's talk calls runs after the talk; a battle a lever registers
/// is taken as won right after it, and a won battle's clears apply. Made-up maps, events and flags; the rows are the
/// repository's.</summary>
[Trait("Category", "Unit")]
public sealed class ChainedStagesTests
{
    private const int Lock = 0x2d4a;

    [Fact]
    public void AHelperRunsAfterItsTalkAndReadsWhatItSet()
    {
        // The third talk sets 0x2e45; the helper on the same NPC needs all three, as map 212's fourth talk.
        StoryTriggerRecord[] talks =
        [
            new("f_0009_001", "talk", "npc_000", [], [], [0x2e45]),
            new("f_0009_001", "talk", "npc_000", [0x2e43, 0x2e44, 0x2e45], [], [0x3c2f]) { After = true },
        ];
        var graph = new StoryFlagGraph([], talks, [], _ => "f_0009_001", (_, _) => null);

        var all = graph.Effects(7, "npc_000", TriggerKind.Interact, flag => flag is 0x2e43 or 0x2e44);
        var two = graph.Effects(7, "npc_000", TriggerKind.Interact, flag => flag is 0x2e43);

        Assert.Contains(new FlagChange(0x3c2f, true), all);
        Assert.DoesNotContain(new FlagChange(0x3c2f, true), two);
    }

    [Fact]
    public void ABattleALeverRegistersIsWonRightAfterItAndItsClearsApply()
    {
        StoryTriggerRecord[] records =
        [
            new("f_0009_001", "gimmick", "s_1", [], [Lock], [0x2d30, Lock]) { Fights = ["e_2"] },
            new("f_0009_001", "fight", "e_2", [], [], [0x2917]) { Clears = [Lock, 0x2d35] },
        ];
        var graph = new StoryFlagGraph([], records, [], _ => "f_0009_001", (_, _) => null);

        var changes = graph.Effects(7, "s_1", TriggerKind.Interact, _ => false);

        Assert.Equal(
            [new(0x2d30, true), new(Lock, true), new(0x2917, true), new(Lock, false), new(0x2d35, false)], changes);
    }

    [Fact]
    public void ABattleOnArrivalIsFoughtAfterTheEntryScriptsSoWhatItClearsStaysClear()
    {
        // Map 189: post_fadein_init sets 0x2d4a, e_1 clears it; e_1's script sorts first in story-events.json.
        StoryTriggerRecord[] records =
        [
            new("f_0009_001", "battle", "e_1", [], [], [0x3c2f]) { Clears = [Lock] },
            new("f_0009_001", "entry", "post_fadein_init", [], [], [Lock]),
        ];
        var graph = new StoryFlagGraph([], records, [], _ => "f_0009_001", (_, _) => null);

        var changes = graph.Effects(7, FakeFieldGame.EntryThing, TriggerKind.Entry, _ => false);

        Assert.Equal(new FlagChange(Lock, false), changes[^1]);
    }

    [Fact]
    public void TheStoryEventsReadTalksHelpersFightsAndClears()
    {
        var folder = Directory.CreateTempSubdirectory("metaphor-chained-stages-").FullName;
        try
        {
            var file = Path.Combine(folder, "story-events.json");
            File.WriteAllText(file, """
                {"events": [
                  {"id": "x/script/npc/npc_X_2.cnut:talk01", "trigger": "talk", "field": "f_0009_001", "object": "npc",
                   "key": "npc_X_2", "names": ["npc_000", "npc_001"], "needs": [], "needsOff": [], "sets": ["0x2e43"]},
                  {"id": "x/script/npc/npc_X_2.cnut:counted", "trigger": "talk", "field": "f_0009_001", "object": "npc",
                   "key": "npc_X_2", "names": ["npc_000"], "calledBy": ["talk01"], "needs": ["0x2e43"], "needsOff": [],
                   "sets": ["0x3c2f"]},
                  {"id": "x/script/gimmick/gimmick_0009_001.cnut:s_1", "trigger": "gimmick", "field": "f_0009_001",
                   "object": "gimmick", "key": "s_1", "names": ["s_1"], "registers": ["e_2"], "needs": [], "needsOff": [],
                   "sets": ["0x2d30"]},
                  {"id": "x/script/entry/entry_0009_001.cnut:e_2", "trigger": "entry", "field": "f_0009_001", "object": null,
                   "key": null, "needs": [], "needsOff": [], "sets": ["0x2917"], "clears": ["0x2d4a"]},
                  {"id": "x/script/entry/entry_0009_001.cnut:e_9", "trigger": "entry", "field": "f_0009_001", "object": null,
                   "key": null, "needs": [], "needsOff": [], "sets": ["0x2918"]}]}
                """);

            var records = StoryData.Events(file);

            Assert.Equal(["talk npc_000", "talk npc_001", "talk npc_000", "gimmick s_1", "fight e_2"],
                records.Select(record => $"{record.Kind} {record.Function}"));
            Assert.Equal([false, false, true], records.Take(3).Select(record => record.After));
            Assert.Equal(["e_2"], records[3].Fights);
            Assert.Equal([Lock], records[4].Clears);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void AStageWhoseBattleNeedsLeversWalksToEachNearestFirstThenWinsItOnArrival()
    {
        using var folder = new Folder();
        var stages = Stages(folder.Path, Levers());

        var plan = stages.Plans.Single(plan => plan.Flag == 0x3c2f);

        Assert.Null(plan.Problem);
        Assert.Equal([("s_1", 0x2d30, 0f), ("s_2", 0x2d31, 250f)], plan.Legs!.Select(leg => (leg.Thing, leg.Goal.Flag, leg.Goal.X)));
        Assert.Equal(("battle", 0x3c30, 7), (plan.Trigger, plan.Goal!.Flag, plan.Goal.Map));
    }

    [Fact]
    public void OneLeverThatSetsTwoOfTheBattlesNeedsIsOneLeg()
    {
        using var folder = new Folder();
        StoryTriggerRecord[] events =
        [
            new("f_0009_001", "entry", "init", [], [], [0x3c2e]),
            new("f_0009_001", "collision", "c_1", [], [], [0x3c2f]),
            new("f_0009_001", "battle", "e_end", [0x2d30, 0x2d31], [], [0x3c30]),
            new("f_0009_001", "gimmick", "s_2", [], [], [0x2d30, 0x2d31]),
            new("f_0009_001", "collision", "c_end", [], [], [0x2f00]),
        ];

        var plan = Stages(folder.Path, events).Plans.Single(plan => plan.Flag == 0x3c2f);

        Assert.Null(plan.Problem);
        Assert.Equal("s_2", plan.Legs!.Single().Thing);
        Assert.DoesNotContain(0x2d31, plan.Flags);
    }

    [Fact]
    public void AStagesLegsAreWalkedInTurnWithTheFlagsEachLeft()
    {
        // The player confirms where it stands: each leg starts where the one before stopped, with its flags, so s_2
        // waits for the battle s_1 registers to clear 0x2d4a.
        using var folder = new Folder();
        var stages = Stages(folder.Path, Levers(), leverTwoAt: 50);
        var plan = stages.Plans.Single(plan => plan.Flag == 0x3c2f);

        var heard = new List<string>();

        var walk = StageRun.Walk(stages, plan, () => new ConfirmHere(), "{}", (summary, _) => heard.Add(summary.Fixture));

        Assert.True(walk.Reached, walk.Reason);
        // Each leg, then the goal, is heard by its own name: the sweep's trace writes a file for each.
        Assert.Equal(["flag 0x3c2f, s_1 (0x2d30)", "flag 0x3c2f, s_2 (0x2d31)", "flag 0x3c2f"], heard);
    }

    [Fact]
    public void AStageACountOfTalksEndsVisitsTheOtherPeopleNearestFirstThenTheOneThatEndsIt()
    {
        using var folder = new Folder();
        StoryTriggerRecord[] talks =
        [
            new("f_0009_001", "entry", "init", [], [], [0x3c2e]),
            new("f_0009_001", "collision", "c_1", [], [], [0x3c2f]),
            new("f_0009_001", "talk", "npc_000", [0x2e43, 0x2e44, 0x2e45], [], [0x3c30]) { After = true },
            new("f_0009_001", "talk", "npc_001", [0x2e43, 0x2e44, 0x2e45], [], [0x3c30]) { After = true },
            new("f_0009_001", "talk", "npc_002", [0x2e43, 0x2e44, 0x2e45], [], [0x3c30]) { After = true },
            new("f_0009_001", "talk", "npc_000", [], [], [0x2e43]),
            new("f_0009_001", "talk", "npc_001", [], [], [0x2e44]),
            new("f_0009_001", "talk", "npc_002", [], [], [0x2e45]),
            new("f_0009_001", "collision", "c_end", [], [], [0x2f00]),
        ];

        var plan = Stages(folder.Path, talks).Plans.Single(plan => plan.Flag == 0x3c2f);

        Assert.Equal(["npc_002", "npc_001"], plan.Legs!.Select(leg => leg.Thing));
        var need = StageNeedsTable.FromPlans([plan]).Single();
        Assert.Equal(StageNeedsTable.Talk, need.Kind);
        Assert.Equal([0x2e43, 0x2e44, 0x2e45], need.Things.Select(thing => thing.Flag));
        Assert.Equal(("interact", 0x3c30, 0f), (plan.Trigger, plan.Goal!.Flag, plan.Goal.X));
    }

    [Fact]
    public void TheNeedsTableHoldsAStagesLeversWhileItsFlagIsTheTopOne()
    {
        using var folder = new Folder();

        var need = StageNeedsTable.FromPlans(Stages(folder.Path, Levers()).Plans).Single();

        Assert.Equal((7, StageNeedsTable.Lever), (need.Map, need.Kind));
        Assert.Equal([0x3c2f], need.On);
        Assert.Equal([0x3c30], need.Off);
        Assert.Equal([(0x2d30, 0f), (0x2d31, 250f)], need.Things.Select(thing => (thing.Flag, thing.X)));
        Assert.Contains("""{"map": 7, "kind": "lever", "on": ["0x3c2f"], "off": ["0x3c30"], "things": [{"flag": "0x2d30", "at": [0, 0, 0]}""",
            StageNeedsTable.Json([need], "test"), StringComparison.Ordinal);
    }

    [Fact]
    public void TheNeedsTablePlacesAPersonWhereTheyStandNotWhereTheWalkStood()
    {
        var talk = new StageLeg(new WalkGoal(0x2e43, 7, 10, 20, Y: -288), "npc_000", ThingKind.Person) { Place = (11, -380, 140) };
        var plan = new StagePlan(0x3c2f, 1, "interact", talk.Goal, null, [], null, Legs: [talk]) { Next = 0x3c30 };

        var thing = StageNeedsTable.FromPlans([plan]).Single().Things.Single();

        Assert.Equal(new NeedThing(0x2e43, 11, -380, 140), thing);
    }

    [Fact]
    public void TheNeedsTableListsTheSneakEnemiesWhileTheirSectionIsUnderWay()
    {
        var section = new SneakSection("f_0009_001", [0x2e62], [0x2e15], [new("enemy_001", 0, 0, 0, 0x2e40), new("enemy_002", 0, 0, 0, 0x2e3f)]);

        var need = StageNeedsTable.FromSections([section], s => s.Enemies.Select(enemy => (7, new NeedThing(enemy.Flag, 1, 2, 3)))).Single();

        Assert.Equal((7, StageNeedsTable.Sneak), (need.Map, need.Kind));
        Assert.Equal([0x2e62], need.On);
        Assert.Equal([0x2e15], need.Off);
        Assert.Equal([0x2e3f, 0x2e40], need.Things.Select(thing => thing.Flag));
    }

    // Map 7's init sets 0x3c2e and volume c_1 0x3c2f; battle e_end needs the levers' 0x2d30 and 0x2d31. Each lever is
    // barred by 0x2d4a, which it sets and registers a battle that clears; s_1 is spent by its own flag.
    private static StoryTriggerRecord[] Levers() =>
    [
        new("f_0009_001", "entry", "init", [], [], [0x3c2e]),
        new("f_0009_001", "collision", "c_1", [], [], [0x3c2f]),
        new("f_0009_001", "battle", "e_end", [0x2d30, 0x2d31], [], [0x3c30]),
        new("f_0009_001", "gimmick", "s_1", [], [Lock, 0x2d30], [0x2d30, Lock]) { Fights = ["e_2"] },
        new("f_0009_001", "gimmick", "s_2", [], [Lock], [0x2d31, Lock]) { Fights = ["e_3"] },
        new("f_0009_001", "fight", "e_2", [], [], []) { Clears = [Lock] },
        new("f_0009_001", "fight", "e_3", [], [], []) { Clears = [Lock] },
        new("f_0009_001", "collision", "c_end", [], [], [0x2f00]),
    ];

    private static StageWalks Stages(string folder, IReadOnlyList<StoryTriggerRecord> events, float leverTwoAt = 250)
    {
        WriteMap(folder, leverTwoAt, people: events.Any(record => record.Kind == "talk"));
        var world = FieldFilesWorld.Load(folder, (_, _) => null);
        var dungeon = new Dungeon("made up", 0x3c2e, 0x3c30, [41, 41, 41], "f_0009_001", "c_end", "made_up_clear");
        return new StageWalks(new RealWalks(RealMapsTests.DataFolder(), world, null, events), dungeon);
    }

    // The shipped table (data/fields/stage-needs.json) has map 189's three levers while 0x3c3c is set: the whole mod,
    // with the setting on, says so.
    [Fact]
    public void TheWholeModsObjectiveKeyReadsTheShippedNeeds()
    {
        using var folder = new Folder();
        WriteMap(folder.Path, 250, people: false, map: 189);
        var world = FieldFilesWorld.Load(folder.Path, (_, _) => null);
        var dungeon = new Dungeon("made up", 0x3c2e, 0x3c30, [41, 41, 41], "f_0009_001", "c_end", "made_up_clear");
        var stages = new StageWalks(new RealWalks(RealMapsTests.DataFolder(), world, null, Levers()), dungeon);
        var plan = stages.Plans.Single(plan => plan.Flag == 0x3c2f);
        var fixture = stages.Fixture(new WalkGoal(0x3c3d, 189, 5000, 0), new Arrival(189, 0, 0, 0), [.. plan.Flags, 0x1165, 0x3c3c]);
        // One objective row, its flag set: the objective key needs a current row.
        using var field = VirtualField.Start(fixture with { Objectives = [new(0x1165, "A0")] }, Sweep.SettingsWith("objectiveNeeds"));

        field.Hold(100, Metaphor.Features.Field.FieldBindings.Default.ObjectiveKey);
        field.Hold(1000);

        Assert.Contains(field.Said, said => said.Text == "Guiding to Lever, 3 left");
    }

    // Map 7 (f_0009_001): levers s_1 at x 0 and s_2 at `leverTwoAt`, or people at x 0, 400 and 200 (a person in reach
    // takes the confirm before a lever), volume c_1 at x 0 and c_end far off.
    private static void WriteMap(string folder, float leverTwoAt, bool people, int map = 7)
    {
        var placed = people
            ? """
              {"kind": "npc", "source": ".npc", "name": "npc_000", "at": [0, 0, 0]},
              {"kind": "npc", "source": ".npc", "name": "npc_001", "at": [400, 0, 0]},
              {"kind": "npc", "source": ".npc", "name": "npc_002", "at": [200, 0, 0]}
              """
            : $$"""
              {"kind": "examine", "source": ".gmk", "name": "s_1", "at": [0, 0, 0]},
              {"kind": "examine", "source": ".gmk", "name": "s_2", "at": [{{leverTwoAt}}, 0, 0]}
              """;
        File.WriteAllText(Path.Combine(folder, "index.json"), $$"""
            {"maps": [{"map": {{map}}, "field": "f_0009_001", "status": "parsed", "reasons": []}]}
            """);
        File.WriteAllText(Path.Combine(folder, "f_0009_001.json"), $$"""
            {"format": 2, "fields": [{"field": "f_0009_001", "maps": [{{map}}], "doors": [],
              "volumes": [{"name": "c_1", "function": "c_1", "at": [0, 0, 0], "size": [100, 100, 100], "turn": 0, "to": null},
                          {"name": "c_end", "function": "c_end", "at": [5000, 0, 0], "size": [100, 100, 100], "turn": 0, "to": null}],
              "objects": [{{placed}}],
              "arrivals": [{"index": 0, "at": [0, 0, 0], "area": 0}]}]}
            """);
    }

    // A player who confirms where it stands, once.
    private sealed class ConfirmHere : IWalkPlayer
    {
        public string Name => "confirm-here";

        public void Play(WalkSession session) => session.Hold(VirtualField.FrameMilliseconds, WalkKeys.Confirm);
    }

    private sealed class Folder : IDisposable
    {
        public string Path { get; } = Directory.CreateTempSubdirectory("metaphor-chained-stages-").FullName;

        public void Dispose() => Directory.Delete(Path, recursive: true);
    }
}
