using System.Text.Json;
using Metaphor.FieldGeometry;
using static Metaphor.Features.Field.Tests.FieldGeometry.DungeonMechanismsTests;

namespace Metaphor.Features.Field.Tests.FieldGeometry;

/// <summary>Where a side-dungeon quest ends on its floor besides a boss door (#2434), and the turn-ins and bounty clerks
/// the report calls don't give (#2435). Made-up scripts, tables and world model entries only, never the game's files.
/// </summary>
[Trait("Category", "Unit")]
public sealed class QuestFloorEndsTests
{
    private const byte Load = 1, LoadInt = 2, Call = 6, PrepCallK = 8, Eq = 15, Set = 13, NewObj = 0x21, AppendArray = 0x22;
    private const string Root = "COMMON/field/source/script/";

    private static readonly Dictionary<string, string> Fields = new()
    {
        ["f_0190_012"] = """
            {"field": "f_0190_012", "volumes": [{"name": "collision_000", "function": "c000", "at": [1, 2, 3]},
              {"name": "collision_001", "function": "c001", "at": [4, 5, 6]}],
             "objects": [{"kind": "chest", "name": "tbox_005", "id": 5, "at": [10, 0, 10]},
              {"kind": "chest", "name": "tbox_006", "id": 6, "at": [11, 0, 11]},
              {"kind": "gather", "name": "gather_pos_001", "id": 1, "at": [20, 0, 20]},
              {"kind": "gather", "name": "gather_pos_002", "id": 2, "at": [21, 0, 21]},
              {"kind": "gather", "name": "gather_pos_003", "id": 3, "at": [22, 0, 22]},
              {"kind": "enemy", "name": "enemy_004", "id": 4, "at": [30, 0, 30]},
              {"kind": "enemy", "name": "enemy_007", "id": 7, "at": [31, 0, 31]}]}
            """,
    };

    private static JsonElement? World(string field) =>
        Fields.TryGetValue(field, out var json) ? JsonDocument.Parse(json).RootElement.Clone() : null;

    // A volume's function: an array of the given cells (an int, or null for a literal), then the helper.
    private static SquirrelMapCallsTests.Function Dragon(string name, params int?[] cells)
    {
        var code = new List<SquirrelInstruction> { new(0, Load, 1, 0, 0), new(cells.Length, NewObj, 2, 0, 1) };
        code.AddRange(cells.Select(c => c is { } n ? new SquirrelInstruction(n, AppendArray, 2, 2, 255) : new(1, AppendArray, 2, 1, 255)));
        code.Add(new(2, PrepCallK, 5, 0, 6));
        code.Add(new(5, Call, 255, 6, 5));
        return new(name, ["message/field/x.msg", "event", QuestFloorEnds.DragonCall], []) { Exact = [.. code] };
    }

    private static Dictionary<string, byte[]> Scripts() => new()
    {
        // The volume of c000 starts quest 301's battle; c001 asks about quest 999, no quest of this dungeon.
        [Root + "collision/f_0190_012.cnut"] = Script(Dragon("c000", 301, null, null, null, 700, null), Dragon("c001", 999, null, null, null, 701, null)),
        // After reading quest 302, a chest row; after 303, two gather rows; after 304, a count its own function fills
        // with two enemy rows. After 999's read, a chest row that isn't this dungeon's quest's.
        [Root + "init/fini_0190_012.cnut"] = Script(
            Fn("pre_fadein_init",
                ("Quest_GetStatus", [302L]), ("FldSaveEntryGimmickDestination_Register", [2L, 40L]),
                ("Quest_GetStatus", [303L]), ("FldSaveEntryGimmickDestination_Register", [5L, 500L]),
                ("FldSaveEntryGimmickDestination_Register", [5L, 501L]),
                ("Quest_GetStatus", [304L]), ("FldSaveEntryEnemyCheckScript_Register", [11L, 2L]), ("addEnemy_quest_304", [11L]),
                ("Quest_GetStatus", [999L]), ("FldSaveEntryGimmickDestination_Register", [2L, 41L]),
                // After quest 302's read, one of a quest in a variable: its chest row is no constant quest's.
                ("Quest_GetStatus", [302L]), ("Quest_GetStatus", [null]), ("FldSaveEntryGimmickDestination_Register", [2L, 41L])),
            Fn("addEnemy_quest_304", ("FldSaveEntryEnemyCheckScript_AddEnemyTableNo", [null, 1L]),
                ("FldSaveEntryEnemyCheckScript_AddEnemyTableNo", [null, 0L]))),
        // Each gather point passes its row to the quest's helper; the third passes another.
        [Root + "gather/gather_0190_012.cnut"] = Script(
            Fn("gather_pos_001", ("GetKeyItem", [500L])), Fn("gather_pos_002", ("GetKeyItem", [501L])),
            Fn("gather_pos_003", ("GetKeyItem", [502L]))),
    };

    private static IReadOnlyList<FloorEnd> Read()
    {
        var scripts = Scripts();
        return QuestFloorEnds.Read(scripts.Keys, p => scripts.GetValueOrDefault(p), World,
            new Dictionary<string, IReadOnlySet<int>> { ["f_0190_012"] = new HashSet<int> { 301, 302, 303, 304 } },
            [new(257, -1, 190, 12, 7, 600, 0, 1, -1, 180, 1f), new(257, -1, 190, 12, 4, 601, 0, 1, -1, 180, 1f)],
            [new ChestRow(40, 190, 12, 5, 0x5001), new ChestRow(41, 190, 12, 6, null)]);
    }

    private static string Show(FloorEnd e) => $"{e.Quest} {e.Kind} {string.Join(",", e.Things.Select(t => t.Name))}";

    [Fact]
    public void EachQuestOfTheDungeonGetsTheEndItsFloorsScriptsName()
    {
        Assert.Equal(
            [
                "301 volume collision_000", "302 chest tbox_005", "303 gather gather_pos_001,gather_pos_002",
                "304 spawns enemy_004,enemy_007",
            ],
            Read().Select(Show));
    }

    [Fact]
    public void AnEndSaysWhereItWasRead()
    {
        var ends = Read();

        Assert.Equal("collision/f_0190_012 c000: QuestDungeonBossDragon", ends[0].From);
        Assert.Equal("init/fini_0190_012 pre_fadein_init: chest row 40", ends[1].From);
        Assert.Equal("init/fini_0190_012 pre_fadein_init: gather row 500; init/fini_0190_012 pre_fadein_init: gather row 501", ends[2].From);
        Assert.Equal("init/fini_0190_012 pre_fadein_init: addEnemy_quest_304, enemy rows 1, 0", ends[3].From);
        Assert.Equal(new System.Numerics.Vector3(1, 2, 3), ends[0].Things[0].At);
    }

    [Fact]
    public void TheEndsAreWrittenAsAMemberOfTheQuestsFile()
    {
        using var doc = JsonDocument.Parse("{\"quests\": []" + QuestFloorEnds.Write(Read()) + "}");
        var first = doc.RootElement.GetProperty("floorEnds")[0];

        Assert.Equal("f_0190_012", first.GetProperty("field").GetString());
        Assert.Equal(301, first.GetProperty("quest").GetInt32());
        Assert.Equal("volume", first.GetProperty("kind").GetString());
        Assert.Equal("collision_000", first.GetProperty("things")[0].GetProperty("name").GetString());
        Assert.Equal(3f, first.GetProperty("things")[0].GetProperty("at")[2].GetSingle());
        Assert.Equal(",\n  \"floorEnds\": []", QuestFloorEnds.Write([]));
    }

    [Fact]
    public void AFloorIsAnotherFieldOfTheEntrancesGroupAndTens()
    {
        // Group 180 is a side dungeon's; 190 isn't.
        var floors = QuestsRun.Floors([Quest(301, "f_0180_011"), Quest(5, "f_0001_001"), Quest(6, "f_0190_011")],
            ["f_0180_011", "f_0180_012", "f_0180_021", "f_0181_012", "f_0001_002", "f_0190_012"]);

        Assert.Equal(["f_0180_012"], floors.Keys);
        Assert.Equal([301], floors["f_0180_012"]);
    }

    // A rank table: follower 3 rank 0 needs quest 401, follower 3 rank 2 none, follower 4 rank 1 quest 402.
    private static SquirrelFunction RankTable()
    {
        var code = new List<SquirrelInstruction> { new(4, NewObj, 3, 0, 1) };
        void Block(int follower, int rank, int quest)
        {
            code.Add(new(follower, LoadInt, 4, 0, 0));
            code.Add(new(4, Eq, 4, 1, 0));
            code.Add(new(rank, LoadInt, 4, 0, 0));
            code.Add(new(4, Eq, 4, 2, 0));
            code.Add(new(0, LoadInt, 4, 0, 0));
            code.Add(new(quest, LoadInt, 5, 0, 0));
            code.Add(new(3, Set, 255, 4, 5));
            // Slot 1, not the quest.
            code.Add(new(1, LoadInt, 4, 0, 0));
            code.Add(new(7, LoadInt, 5, 0, 0));
            code.Add(new(3, Set, 255, 4, 5));
        }
        Block(3, 0, 401);
        Block(3, 2, 0xffff);
        Block(4, 1, 402);
        return new(QuestTurnIns.RankFunction, [], code, 3);
    }

    [Fact]
    public void AFollowersRankTableGivesTheQuestInSlotZero()
    {
        Assert.Equal([(3, 0, 401), (4, 1, 402)], QuestTurnIns.RankQuests(RankTable()));
    }

    [Fact]
    public void AQuestWithNoTurnInTalkEndsAtItsFollowersRankOrItsEvent()
    {
        var table = new SquirrelMapCallsTests.Function(QuestTurnIns.RankFunction, [], []) { Exact = [.. RankTable().Code] };
        var scripts = new Dictionary<string, byte[]> { [Root + "npc/00_Follower_Status.cnut"] = Script(table) };
        QuestStep Step(string script) => new(script, "f", "c");
        var quests = new[]
        {
            Quest(401, null),
            Quest(402, null, new QuestLoop([], [], [Step("npc/npc_QUEST_402_001")], [], [], [])),
            Quest(403, null, new QuestLoop([], [Step("COMMON/event/script/event_x.cnut")], [], [], [], [])),
            Quest(404, null, new QuestLoop([], [Step("door/door_0190_012")], [], [], [], [])),
        };

        var turnIns = QuestTurnIns.Read(scripts.Keys, p => scripts.GetValueOrDefault(p), quests);

        Assert.Equal(
            [
                new QuestTurnIn(401, QuestTurnIns.Follower, 3, 0, $"npc/00_Follower_Status {QuestTurnIns.RankFunction}: follower 3, rank 0"),
                new QuestTurnIn(403, QuestTurnIns.Event, null, null, "COMMON/event/script/event_x.cnut f: c"),
            ],
            turnIns);
        using var doc = JsonDocument.Parse("{\"quests\": []" + QuestTurnIns.Write(turnIns, []) + "}");
        Assert.Equal(3, doc.RootElement.GetProperty("turnIns")[0].GetProperty("follower").GetInt32());
        Assert.Equal(JsonValueKind.Null, doc.RootElement.GetProperty("turnIns")[1].GetProperty("rank").ValueKind);
    }

    [Fact]
    public void AClerkIsAPersonWhoseTalkOpensTheBountyBoard()
    {
        var script = SquirrelScript.Read(Script(Fn("talk01", ("BitGet", [1L]), (QuestTurnIns.BoardCall, [])), Fn("talk02", ("BitGet", [2L]))))!;
        const string Placements = """
            {"people": [
              {"field": "f_0190_001", "name": "clerk_a", "talkScript": "npc_BARRACK", "function": "talk01", "at": [1, 0, 1]},
              {"field": "f_0190_001", "name": "clerk_a", "talkScript": "npc_BARRACK", "function": "talk01", "at": [1, 0, 1]},
              {"field": "f_0190_002", "name": "clerk_b", "talkScript": "npc_BARRACK", "function": "talk02", "at": [2, 0, 2]},
              {"field": "f_0190_003", "name": "clerk_c", "talkScript": "npc_BARRACK", "function": "-", "at": [3, 0, 3]},
              {"field": "f_0190_004", "name": "shop", "talkScript": "npc_SHOP", "function": "talk01", "at": [4, 0, 4]}]}
            """;

        var clerks = QuestTurnIns.Clerks(Placements, script);

        Assert.Equal([new BountyClerk("f_0190_001", "clerk_a", new(1, 0, 1), "talk01")], clerks);
        using var doc = JsonDocument.Parse("{\"quests\": []" + QuestTurnIns.Write([], clerks) + "}");
        Assert.Equal("clerk_a", doc.RootElement.GetProperty("clerks")[0].GetProperty("name").GetString());
    }

    private static Quest Quest(int id, string? destination, QuestLoop? loop = null) =>
        new(new QuestRecord(id, null, null, 0, null, null, null, null, 0, [], null, [], null, null, 0), "quest", "none", null, null,
            null, null, null, [], [], destination, [], "proven", [], [], loop);
}
