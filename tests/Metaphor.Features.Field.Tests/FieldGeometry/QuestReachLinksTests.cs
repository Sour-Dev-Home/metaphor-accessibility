using System.Text.Json;
using Metaphor.FieldGeometry;

namespace Metaphor.Features.Field.Tests.FieldGeometry;

/// <summary>What joins a quest's people beyond the navmesh (#2428): talk volumes, people's rides into a field, and the
/// side-dungeon boss doors' quests. Made-up scripts and world model entries only, never the game's files.</summary>
[Trait("Category", "Unit")]
public sealed class QuestReachLinksTests
{
    private const byte Load = 1, LoadInt = 2, Call = 6, PrepCallK = 8, NewObj = 0x21, AppendArray = 0x22;
    private const string Root = "COMMON/field/source/script/";

    private static IReadOnlyList<SquirrelFunction> Read(params SquirrelMapCallsTests.Function[] functions) =>
        SquirrelScript.Read(DungeonMechanismsTests.Script(functions))!;

    // A boss door's function: an array of the given cells (an int, or null for a literal), then the shared call.
    private static SquirrelFunction Door(params int?[] cells)
    {
        var code = new List<SquirrelInstruction> { new(0, Load, 1, 0, 0), new(cells.Length, NewObj, 2, 0, 1) };
        code.AddRange(cells.Select(c => c is { } n ? new SquirrelInstruction(n, AppendArray, 2, 2, 255) : new(1, AppendArray, 2, 1, 255)));
        code.Add(new(10, LoadInt, 3, 0, 0));
        code.Add(new(2, PrepCallK, 5, 0, 6));
        code.Add(new(5, Call, 255, 6, 5));
        return new("door_0002", ["message/field/x.msg", "event", QuestReachLinks.BossDoorCall], code);
    }

    [Fact]
    public void AVolumeThatFindsOnePersonByNpcIdAndTalksIsATalkVolume()
    {
        var functions = Read(
            DungeonMechanismsTests.Fn("Col_talk00", ("FldNpcGetUidByNpcID", [1014L]), ("FldNpcOnTalk", [null])),
            DungeonMechanismsTests.Fn("Col_two", ("FldNpcGetUidByNpcID", [1L]), ("FldNpcGetUidByNpcID", [2L]), ("FldNpcOnTalk", [null])),
            DungeonMechanismsTests.Fn("Col_look", ("FldNpcGetUidByNpcID", [5L])));

        Assert.Equal([("Col_talk00", 1014)], QuestReachLinks.Talks(functions));
    }

    [Fact]
    public void ABossDoorsQuestsAreTheFirstCellOfEachSix()
    {
        Assert.Equal([113, 120], QuestReachLinks.BossQuests(Door(113, null, null, null, 712, null, 120, null, null, null, 713, null)));
        // Not whole quests, a quest cell not an integer, or no call: none.
        Assert.Null(QuestReachLinks.BossQuests(Door(113, null, null)));
        Assert.Null(QuestReachLinks.BossQuests(Door(null, null, null, null, 712, null)));
        Assert.Null(QuestReachLinks.BossQuests(new SquirrelFunction("door_0001", [], [new(0, Load, 1, 0, 0)])));
    }

    [Fact]
    public void TheScriptsGiveTalkVolumesRidesAndBossDoors()
    {
        var scripts = new Dictionary<string, byte[]>
        {
            [Root + "collision/f_0013_010.cnut"] = DungeonMechanismsTests.Script(
                DungeonMechanismsTests.Fn("Col_talk00", ("FldNpcGetUidByNpcID", [1014L]), ("FldNpcOnTalk", [null])),
                DungeonMechanismsTests.Fn("Col_talk01", ("FldNpcGetUidByNpcID", [1021L]), ("FldNpcOnTalk", [null]))),
            // A ferry's ride into the club field, and a helper copied into three people's scripts, which is no one's ride.
            [Root + "npc/npc_ferry.cnut"] = DungeonMechanismsTests.Script(
                DungeonMechanismsTests.Fn("jump_club", ("Func_CallField_MapID", [10L, 4L])),
                DungeonMechanismsTests.Fn("ReturnHome", ("Func_CallField_MapID", [10L, 0L]))),
            [Root + "npc/npc_b.cnut"] = DungeonMechanismsTests.Script(DungeonMechanismsTests.Fn("ReturnHome", ("Func_CallField_MapID", [10L, 0L]))),
            [Root + "npc/npc_c.cnut"] = DungeonMechanismsTests.Script(DungeonMechanismsTests.Fn("ReturnHome", ("Func_CallField_MapID", [10L, 0L]))),
        };
        var world = JsonDocument.Parse("""
            {"field": "f_0013_010", "volumes": [{"name": "collision_001", "function": "Col_talk00"},
              {"name": "collision_003", "function": "Col_talk01"}, {"name": "collision_009", "function": null}]}
            """).RootElement;

        var (talks, landings, doors) = QuestReachLinks.Read(scripts.Keys, p => scripts.GetValueOrDefault(p),
            f => f == "f_0013_010" ? world : null, map => map == 10 ? "f_0003_003" : null,
            new HashSet<int> { 1014 }, new HashSet<string> { "f_0003_003" });

        Assert.Equal([new TalkVolume("f_0013_010", "collision_001", 1014)], talks);
        Assert.Equal([new Landing("f_0003_003", 4, "npc/npc_ferry", "jump_club")], landings);
        Assert.Empty(doors);
        var json = QuestReachLinks.Write(talks, landings, [new BossDoor("f_0186_002", "door_0002", [113])]);
        using var doc = JsonDocument.Parse("{\"quests\": []" + json + "}");
        Assert.Equal("collision_001", doc.RootElement.GetProperty("talks")[0].GetProperty("volume").GetString());
        Assert.Equal(4, doc.RootElement.GetProperty("landings")[0].GetProperty("position").GetInt32());
        Assert.Equal(113, doc.RootElement.GetProperty("bossDoors")[0].GetProperty("quests")[0].GetInt32());
    }
}
