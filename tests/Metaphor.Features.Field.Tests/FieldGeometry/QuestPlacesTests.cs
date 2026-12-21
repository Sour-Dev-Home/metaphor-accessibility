using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using System.Text.Json;
using Metaphor.FieldGeometry;
using static Metaphor.Features.Field.Tests.FieldGeometry.DungeonMechanismsTests;

namespace Metaphor.Features.Field.Tests.FieldGeometry;

/// <summary>Placing a quest target its sites and people don't place (#2426, docs/findings/side-quests-static.md): from
/// the person, volume, door, gimmick, enemy row or chest a script naming the quest points at, a chest holding the needed
/// item, else an arrival as a fallback. Made-up scripts, tables and fields only, never the game's.</summary>
[Trait("Category", "Unit")]
public sealed class QuestPlacesTests
{
    private const string Root = "COMMON/field/source/script/";
    private const int Needed = 0x5029;

    // A dungeon floor with a door, a gimmick, an enemy spawn, a chest, two people and a volume; a town with three
    // people; and the travel map.
    private static readonly Dictionary<string, string> Fields = new()
    {
        ["f_0170_002"] = """
            {"field": "f_0170_002", "volumes": [{"name": "col_a", "function": "Col_Spring", "at": [130, 0, 140]}],
             "arrivals": [{"index": 1, "at": [1, 0, 1]}, {"index": 0, "at": [0, 0, 0]}],
             "doors": [{"id": 1, "name": "door_0001", "at": [-10, 0, -20]}, {"id": 2, "name": "door_0002", "at": [10, 0, 20]}],
             "objects": [{"kind": "gimmick", "id": 4, "name": "gimmick_004", "at": [30, 0, 40]},
               {"kind": "enemy", "id": 5, "name": "enemy_005", "at": [50, 0, 60]},
               {"kind": "chest", "id": 3, "name": "tbox_003", "at": [70, 0, 80]},
               {"kind": "npc", "id": 0, "name": "npc_000", "script": null, "at": [90, 0, 100]},
               {"kind": "npc", "id": 1, "name": "npc_001", "script": "npc_DUNGEON_01", "at": [110, 0, 120]}]}
            """,
        ["f_0001_001"] = """
            {"field": "f_0001_001", "volumes": [], "arrivals": [{"index": 0, "at": [2, 0, 2]}], "doors": [],
             "objects": [{"kind": "npc", "id": 0, "name": "npc_000", "script": "npc_0001_001_SHOP_01", "at": [5, 0, 5]},
               {"kind": "npc", "id": 1, "name": "npc_0001_001_MAN_02", "script": null, "at": [6, 0, 6]},
               {"kind": "npc", "id": 2, "name": "npc_002", "script": "npc_QUEST_042_001", "at": [7, 0, 7]},
               {"kind": "npc", "id": 3, "name": "npc_003", "script": "npc_0001_001_THIEF_01", "at": [8, 0, 8]}]}
            """,
        ["f_0170_003"] = """{"field": "f_0170_003", "volumes": [{"name": "col_far", "function": "Col_Far", "at": [9, 0, 9]}], "arrivals": [], "doors": [], "objects": []}""",
        ["f_0030_001"] = """{"field": "f_0030_001", "volumes": [], "arrivals": [{"index": 0, "at": [3, 0, 3]}], "doors": [], "objects": []}""",
    };

    private static JsonElement? World(string field) =>
        Fields.TryGetValue(field, out var json) ? JsonDocument.Parse(json).RootElement.Clone() : null;

    private static Dictionary<string, byte[]> Scripts() => new()
    {
        // A person whose own talk reads quest 40, and two who give the needed items of quests 41 and 42.
        [Root + "npc/npc_DUNGEON_01.cnut"] = Script(Fn("talk02", ("Quest_GetStatus", [40L]))),
        [Root + "npc/npc_0001_001_SHOP_01.cnut"] = Script(Fn("shop_talk", ("ItemGetWindowEventOpen", [0x5025L, 1L]))),
        [Root + "npc/npc_0001_001_MAN_02.cnut"] = Script(Fn("talk01", ("AddBagItem", [0x5004L, 1L]))),
        // Quest 42's own person reads it and takes the item: neither places the target.
        // A person who takes quest 42's item doesn't hold it.
        [Root + "npc/npc_0001_001_THIEF_01.cnut"] = Script(Fn("talk01", ("AddBagItem", [0x5004L, -1L]))),
        [Root + "npc/npc_QUEST_042_001.cnut"] = Script(Fn("talk03", ("Quest_GetStatus", [42L]), ("AddBagItem", [0x5004L, -1L]))),
        // A volume reaches quest 43's ready call through two of the script's own functions.
        [Root + "collision/f_0170_002.cnut"] = Script(
            Fn("Col_Spring", ("Spring_Select", [])),
            Fn("Spring_Select", ("Spring_Play", [])),
            Fn("Spring_Play", ("Quest_SetState_ReadyToDebrief", [43L]))),
        // Quest 44 sets a door by its resource id and plays a gimmick by its layout name.
        [Root + "door/door_0170_002.cnut"] = Script(
            Fn("setup", ("Quest_GetStatus", [44L]), ("FldDoorGetUidByResrcUid", [2L]), ("FldDoorSetAction", [null, 0L]))),
        [Root + "gimmick/gimmick_0170_002.cnut"] = Script(
            Fn("setup", ("DNG_G_LeverSetup", ["gimmick_001", 1L]), ("Quest_GetStatus", [44L]), ("FldGmcGetUidByLayoutName", ["gimmick_004"]))),
        // One init function serves quests 46 (a chest row) and 45 (an enemy row added by a function of its own);
        // another names a person by table number beside quest 47's report, and quest 51's progression alone.
        [Root + "init/fini_0170_002.cnut"] = Script(
            Fn("pre_fadein_init", ("Quest_GetStatus", [46L]), ("BitOn", [0x3000L]), ("FldSaveEntryGimmickDestination_Register", [2L, 7L]),
                ("Quest_GetStatus", [45L]), ("FldSaveEntryEnemyCheckScript_Register", [31L, 3L]), ("addEnemy_quest_45", [31L])),
            Fn("addEnemy_quest_45", ("FldSaveEntryEnemyCheckScript_AddEnemyTableNo", [null, 2L]), ("other_door", [])),
            // Called in quest 45's stretch, but it names quest 60: its door isn't 45's.
            Fn("other_door", ("Quest_GetStatus", [60L]), ("FldDoorGetUidByResrcUid", [1L])),
            Fn("post_fadein_init", ("FldNpcGetUidByTableNo", [0L]), ("REPORT_QUEST", [47L])),
            Fn("init", ("Quest_AdvanceProgression", [51L]))),
        // A helper copied into three scripts names quest 49: it places nothing.
        [Root + "init/fini_0001_001.cnut"] = Script(Fn("common_ready", ("Quest_SetState_ReadyToDebrief", [49L]), ("FldNpcGetUidByTableNo", [0L]))),
        [Root + "collision/f_0001_001.cnut"] = Script(Fn("common_ready", ("Quest_SetState_ReadyToDebrief", [49L]), ("FldNpcGetUidByTableNo", [0L]))),
        [Root + "door/door_0001_001.cnut"] = Script(Fn("common_ready", ("Quest_SetState_ReadyToDebrief", [49L]), ("FldNpcGetUidByTableNo", [0L]))),
        // A volume four calls away from quest 55's ready call is too far to count.
        [Root + "collision/f_0170_003.cnut"] = Script(
            Fn("Col_Far", ("Far_A", [])), Fn("Far_A", ("Far_B", [])), Fn("Far_B", ("Far_C", [])), Fn("Far_C", ("Far_D", [])),
            Fn("Far_D", ("Quest_SetState_ReadyToDebrief", [55L]))),
        // The travel map reads quest 50 on the way there; that names no place.
        [Root + "collision/f_0030_001.cnut"] = Script(Fn("Grand_GoTo_D3_Inner", ("Quest_GetStatus", [50L]))),
    };

    private static QuestPlaceTables Tables() => new(["f_0001_001", "f_0030_001", "f_0170_002", "f_0170_003"],
        [new(257, -1, 170, 1, 9, 600, 0, 1, -1, 180, 1f), new(257, -1, 170, 1, 8, 600, 0, 1, -1, 180, 1f),
         new(257, -1, 170, 2, 5, 601, 21, 2, -1, 180, 1f)],
        [new ChestRow(7, 170, 2, 3, Needed), new ChestRow(8, 170, 2, 9, null)],
        new HashSet<string>(StringComparer.Ordinal) { "f_0030_001" });

    private static QuestPlaces Read()
    {
        var scripts = Scripts();
        return QuestPlaces.Read(scripts.Keys, p => scripts.GetValueOrDefault(p));
    }

    private static (IReadOnlyList<QuestPlace> Places, string? Reason) For(int quest, int? needs = null, string? destination = "f_0001_001",
        params string[] people) => Read().For(quest, needs, people, destination, World, Tables());

    private static string Show(QuestPlace p) => $"{p.Field} {p.Evidence} {p.At.X} {p.At.Z} {p.From}";

    [Fact]
    public void APersonsOwnScriptThatNamesTheQuestOrGivesItsItemPlacesItAtThePerson()
    {
        Assert.Equal(["f_0170_002 person 110 120 npc/npc_DUNGEON_01 talk02"], For(40).Places.Select(Show));
        Assert.Equal(["f_0001_001 person 5 5 npc/npc_0001_001_SHOP_01 shop_talk"], For(41, 0x5025).Places.Select(Show));
        // Found by the person's name when the world model gives it no script; the quest's own person is left out.
        Assert.Equal(["f_0001_001 person 6 6 npc/npc_0001_001_MAN_02 talk01"],
            For(42, 0x5004, "f_0001_001", "npc/npc_QUEST_042_001").Places.Select(Show));
    }

    [Fact]
    public void AVolumeWhoseFunctionReachesTheQuestsCallPlacesIt()
    {
        Assert.Equal(["f_0170_002 volume 130 140 collision/f_0170_002 Spring_Play"], For(43).Places.Select(Show));
    }

    [Fact]
    public void WhatTheQuestsCallsNamePlacesIt()
    {
        Assert.Equal(
            ["f_0170_002 door 10 20 door/door_0170_002 setup: door 2",
             "f_0170_002 gimmick 30 40 gimmick/gimmick_0170_002 setup: gimmick_004"],
            For(44).Places.Select(Show));
        // An enemy row added in the quest's stretch by a function of the script's own, not the chest row of the quest
        // before it in the same function.
        Assert.Equal(["f_0170_002 spawn 50 60 init/fini_0170_002 pre_fadein_init: enemy row 2, spawn 5, encounter 601"],
            For(45).Places.Select(Show));
        Assert.Equal(["f_0170_002 chest 70 80 init/fini_0170_002 pre_fadein_init: chest row 7"], For(46).Places.Select(Show));
        // A function that names no other quest is all the quest's: the person by table number before the report.
        Assert.Equal(["f_0170_002 person 90 100 init/fini_0170_002 post_fadein_init: person 0"], For(47).Places.Select(Show));
    }

    [Fact]
    public void AChestHoldingTheNeededItemPlacesIt()
    {
        Assert.Equal(["f_0170_002 chest 70 80 chest row 7: item 0x5029"], For(48, Needed).Places.Select(Show));
    }

    [Fact]
    public void WithNothingElseTheFieldsFirstArrivalIsAFallbackAndElseTheReasonIsGiven()
    {
        // A copied helper names no place, so the destination's arrival stands in.
        Assert.Equal(["f_0001_001 arrival 2 2 arrival 0 of its destination, a fallback"], For(49).Places.Select(Show));
        // The travel map's script isn't an anchor: the destination's lowest arrival.
        Assert.Equal(["f_0170_002 arrival 0 0 arrival 0 of its destination, a fallback"], For(50, destination: "f_0170_002").Places.Select(Show));
        // An anchor with nothing to place gives its own field.
        Assert.Equal(["f_0170_002 arrival 0 0 arrival 0 of its scripts' field, a fallback"], For(51).Places.Select(Show));
        var none = For(52, destination: "f_0099_001");
        Assert.Empty(none.Places);
        Assert.Equal("nothing places it, and f_0099_001 has no world model file", none.Reason);
        Assert.Equal("no script names it by a constant and it has no destination map", For(53, destination: null).Reason);
        // The far volume doesn't count, and its field has no arrival to fall back on.
        var far = For(55);
        Assert.Empty(far.Places);
        Assert.Equal("nothing places it, and f_0170_003 has no arrival", far.Reason);
    }

    [Fact]
    public void ATargetWithNoPositionGetsItsPlacesInTheDataFileAndOneWithAPositionDoesNot()
    {
        var records = new[] { Record(40, map: 1), Record(54, map: 1), Record(52, map: 9), Record(57, map: 1) };
        // Quest 57's target person stands where the world model places that name.
        var person = new QuestNpc(57, 1, "npc_0001_001_MAN_02", "", []);
        var site = new QuestSite(54, "f_0001_001", "door/door_0001_001", "door_0001", "Quest_GetStatus", new Vector3(4, 0, 4));
        var joins = new QuestJoins(map => map switch { 1 => "f_0001_001", 9 => "f_0099_001", _ => null }, World, _ => [], _ => null, [], Tables());

        var quests = Quests.Build(records, [], [person], [site], joins, places: Read());

        Assert.Equal(["40 1 -", "54 0 -", "52 0 nothing places it, and f_0099_001 has no world model file", "57 0 -"],
            quests.Select(q => $"{q.Record.Id} {q.Places!.Count} {q.Unplaced ?? "-"}"));
        using var doc = JsonDocument.Parse(Quests.Write(quests, joins));
        var target = doc.RootElement.GetProperty("quests")[0].GetProperty("target");
        var place = Assert.Single(target.GetProperty("places").EnumerateArray().ToList());
        Assert.Equal(("f_0170_002", "person", "npc/npc_DUNGEON_01 talk02", 110f),
            (place.GetProperty("field").GetString(), place.GetProperty("evidence").GetString(), place.GetProperty("from").GetString(),
             place.GetProperty("at")[0].GetSingle()));
        Assert.Equal(JsonValueKind.Null, target.GetProperty("unplaced").ValueKind);
        Assert.Contains("places", doc.RootElement.GetProperty("unverified").EnumerateArray().Select(u => u.GetString()));
    }

    [Fact]
    public void TheChestTableGivesEachUsedRowsFieldChestAndItem()
    {
        var bytes = new byte[0x10 + (3 * ChestTable.RowSize)];
        Encoding.ASCII.GetBytes("TBXTBL").CopyTo(bytes, 0);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(8), 3);
        void Row(int i, int a, int b, int chest, int item)
        {
            var at = 0x10 + (i * ChestTable.RowSize);
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(at + 0x8), (ushort)a);
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(at + 0xa), (ushort)b);
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(at + 0xc), (ushort)chest);
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(at + 0xe), (ushort)item);
        }
        Row(0, 186, 2, 3, Needed);
        Row(2, 151, 5, 1, 0xffff);

        var rows = ChestTable.Parse(bytes);

        Assert.Equal([new ChestRow(0, 186, 2, 3, Needed), new ChestRow(2, 151, 5, 1, null)], rows);
        Assert.Equal("f_0186_002", rows![0].Field);
        Assert.Null(ChestTable.Parse(bytes.AsSpan(0, 0x20)));
        Assert.Null(ChestTable.Parse(Encoding.ASCII.GetBytes("GPSTBL\0\0\0\0\0\0\0\0\0\0")));
    }

    private static QuestRecord Record(int id, int? map) =>
        new(id, null, null, 0, null, null, null, map, 0, [], null, [], null, null, 0);
}
