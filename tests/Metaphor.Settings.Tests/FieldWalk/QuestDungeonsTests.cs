using Metaphor.Features.Field;
using Metaphor.Core.Navigation;
using Metaphor.Core.Tests.Navigation;

namespace Metaphor.Settings.Tests.FieldWalk;

/// <summary>The quest dungeons' loops (#2424): a side quest's giver, travel point, way in, floor's end and turn-in, planned
/// from a made-up quests file and walked over made-up maps on one open navmesh. The rows are the repository's.</summary>
[Trait("Category", "Unit")]
public sealed class QuestDungeonsTests
{
    // Quest 40: a giver on map 3, whose script takes it in, after a report in a script no giver has (#2427). Bounty 16: the
    // barracks clerk's. Quest 8: a follower's, whose travel point isn't released, ended by the follower's rank-up. Quest
    // 1's target is no side dungeon. Quest 99 ends at map 2's volume c_end, bounty 112 at one of two enemy spawns there
    // (#2434).
    private const string Quests = """
        {"format": 1, "quests": [
          {"id": 1, "kind": "quest", "chapter": null, "giver": {"follower": null, "people": []},
           "target": {"field": "f_0153_002", "travel": [], "sites": []}, "ends": {"turnIn": []}},
          {"id": 8, "kind": "quest", "chapter": null, "giver": {"follower": 14, "people": []},
           "target": {"field": "f_0170_021", "travel": [{"region": "made", "id": 3}], "sites": []}, "ends": {"turnIn": []}},
          {"id": 16, "kind": "bounty", "chapter": 4, "giver": {"follower": null, "people": []},
           "target": {"field": "f_0170_021", "travel": [{"region": "made", "id": 2}], "sites": []},
           "ends": {"turnIn": [{"script": "npc/npc_BARRACK", "function": "barrack_03"}]}},
          {"id": 40, "kind": "quest", "chapter": 2, "giver": {"follower": null, "people": [
             {"map": 3, "field": "f_0003_002", "name": "npc_000", "script": "npc_QUEST_040_001"}]},
           "target": {"field": "f_0170_021", "travel": [{"region": "made", "id": 2}],
             "sites": [{"field": "f_0170_022", "function": "door_0003"}]},
           "ends": {"turnIn": [{"script": "npc/npc_NEWS", "function": "shop_talk_report_Q40"},
             {"script": "npc/npc_QUEST_040_001", "function": "talk03"}]}},
          {"id": 99, "kind": "quest", "chapter": null, "giver": {"follower": null, "people": [
             {"map": 3, "field": "f_0003_002", "name": "npc_000", "script": "npc_QUEST_099_001"}]},
           "target": {"field": "f_0170_021", "travel": [{"region": "made", "id": 2}], "sites": []},
           "ends": {"turnIn": [{"script": "npc/npc_QUEST_099_002", "function": "talk03"}]}},
          {"id": 112, "kind": "bounty", "chapter": null, "giver": {"follower": null, "people": []},
           "target": {"field": "f_0170_021", "travel": [{"region": "made", "id": 4}], "sites": []},
           "ends": {"turnIn": [{"script": "npc/npc_other", "function": "talk01"}]}}],
         "floorEnds": [
          {"field": "f_0170_022", "quest": 99, "kind": "volume", "from": "x", "things": [{"name": "c_end", "at": [160, 0, 260]}]},
          {"field": "f_0170_022", "quest": 112, "kind": "spawns", "from": "y", "things": [
            {"name": "enemy_001", "at": [300, 0, 300]}, {"name": "enemy_002", "at": [120, 0, 140]}]}],
         "turnIns": [
          {"quest": 8, "kind": "follower", "follower": 14, "rank": 0, "from": "z"},
          {"quest": 99, "kind": "event", "follower": null, "rank": null, "from": "w"}]}
        """;

    private const string Travel = """
        {"destinations": [{"id": 2, "map": 1, "released": true}, {"id": 3, "map": 1, "released": false},
          {"id": 4, "map": 2, "released": true}]}
        """;

    [Fact]
    public void TheQuestsFileGivesTheSideDungeonsQuestsWithTheirGiversTurnInsAndTravelPoints()
    {
        var quests = QuestDungeon.Parse(Quests, region => region == "made" ? Travel : null);

        Assert.Equal([8, 16, 40, 99, 112], quests.Select(quest => quest.Quest));
        // A turn-in whose script no giver has, a bounty's that isn't the clerk's: none.
        Assert.Equal([null, null], quests.Skip(3).Select(quest => quest.TurnIn));
        var (follower, bounty, quest) = (quests[0], quests[1], quests[2]);
        Assert.Equal((null, 14, 1, false, null), (follower.Giver, follower.Follower, follower.TravelMap, follower.TravelOpen, follower.TurnIn));
        Assert.Equal((QuestDungeon.BountyClerk, QuestDungeon.BountyClerk, true), (bounty.Giver, bounty.TurnIn, bounty.TravelOpen));
        Assert.Equal(new QuestPerson("f_0003_002", "npc_000"), quest.Giver);
        Assert.Equal(quest.Giver, quest.TurnIn);
        Assert.Equal((170, 2), (quest.Group, quest.Chapter));
    }

    [Fact]
    public void ALoopTalksToTheGiverTakesTheTravelPointWalksInAndToTheFloorsEndAndBack()
    {
        using var folder = new Folder();
        var loops = Loops(folder.Path, wayIn: true);
        var quest = Quest(40);

        var plans = loops.Plan(quest);

        Assert.Equal([QuestLeg.Giver, QuestLeg.Gate, QuestLeg.WayIn, QuestLeg.End, QuestLeg.TurnIn], plans.Select(plan => plan.Leg));
        Assert.Equal(("npc_000", 3, true), (plans[0].Thing, plans[0].Goal!.Map, plans[0].Goal!.Confirm));
        Assert.True(plans[1].Given);
        Assert.Equal(1, plans[1].Start!.Map);
        Assert.Equal(("w_2", 1, false), (plans[2].Thing, plans[2].Goal!.Map, plans[2].Goal!.Confirm));
        // The first of the two doors that load no map, from where w_2 leads.
        Assert.Equal(("door_0002", 2, true), (plans[3].Thing, plans[3].Goal!.Map, plans[3].Goal!.Confirm));
        Assert.Equal(new Arrival(2, 40, 0, 200), plans[3].Start);
        Assert.Equal(plans[0].Goal, plans[4].Goal);
    }

    [Fact]
    public void WithNoPlacedWayInTheFloorIsTheNextFieldWalkedFromItsFirstArrival()
    {
        using var folder = new Folder();
        var loops = Loops(folder.Path, wayIn: false);

        var plans = loops.Plan(Quest(40));

        Assert.Null(plans[2].Goal);
        Assert.Equal("no placed door or volume leads from map 1 into the dungeon", plans[2].Why);
        Assert.Equal(new Arrival(2, 40, 0, 40), plans[3].Start);
    }

    [Fact]
    public void AFloorWithNoDoorThatLoadsNoMapHasNoEndWalk()
    {
        using var folder = new Folder();
        var loops = Loops(folder.Path, wayIn: true, endDoors: false);

        var end = loops.Plan(Quest(40))[3];

        Assert.Null(end.Goal);
        Assert.Equal("map 2 places no door that loads no map; where the quest ends on it isn't walked (#2434)", end.Why);
    }

    [Fact]
    public void AFloorWhoseBossDoorAsksAboutAnotherQuestHasNoEndWalkForThisOne()
    {
        using var folder = new Folder();
        var loops = new QuestDungeonWalks(Walks(folder.Path, wayIn: true, endDoors: true), [], new Dictionary<string, int> { ["f_0170_022"] = 16 });

        Assert.Equal("map 2's boss door fights quest 16's battle; where this one ends isn't walked (#2434)", loops.Plan(Quest(40))[3].Why);
        Assert.Equal("door_0002", loops.Plan(Quest(16))[3].Thing);
    }

    [Fact]
    public void ATravelPointThatLoadsAnotherMapThanTheEntranceIsNoWayThere()
    {
        using var folder = new Folder();

        var gate = Loops(folder.Path, wayIn: true).Plan(Quest(112))[1];

        Assert.False(gate.Given);
        Assert.Equal("the travel point loads map 2, not the entrance, map 1", gate.Why);
    }

    [Fact]
    public void AFollowersQuestSkipsTheGiverAndStopsAtATravelPointNotReleased()
    {
        using var folder = new Folder();
        var loops = Loops(folder.Path, wayIn: true);

        var walk = loops.Walk([Quest(8)], () => new ScriptedRoutePlayer(), "{}").Single();

        Assert.True(walk.Legs[0].Skipped);
        Assert.Equal(QuestLeg.Gate, walk.Stop!.Leg);
        Assert.Equal("the travel point to map 1 isn't released", walk.Stop.Reason);
        // #2435: the follower's rank-up ends it; no person takes it in.
        Assert.True(walk.Legs[4].Skipped);
        Assert.Equal("follower 14's rank-up (rank table row 0) needs it; no person takes it in", walk.Legs[4].Reason);
    }

    [Fact]
    public void TheQuestsFileGivesTheFloorEndsAndTheClosingsWithNoTurnInTalk()
    {
        var quests = QuestDungeon.Parse(Quests, region => region == "made" ? Travel : null).ToDictionary(quest => quest.Quest);

        Assert.Equal(("f_0170_022", "volume"), (quests[99].End!.Field, quests[99].End!.Kind));
        Assert.Equal([new QuestEndThing("enemy_001", 300, 0, 300), new QuestEndThing("enemy_002", 120, 0, 140)], quests[112].End!.Things);
        Assert.Equal("an event sets it ready and no talk reports it", quests[99].Closing);
        Assert.Null(quests[40].End);
        Assert.Null(quests[40].Closing);
    }

    [Fact]
    public void AFloorEndAtAVolumeIsWalkedIntoWithTheQuestAccepted()
    {
        // #2434: the volume needs a flag the floor sets once the quest is accepted; the walk drops the need.
        using var folder = new Folder();
        var loops = Loops(folder.Path, wayIn: true);
        var quest = Quest(99);

        var end = loops.Plan(quest)[3];
        var walk = loops.Walk([quest], () => new ScriptedRoutePlayer(), "{}").Single();

        Assert.Equal(("c_end", 2, false), (end.Thing, end.Goal!.Map, end.Goal.Confirm));
        Assert.Null(end.Adds!.Requires);
        Assert.True(walk.Legs[3].Reached);
        // Its event sets it ready; nothing to walk back to.
        Assert.True(walk.Legs[4].Skipped);
        Assert.Null(walk.Stop);
    }

    [Fact]
    public void AFloorEndAtEnemySpawnsIsTheNearestSpawnToStun()
    {
        using var folder = new Folder();
        var loops = Loops(folder.Path, wayIn: true);
        var quest = Quest(112);

        var end = loops.Plan(quest)[3];
        var walk = loops.Walk([quest], () => new ScriptedRoutePlayer(), "{}").Single();

        // From the way in's arrival at (40, 200), enemy_002 at (120, 140) is nearer than enemy_001 at (300, 300).
        Assert.Equal(("enemy_002", 2, true, ThingKind.Enemy), (end.Thing, end.Goal!.Map, end.Goal.Confirm, end.Adds!.Kind));
        Assert.True(walk.Legs[3].Reached, walk.Legs[3].Reason);
    }

    [Fact]
    public void EveryLegIsWalkedAndTheLoopGoesRound()
    {
        using var folder = new Folder();
        var loops = Loops(folder.Path, wayIn: true);
        var heard = new List<string>();

        var walk = loops.Walk([Quest(40)], () => new ScriptedRoutePlayer(), "{}", played: (summary, _) => heard.Add(summary.Fixture)).Single();

        Assert.Null(walk.Stop);
        Assert.Equal([true, true, true, true, true], walk.Legs.Select(leg => leg.Reached));
        Assert.Equal(["quest 40, giver", "quest 40, way in", "quest 40, floor's end", "quest 40, turn-in"], heard);
    }

    [Fact]
    public void EachLegIsWalkedFollowingTheQuestInItsStateAndTheModReadsIt()
    {
        using var folder = new Folder();
        var loops = Loops(folder.Path, wayIn: true);
        var quest = Quest(40);
        var plans = loops.Plan(quest);

        var fixtures = plans.Where(plan => plan.Goal is not null).Select(plan => loops.Fixture(quest, plan, [])).ToList();
        using var field = VirtualField.Start(loops.Fixture(quest, plans[3], []), Sweep.Settings);

        // #2240: the giver obtained, the way in and the floor accepted, the turn-in ready; every leg follows the quest.
        Assert.Equal([1, 2, 2, 3], fixtures.Select(fixture => fixture.QuestStates?.GetValueOrDefault(40)));
        Assert.All(fixtures, fixture => Assert.Equal(40, fixture.Followed));
        Assert.Equal((2, null), (field.Composed.Context.QuestState(40), field.Composed.Context.QuestState(41)));
        Assert.Equal(40, field.Composed.Context.Find<FollowedQuest>()!.Followed);
    }

    [Fact]
    public void TheLegsStartWithTheStepFlagsUpToTheFirstRowOfTheQuestsChapter()
    {
        using var folder = new Folder();
        var walks = Walks(folder.Path, wayIn: true, endDoors: true);
        var loops = Loops(walks);
        var rows = walks.Rows;
        var first = rows.Min(row => row.Starts);
        var nine = rows.Single(row => row.Row == 9).Starts;

        Assert.Equal(nine, loops.Flags(Quest(40)).Max());
        Assert.Equal(nine - first + 1, loops.Flags(Quest(40)).Count);
        // No chapter: the last chapter's first row.
        Assert.Equal(rows.Single(row => row.Row == 33).Starts, loops.Flags(Quest(8)).Max());
    }

    [Fact]
    public void TheGoalGraphSetsItsFlagOnlyForItsThingAndKeepsTheStorysEffects()
    {
        var story = new InMemoryFlagGraph([0x1166], new FlagEvent(2, "door_0003", TriggerKind.Interact, [new FlagChange(0x32ad, true)]));
        var graph = new QuestGoalGraph(story, 2, "door_0003");

        Assert.Equal([new FlagChange(0x32ad, true), new FlagChange(QuestGoalGraph.Flag, true)],
            graph.Effects(2, "door_0003", TriggerKind.Interact, _ => false));
        Assert.Empty(graph.Effects(2, "door_0002", TriggerKind.Interact, _ => false));
        Assert.Empty(graph.Effects(1, "door_0003", TriggerKind.WalkIn, _ => false));
        Assert.Empty(graph.Effects(2, "door_0003", TriggerKind.Entry, _ => false));
        Assert.Equal([0x1166], graph.Start);
    }

    [Fact]
    public void TheCoverageTableListsEachLoopsLegsAndWhereItStops()
    {
        var quest = Quest(8);
        QuestLegWalk[] legs =
        [
            new(QuestLeg.Giver, false, false, true, null, null, null, 0, 0, "a follower gives it"),
            new(QuestLeg.Gate, true, false, false, null, 1, null, 0, 0, "released"),
            new(QuestLeg.WayIn, false, true, false, 1, 1, 1, 2100, 3, "the mod gave no guidance"),
            new(QuestLeg.End, true, true, false, 2, 2, 2, 25500, 7, ""),
            new(QuestLeg.TurnIn, false, false, false, null, null, null, 0, 0, "its data names no turn-in talk"),
        ];

        var table = CoverageTable.Of([], [], "test", "follow-the-mod", quests: [new QuestDungeonWalk(quest, legs)]);

        Assert.Contains("0 of 1 loops go round; 2 of 4 legs reached (50%), 1 of the 2 with a walk.", table, StringComparison.Ordinal);
        Assert.Contains("| f_0170 | 8 | 3 | 2 |", table, StringComparison.Ordinal);
        Assert.Contains("| quest 8 | f_0170 | - | - | released | failed | reached | no walk | way in | the mod gave no guidance |", table, StringComparison.Ordinal);
        Assert.Contains("| quest 8 | way in | 1 | 1 | failed | 1 | 2.1 | 3 |  | the mod gave no guidance |", table, StringComparison.Ordinal);
    }

    [Fact]
    public void ALegTheModSaysItReachedNamesTheThingThatDidntFire()
    {
        // The guidance stops at the hall's bend, (0, 900), short of the shrine's trigger.
        using var field = VirtualField.Start(TestMaps.Bend with { Waypoints = [(6, 0, 0, 900)] });
        var session = new WalkSession(field, 20_000);
        var player = new FollowTheModPlayer();
        player.Play(session);

        var why = Sweep.Reason(session, WalkSummary.Of("bend", player.Name, session), "the leg's thing");

        Assert.False(session.Reached);
        Assert.StartsWith("the mod said it was at the objective, but the leg's thing didn't fire there (", why, StringComparison.Ordinal);
    }

    [Fact]
    public void TheSweepsWalksHaveTheSideDungeonsGuidanceOn() =>
        Assert.Contains("\"objectiveSideDungeons\":true", Sweep.Settings, StringComparison.Ordinal);

    private static QuestDungeon Quest(int id) =>
        QuestDungeon.Parse(Quests, region => region == "made" ? Travel : null).Single(quest => quest.Quest == id);

    private static QuestDungeonWalks Loops(string folder, bool wayIn, bool endDoors = true) => Loops(Walks(folder, wayIn, endDoors));

    // Chapters 2 (rows 9 on) and 4 (33 on), the last.
    private static QuestDungeonWalks Loops(RealWalks walks) => new(walks, [new(2, 9, 18), new(4, 33, 40)]);

    private static RealWalks Walks(string folder, bool wayIn, bool endDoors)
    {
        WriteMaps(folder, wayIn, endDoors);
        var bytes = NavBytes.File([NavBytes.Layer.Open(0, 0, 16, 20).Entry()], cellSize: 20, tileCells: 16, climb: 50);
        var world = FieldFilesWorld.Load(folder, (_, _) => new WalkGraph(NavMeshFile.Parse(bytes)!));
        return new RealWalks(RealMapsTests.DataFolder(), world, null, []);
    }

    // Map 1 (f_0170_021): the entrance, whose volume w_2 leads to map 2's (40, 200) when `wayIn`. Map 2 (f_0170_022): the
    // floor, door_0001 back, and door_0002 and door_0003 that load no map unless not `endDoors`. Map 3 (f_0003_002): the
    // giver. One open navmesh, 320 units square, under all three.
    private static void WriteMaps(string folder, bool wayIn, bool endDoors)
    {
        File.WriteAllText(Path.Combine(folder, "index.json"), """
            {"maps": [{"map": 1, "field": "f_0170_021", "status": "parsed", "reasons": []},
                      {"map": 2, "field": "f_0170_022", "status": "parsed", "reasons": []},
                      {"map": 3, "field": "f_0003_002", "status": "parsed", "reasons": []},
                      {"map": 4, "field": "f_0170_032", "status": "parsed", "reasons": []}]}
            """);
        var volumes = wayIn
            ? """[{"name": "w_2", "function": "w_2", "at": [260, 0, 260], "size": [60, 60, 100], "turn": 0, "to": {"map": 2, "position": 0, "at": [40, 0, 200]}}]"""
            : "[]";
        // door_0001, first by name, leads into another dungeon of the group (f_0170_032): never the way in.
        File.WriteAllText(Path.Combine(folder, "f_0170_021.json"), $$$"""
            {"format": 2, "fields": [{"field": "f_0170_021", "maps": [1], "volumes": {{{volumes}}}, "objects": [],
              "doors": [{"name": "door_0001", "at": [200, 0, 40], "to": {"map": 4, "position": 0, "at": [40, 0, 40]}}],
              "arrivals": [{"index": 0, "at": [40, 0, 40], "area": 0}]}]}
            """);
        File.WriteAllText(Path.Combine(folder, "f_0170_032.json"), """
            {"format": 2, "fields": [{"field": "f_0170_032", "maps": [4], "doors": [], "volumes": [], "objects": [],
              "arrivals": [{"index": 0, "at": [40, 0, 40], "area": 0}]}]}
            """);
        var ends = endDoors
            ? """, {"name": "door_0002", "at": [260, 0, 260], "to": null}, {"name": "door_0003", "at": [260, 0, 60], "to": null}"""
            : "";
        // c_end acts only with flag 0x3300, which no story sets.
        File.WriteAllText(Path.Combine(folder, "f_0170_022.json"), $$$"""
            {"format": 2, "fields": [{"field": "f_0170_022", "maps": [2], "objects": [],
              "volumes": [{"name": "c_end", "function": "c000", "at": [160, 0, 260], "size": [60, 60, 100], "turn": 0, "requires": "0x3300"}],
              "doors": [{"name": "door_0001", "at": [40, 0, 300], "to": {"map": 1, "position": 0, "at": [40, 0, 40]}}{{{ends}}}],
              "arrivals": [{"index": 0, "at": [40, 0, 40], "area": 0}]}]}
            """);
        File.WriteAllText(Path.Combine(folder, "f_0003_002.json"), """
            {"format": 2, "fields": [{"field": "f_0003_002", "maps": [3], "doors": [], "volumes": [],
              "objects": [{"kind": "npc", "source": ".npc", "name": "npc_000", "at": [200, 0, 200]}],
              "arrivals": [{"index": 0, "at": [40, 0, 40], "area": 0}]}]}
            """);
    }

    private sealed class Folder : IDisposable
    {
        public string Path { get; } = Directory.CreateTempSubdirectory("metaphor-quest-dungeons-").FullName;

        public void Dispose() => Directory.Delete(Path, recursive: true);
    }
}
