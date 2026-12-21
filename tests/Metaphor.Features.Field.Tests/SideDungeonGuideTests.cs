using System.Numerics;
using Metaphor.Core.Navigation;

namespace Metaphor.Features.Field.Tests;

/// <summary>The objective key in a side dungeon (#2420, #2421, #2422): with its setting on, a side dungeon's field with
/// no marker, waypoint or story trigger for the row leads, with the dungeon's quest accepted, into the floor from the
/// entrance or to the floor's boss door; else, unless the quest reads as not accepted, to the game's kind-6 icon points
/// there. Made-up flags, rows, field numbers, quests and points only.</summary>
[Trait("Category", "Unit")]
public sealed class SideDungeonGuideTests
{
    private const int Map = 7;
    private const int Floor = 8;
    private const int Entrance = 9;
    private const int Quest = 5;

    private readonly List<MainMissionRow> rows = [new(0x1165, "A0"), new(0x1166, "A1")];
    private readonly HashSet<int> set = [0x1165, 0x1166];
    private readonly Dictionary<string, byte[]> archive = [];
    private readonly Dictionary<(int A, int B), List<FieldDoor>> doors = [];
    private readonly Dictionary<(int A, int B), List<FieldExit>> exits = [];
    private readonly Dictionary<string, IReadOnlyList<int>> quests = [];
    private readonly Dictionary<int, int?> states = [];
    private readonly Dictionary<string, IReadOnlyList<SideFloorEnd>> ends = [];
    private (int A, int B) file = (180, 99);
    private bool on = true;
    private List<ObjectiveWaypoint> waypoints = [];
    private StoryTriggers table = StoryTriggers.Empty;

    // Map 7 is the field under test, map 8 the floor f_0180_092 and map 9 the entrance f_0180_091.
    private (int A, int B)? FileOf(int map) => map switch
    {
        Map => file,
        Floor => (180, 92),
        Entrance => (180, 91),
        _ => null,
    };

    private ObjectiveGuide Guide() => new(
        flag => set.Contains(flag), () => rows, FileOf,
        new MapIconPointSource(path => archive.GetValueOrDefault(path), _ => { }, MapIconPointsTests.Inline),
        new FittedMapToWorld(new Dictionary<string, MapConversion>
        {
            [MapIconPoints.FieldName(file.A, file.B)] = new(0, 0, 10, 10),
        }),
        waypoints,
        story: new StoryTriggerGuess(table, (_, _) => new Dictionary<string, IReadOnlyList<Vector3>>
        {
            ["Col_story"] = [new(7000, 10, 7000)],
        }, () => true),
        sideDungeons: new SideDungeonGuide(
            () => on, (a, b) => doors.GetValueOrDefault((a, b)), (a, b) => exits.GetValueOrDefault((a, b)), FileOf,
            id => states.GetValueOrDefault(id), () => quests, () => new Dictionary<string, int> { ["f_0180_092"] = Quest },
            () => ends));

    private void Points(params (int X, int Y, int Kind, int Index)[] points) =>
        archive[MapIconPoints.ArchivePath(file.A, file.B, 0)] = MapIconPointsTests.File(points);

    // The entrance f_0180_091 is the target of quest 5, in the state given.
    private void QuestAt(int? state)
    {
        quests["f_0180_091"] = [Quest];
        states[Quest] = state;
    }

    private static FieldPose At(float x, float z) => new(x, 10, z, 0);

    private static (float X, float Z) Target(ObjectiveAnswer answer) => (answer.Target!.Unit.X, answer.Target.Unit.Z);

    [Fact]
    public void ASideDungeonsKindSixPointIsTheTarget()
    {
        Points((100, 100, 6, 0), (500, 500, 6, 0));

        var unit = Guide().Find(Map, At(0, 0)).Target!.Unit;

        Assert.Equal((1000f, 1000f), (unit.X, unit.Z));
        Assert.Equal(ObjectiveGuide.TargetName, unit.Name);
    }

    [Fact]
    public void WithTheSettingOffAKindSixPointIsNotTheTarget()
    {
        on = false;
        Points((100, 100, 6, 0));

        Assert.Equal(ObjectiveGuide.NoMarkerText, Guide().Find(Map, At(0, 0)).Text);
    }

    [Fact]
    public void AMainDungeonsKindSixPointIsNotTheTarget()
    {
        // A story dungeon's field (DungeonMissionFlags.IsStoryDungeon) keeps its guidance: kind-6 points there lead nowhere.
        file = (155, 99);
        Points((100, 100, 6, 0));

        Assert.Equal(ObjectiveGuide.NoMarkerText, Guide().Find(Map, At(0, 0)).Text);
    }

    [Fact]
    public void TheRowsOwnMarkerWinsOverAKindSixPoint()
    {
        Points((100, 100, 6, 0), (300, 300, 4, 1));

        var unit = Guide().Find(Map, At(0, 0)).Target!.Unit;

        Assert.Equal((3000f, 3000f), (unit.X, unit.Z));
    }

    [Fact]
    public void TheRowsWaypointWinsOverAKindSixPoint()
    {
        // A hand-written waypoint for the current row (row 1) on a side dungeon's field still leads.
        Points((100, 100, 6, 0));
        waypoints = [new(MapIconPoints.FieldName(file.A, file.B), 1, 4000, 4000)];

        var unit = Guide().Find(Map, At(0, 0)).Target!.Unit;

        Assert.Equal((4000f, 4000f), (unit.X, unit.Z));
    }

    [Theory]
    [InlineData(170, true)]
    [InlineData(186, true)]
    [InlineData(176, false)]
    [InlineData(169, false)]
    [InlineData(187, false)]
    [InlineData(155, false)]
    public void TheSideDungeonsAreFilesOneSeventyToOneEightySixButOneSeventySix(int fileA, bool side) =>
        Assert.Equal(side, SideDungeons.Holds(fileA));

    [Fact]
    public void OnTheFloorWithTheQuestAcceptedTheBossDoorWinsOverAKindSixPoint()
    {
        file = (180, 92);
        Points((100, 100, 6, 0));
        QuestAt(SideDungeonGuide.AcceptedState);
        doors[file] = [new(new(2000, 10, 2500), null, null, "door_0001"), new(new(5000, 10, 6000), null, null, SideDungeonGuide.BossDoor)];

        Assert.Equal((5000f, 6000f), Target(Guide().Find(Map, At(0, 0))));
    }

    [Fact]
    public void OnTheFloorWithTheQuestNotAcceptedNeitherTheBossDoorNorAKindSixPointLeads()
    {
        // The main story's row, such as a chapter's, with the dungeon's quest not taken: the story guess leads, not the
        // dungeon's end (with none here, nothing).
        file = (180, 92);
        Points((100, 100, 6, 0));
        QuestAt(0);
        doors[file] = [new(new(5000, 10, 6000), null, null, SideDungeonGuide.BossDoor)];

        Assert.Equal(ObjectiveGuide.NoMarkerText, Guide().Find(Map, At(0, 0)).Text);
    }

    [Fact]
    public void AStoryTriggerOnTheFloorWinsOverTheBossDoorAndAKindSixPoint()
    {
        // A main-story step on a side floor with no waypoint (#2420's review: f_0178_042 at row 89) leads to its trigger.
        file = (180, 92);
        Points((100, 100, 6, 0));
        QuestAt(SideDungeonGuide.AcceptedState);
        doors[file] = [new(new(5000, 10, 6000), null, null, SideDungeonGuide.BossDoor)];
        table = new(0x1165, 0x1170,
            [new("story", "f_0180_092", StoryTriggerKind.Collision, "Col_story", [0x1166], [], [0x1167], 0x1167)]);

        Assert.Equal((7000f, 7000f), Target(Guide().Find(Map, At(0, 0))));
    }

    [Fact]
    public void OnTheEntranceWithTheQuestAcceptedTheDoorIntoTheFloorLeads()
    {
        file = (180, 91);
        QuestAt(SideDungeonGuide.AcceptedState);
        // door_0002 goes back to the vehicle (no map); door_0001 loads the floor, map 8.
        doors[file] = [new(new(0, 10, -3500), null, null, "door_0002"), new(new(0, 10, 2500), null, Floor, "door_0001")];

        Assert.Equal((0f, 2500f), Target(Guide().Find(Map, At(0, 0))));
    }

    [Fact]
    public void OnTheEntranceWithTheQuestAcceptedTheVolumeIntoTheFloorLeads()
    {
        file = (180, 91);
        QuestAt(SideDungeonGuide.AcceptedState);
        exits[file] = [new("w_1", 900, 10, 900, new(Map, 0)), new("w_2", 300, 10, 2900, new(Floor, 0))];

        Assert.Equal((300f, 2900f), Target(Guide().Find(Map, At(0, 0))));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    [InlineData(null)]
    public void OnTheEntranceWithTheQuestNotAcceptedOrUnreadTheWayInDoesNotLead(int? state)
    {
        file = (180, 91);
        QuestAt(state);
        doors[file] = [new(new(0, 10, 2500), null, Floor, "door_0001")];

        Assert.Null(Guide().Find(Map, At(0, 0)).Target);
    }

    [Fact]
    public void WithTheSettingOffTheWayInDoesNotLead()
    {
        on = false;
        file = (180, 91);
        QuestAt(SideDungeonGuide.AcceptedState);
        doors[file] = [new(new(0, 10, 2500), null, Floor, "door_0001")];

        Assert.Null(Guide().Find(Map, At(0, 0)).Target);
    }

    [Fact]
    public void AMainStoryFieldWithADoorAndAnAcceptedQuestKeepsItsGuidance()
    {
        // Not a side dungeon's field: a quest targeting it, accepted, changes nothing.
        file = (1, 91);
        quests["f_0001_091"] = [Quest];
        states[Quest] = SideDungeonGuide.AcceptedState;
        doors[file] = [new(new(0, 10, 2500), null, Floor, "door_0001")];

        Assert.Null(Guide().Find(Map, At(0, 0)).Target);
    }

    [Fact]
    public void AFloorWithNoBossDoorNeverLeadsBackToTheEntrance()
    {
        // Review of #2421: a floor's door back to the entrance (f_0182_032's door_0001) isn't a way in.
        file = (180, 93);
        QuestAt(SideDungeonGuide.AcceptedState);
        doors[file] = [new(new(0, 10, 2500), null, Entrance, "door_0001")];
        exits[file] = [new("w_2", 300, 10, 2900, new(Entrance, 0))];

        Assert.Null(Guide().Find(Map, At(0, 0)).Target);
    }

    [Fact]
    public void OnTheFloorOnlyTheBossDoorsOwnQuestLeadsToIt()
    {
        // An entrance with a second quest: that one accepted alone leads in, but the floor's door fights the first's.
        file = (180, 92);
        quests["f_0180_091"] = [Quest, Quest + 1];
        states[Quest] = 0;
        states[Quest + 1] = SideDungeonGuide.AcceptedState;
        doors[file] = [new(new(5000, 10, 6000), null, null, SideDungeonGuide.BossDoor)];
        doors[(180, 91)] = [new(new(0, 10, 2500), null, Floor, "door_0001")];

        Assert.Null(Guide().Find(Map, At(0, 0)).Target);
        file = (180, 91);
        Assert.Equal((0f, 2500f), Target(Guide().Find(Map, At(0, 0))));
    }

    [Fact]
    public void OnAFloorWithNoBossDoorTheNearestEndOfAnAcceptedQuestLeads()
    {
        // #2434: a floor whose quest ends at a chest, gather points or enemy spawns, not a boss door.
        file = (180, 93);
        Points((100, 100, 6, 0));
        QuestAt(SideDungeonGuide.AcceptedState);
        ends["f_0180_093"] = [new(Quest, new(9000, 10, 9000)), new(Quest, new(3000, 10, 2000)), new(Quest + 1, new(500, 10, 500))];

        Assert.Equal((3000f, 2000f), Target(Guide().Find(Map, At(0, 0))));
    }

    [Fact]
    public void OnAFloorWhoseBossDoorIsAnotherQuestsTheAcceptedQuestsEndLeads()
    {
        // #2434: quests 97-99's floors: the boss door fights the first quest's battle, a walk-in volume the second's.
        file = (180, 92);
        quests["f_0180_091"] = [Quest, Quest + 1];
        states[Quest] = 0;
        states[Quest + 1] = SideDungeonGuide.AcceptedState;
        doors[file] = [new(new(5000, 10, 6000), null, null, SideDungeonGuide.BossDoor)];
        ends["f_0180_092"] = [new(Quest + 1, new(-700, 10, -1700))];

        Assert.Equal((-700f, -1700f), Target(Guide().Find(Map, At(0, 0))));
        states[Quest] = SideDungeonGuide.AcceptedState;
        Assert.Equal((5000f, 6000f), Target(Guide().Find(Map, At(0, 0))));
    }

    [Fact]
    public void WithTheSettingOffOrTheQuestNotAcceptedAFloorsEndLeadsNowhere()
    {
        file = (180, 93);
        QuestAt(0);
        ends["f_0180_093"] = [new(Quest, new(3000, 10, 2000))];

        Assert.Null(Guide().Find(Map, At(0, 0)).Target);
        on = false;
        states[Quest] = SideDungeonGuide.AcceptedState;
        Assert.Null(Guide().Find(Map, At(0, 0)).Target);
    }

    [Fact]
    public void EachFloorsEndsAreEveryThingOfItsRows()
    {
        const string Json = """
            {"quests": [], "floorEnds": [
              {"field": "f_0180_093", "quest": 7, "kind": "gather", "from": "x", "things": [
                {"name": "a", "at": [1, 2, 3]}, {"name": "b", "at": [4, 5, 6]}]},
              {"field": "f_0180_093", "quest": 8, "kind": "chest", "from": "y", "things": [{"name": "c", "at": [7, 8, 9]}]}]}
            """;

        var found = SideDungeonGuide.FloorEndsByFloor(Json);

        Assert.Equal([new(7, new(1, 2, 3)), new(7, new(4, 5, 6)), new(8, new(7, 8, 9))], found["f_0180_093"]);
        Assert.Empty(SideDungeonGuide.FloorEndsByFloor("{\"quests\": []}"));
        Assert.Throws<FormatException>(() => SideDungeonGuide.FloorEndsByFloor("{\"floorEnds\": [{\"field\": \"f\"}]}"));
    }

    [Fact]
    public void TheShippedFloorEndsCoverTheFloorsWithNoBossDoorOfTheirQuest()
    {
        var shipped = SideDungeonGuide.ShippedFloorEnds(problem => Assert.Fail(problem));

        Assert.Equal(["f_0170_022", "f_0171_002", "f_0172_002", "f_0177_002", "f_0178_012", "f_0178_042", "f_0179_012",
            "f_0182_032", "f_0186_002"], shipped.Keys.Order(StringComparer.Ordinal));
        Assert.Equal([97], shipped["f_0178_042"].Select(end => end.Quest).Distinct());
    }

    [Fact]
    public void TheShippedBossQuestsAreTwelveFloorsEachWithItsEntrancesQuest()
    {
        var entrances = SideDungeonGuide.ShippedQuests(_ => { });
        var bosses = SideDungeonGuide.ShippedBossQuests(problem => Assert.Fail(problem));

        Assert.Equal(12, bosses.Count);
        Assert.All(bosses, pair => Assert.Contains(entrances,
            entrance => entrance.Key[..7] == pair.Key[..7] && entrance.Key[8] == pair.Key[8] &&
                entrance.Value.Contains(pair.Value)));
    }

    [Fact]
    public void TheGeneratedBossQuestsEqualTheTableTheyReplace()
    {
        // #2428: the table PR #2433 wrote by hand, now read from the boss doors' scripts into quests.json.
        var table = new Dictionary<string, int>
        {
            ["f_0173_032"] = 8,
            ["f_0174_012"] = 63,
            ["f_0175_012"] = 21,
            ["f_0177_002"] = 42,
            ["f_0178_012"] = 41,
            ["f_0178_042"] = 40,
            ["f_0180_002"] = 46,
            ["f_0181_012"] = 80,
            ["f_0183_042"] = 89,
            ["f_0184_002"] = 14,
            ["f_0185_002"] = 88,
            ["f_0186_002"] = 113,
        };

        Assert.Equal(table.OrderBy(p => p.Key, StringComparer.Ordinal),
            SideDungeonGuide.ShippedBossQuests(problem => Assert.Fail(problem)).OrderBy(p => p.Key, StringComparer.Ordinal));
    }

    [Fact]
    public void EachFloorsBossQuestIsItsBossDoorsFirstQuest()
    {
        const string Json = """
            {"quests": [], "bossDoors": [
              {"field": "f_0180_092", "door": "door_0002", "quests": [7, 9]},
              {"field": "f_0181_092", "door": "door_0005", "quests": [8]},
              {"field": "f_0182_092", "door": "door_0002", "quests": []}]}
            """;

        Assert.Equal([new KeyValuePair<string, int>("f_0180_092", 7)], SideDungeonGuide.BossQuestsByFloor(Json));
        Assert.Throws<FormatException>(() => SideDungeonGuide.BossQuestsByFloor("""{"quests": []}"""));
    }

    [Fact]
    public void TheQuestsAreThoseWhoseTargetIsASideDungeonsField()
    {
        const string Json = """
            {"format": 1, "quests": [
              {"id": 3, "target": {"field": "f_0180_091"}},
              {"id": 4, "target": {"field": "f_0180_091"}},
              {"id": 6, "target": {"field": "f_0001_001"}},
              {"id": 7, "target": {"field": null}},
              {"id": 8, "target": null}
            ]}
            """;

        var found = SideDungeonGuide.QuestsByEntrance(Json);

        Assert.Equal(["f_0180_091"], found.Keys);
        Assert.Equal([3, 4], found["f_0180_091"]);
    }

    [Fact]
    public void TheShippedQuestsNameEachOfTheSeventeenEntrances()
    {
        var problems = new List<string>();

        var found = SideDungeonGuide.ShippedQuests(problems.Add);

        Assert.Empty(problems);
        Assert.Equal(17, found.Count);
    }
}
