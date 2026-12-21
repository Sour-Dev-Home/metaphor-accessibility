using System.Text.Json;
using Metaphor.FieldGeometry;
using static Metaphor.Features.Field.Tests.FieldGeometry.DungeonMechanismsTests;

namespace Metaphor.Features.Field.Tests.FieldGeometry;

/// <summary>What starts and ends each quest in the scripts (#2241, docs/findings/side-quests-static.md): the quest
/// people's accept and report talks, the constant calls anywhere, items taken, battles and flags. Made-up scripts only,
/// never the game's.</summary>
[Trait("Category", "Unit")]
public sealed class QuestScriptsTests
{
    private const string Root = "COMMON/field/source/script/";

    private static Dictionary<string, byte[]> Scripts() => new()
    {
        // A quest person's script: the accept and report talks read the quest's number from a variable.
        [Root + "npc/npc_QUEST_007_001.cnut"] = Script(
            Fn("talk01", ("ACCEPT_QUEST", [null]), ("Quest_GetStatus", [null])),
            Fn("talk03", ("REPORT_QUEST", [null]), ("AddBagItem", [0x5001L, -2L]), ("AddBagItem", [0x188L, 1L]), ("BitOn", [0x100L])),
            // The helper's own copy, and a copied helper that ends another quest by its number.
            Fn("REPORT_QUEST", ("Quest_SetState_Completed", [null])),
            Fn("common_clear", ("Quest_SetState_ReadyToDebrief", [9L]))),
        // A second person of the quest: a report talk of the same name is its own step, and a flag its accept talk
        // turns on isn't an ending's.
        [Root + "npc/npc_QUEST_007_002.cnut"] = Script(
            Fn("talk01", ("BitOn", [0x300L])),
            Fn("talk03", ("REPORT_QUEST", [null]))),
        // A field script that sets quest 7 ready, copied into two scripts, beside a battle.
        [Root + "init/fini_0170_002.cnut"] = Script(
            Fn("post_fadein_init", ("SeqCallBattle", [600L]), ("Quest_SetState_ReadyToDebrief", [7L]), ("BitOn", [0x200L]))),
        [Root + "collision/f_0170_002.cnut"] = Script(
            Fn("post_fadein_init", ("SeqCallBattle", [600L]), ("Quest_SetState_ReadyToDebrief", [7L]), ("BitOn", [0x200L]))),
        // The bounty clerk: one function per counter row.
        [Root + "npc/npc_BARRACK.cnut"] = Script(
            Fn("barrack_03", ("Bounty_Accept", [null]), ("Bounty_Clear", [null]), ("AddBagItem", [0x501bL, -1L])),
            Fn("barrack_04", ("Bounty_Accept", [null]))),
        // The title screen's test menu sets quests by number; it is left out.
        ["COMMON/game/title/script/title_alpha2.cnut"] = Script(Fn("test_q", ("Quest_SetState_Completed", [7L]))),
    };

    private static QuestScripts Read()
    {
        var scripts = Scripts();
        return QuestScripts.Read(scripts.Keys, p => scripts.GetValueOrDefault(p));
    }

    [Fact]
    public void APersonsTalksAcceptAndReportTheQuestAndTheConstantCallsEndIt()
    {
        var loop = Read().For(7, ["npc/npc_QUEST_007_001", "npc/npc_QUEST_007_002"]);

        // The made-up talks pass a variable, so they are the quest's by the people table only.
        Assert.Equal([new QuestStep("npc/npc_QUEST_007_001", "talk01", "ACCEPT_QUEST", By: QuestScripts.ByTable)], loop.Accepts);
        Assert.Equal([new QuestStep("npc/npc_QUEST_007_001", "talk03", "REPORT_QUEST", By: QuestScripts.ByTable),
            new QuestStep("npc/npc_QUEST_007_002", "talk03", "REPORT_QUEST", By: QuestScripts.ByTable)], loop.TurnIns);
        // The same function in two scripts is one step with two copies; the helper's own copy, another quest's number
        // and the title menu are left out.
        Assert.Equal([new QuestStep("collision/f_0170_002", "post_fadein_init", QuestScripts.ReadyCall, 2)], loop.Ready);
        Assert.Equal([new QuestHandIn(0x5001, 2, "npc/npc_QUEST_007_001", "talk03")], loop.HandsIn);
        Assert.Equal([600, 600], loop.Battles.Select(b => b.Encounter));
        Assert.Equal(["0x100", "0x200"], loop.Flags);
    }

    [Fact]
    public void ABountyIsAcceptedAndReportedAtTheClerksRowFunction()
    {
        Assert.Equal("barrack_03", QuestScripts.ClerkFunction(3));

        var loop = Read().For(12, [], QuestScripts.ClerkFunction(3));

        Assert.Equal(["Bounty_Accept"], loop.Accepts.Select(s => s.Call));
        Assert.Equal(["barrack_03"], loop.TurnIns.Select(s => s.Function));
        Assert.Equal([0x501b], loop.HandsIn.Select(h => h.Item));
        Assert.Empty(loop.Ready);
    }

    [Fact]
    public void ABountysCounterRowPicksTheClerksFunctionInTheQuestsFile()
    {
        var scripts = Scripts();
        var records = QuestTable.Parse(QuestRecordBytes(12))!;
        var joins = new QuestJoins(_ => null, _ => null, _ => [], _ => null, []);

        var quest = Assert.Single(Quests.Build(records, [new BountyRow(3, 12, null)], [], [], joins,
            QuestScripts.Read(scripts.Keys, p => scripts.GetValueOrDefault(p))));

        Assert.Equal(["barrack_03"], quest.Loop!.Accepts.Select(s => s.Function));
        Assert.Equal(["barrack_03"], quest.Loop.TurnIns.Select(s => s.Function));
    }

    [Fact]
    public void AQuestNoScriptNamesHasNoSteps()
    {
        var loop = Read().For(99, []);

        Assert.Empty(loop.Accepts.Concat(loop.Ready).Concat(loop.TurnIns));
        Assert.Empty(loop.HandsIn);
        Assert.Empty(loop.Battles);
        Assert.Empty(loop.Flags);
    }

    [Fact]
    public void TheQuestsFileCarriesEachQuestsStartsAndEnds()
    {
        var scripts = Scripts();
        var people = new[] { new QuestNpc(7, 2, "npc_a", "npc_QUEST_007_001", ["talk01"], 28, null, null, [], [], "11111", "1111") };
        var records = QuestTable.Parse(QuestRecordBytes(7))!;
        var joins = new QuestJoins(_ => null, _ => null, _ => [], _ => null, []);

        var json = Quests.Write(Quests.Build(records, [], people, [], joins, QuestScripts.Read(scripts.Keys, p => scripts.GetValueOrDefault(p))), joins);

        using var doc = JsonDocument.Parse(json);
        // The made-up talks pass a number their script doesn't show, so their steps are the people table's (#2427).
        var unverified = doc.RootElement.GetProperty("unverified").EnumerateArray().Select(e => e.GetString()).ToList();
        Assert.Contains("starts", unverified);
        Assert.Contains("ends", unverified);
        Assert.Contains("by", unverified);
        var quest = Assert.Single(doc.RootElement.GetProperty("quests").EnumerateArray());
        Assert.Equal("talk01", quest.GetProperty("starts").GetProperty("accept")[0].GetProperty("function").GetString());
        Assert.Equal(QuestScripts.ByTable, quest.GetProperty("starts").GetProperty("accept")[0].GetProperty("by").GetString());
        var ends = quest.GetProperty("ends");
        Assert.Equal(2, ends.GetProperty("ready")[0].GetProperty("copies").GetInt32());
        Assert.Equal("REPORT_QUEST", ends.GetProperty("turnIn")[0].GetProperty("call").GetString());
        Assert.Equal("0x5001", ends.GetProperty("handsIn")[0].GetProperty("id").GetString());
        Assert.Equal(600, ends.GetProperty("battles")[0].GetProperty("encounter").GetInt32());
        Assert.Equal("[\"0x100\", \"0x200\"]", ends.GetProperty("flags").GetRawText());
    }

    // Quest 7's person and a person of quest 8 listed under quest 7 too: each talk reads its script's questID slot.
    private static QuestScripts SlotScripts()
    {
        var scripts = new Dictionary<string, byte[]>
        {
            [Root + "npc/npc_QUEST_007_001.cnut"] = ScriptCallArgsTests.Bytes(ScriptCallArgsTests.TopLevel(("questID", 7)),
                ScriptCallArgsTests.CallWithSlot("talk01", "ACCEPT_QUEST", "questID"),
                ScriptCallArgsTests.CallWithSlot("talk03", "REPORT_QUEST", "questID")),
            [Root + "npc/npc_QUEST_008_001.cnut"] = ScriptCallArgsTests.Bytes(ScriptCallArgsTests.TopLevel(("questID", 8)),
                ScriptCallArgsTests.CallWithSlot("talk01", "ACCEPT_QUEST", "questID")),
        };
        return QuestScripts.Read(scripts.Keys, p => scripts.GetValueOrDefault(p));
    }

    [Fact]
    public void APersonsTalkServesTheQuestItsScriptsQuestIdNames()
    {
        var scripts = SlotScripts();

        var loop = scripts.For(7, ["npc/npc_QUEST_007_001", "npc/npc_QUEST_008_001"]);

        // Quest 8's person's talk names quest 8, so it isn't quest 7's though the table lists it.
        Assert.Equal([new QuestStep("npc/npc_QUEST_007_001", "talk01", "ACCEPT_QUEST")], loop.Accepts);
        Assert.Equal([new QuestStep("npc/npc_QUEST_007_001", "talk03", "REPORT_QUEST")], loop.TurnIns);
        Assert.All(loop.Accepts.Concat(loop.TurnIns), s => Assert.Equal(QuestScripts.ByScript, s.By));
        // Its number is found anywhere, with no people listed.
        Assert.Equal(["npc/npc_QUEST_008_001"], scripts.For(8, []).Accepts.Select(s => s.Script));
    }

    [Fact]
    public void AHelpersCopyCountsThroughItsCallerAndAFunctionWithAnUnknownCallIsTheTables()
    {
        // REPORT_QUEST's own copy completes the quest its one caller passes; talk01 reports 7 once by its slot and once
        // with a number the script doesn't show.
        var helper = new SquirrelFunction("REPORT_QUEST", ["Quest_SetState_Completed"],
            [new(0, 8, 2, 0, 3), new(1, 10, 4, 0, 0), new(2, 6, 0xFF, 3, 2)], Parameters: 2);
        var talk = ScriptCallArgsTests.CallWithSlot("talk01", "REPORT_QUEST", "questID");
        var unknown = talk with { Code = [.. talk.Code, new(0, 8, 2, 0, 3), new(0, 6, 4, 9, 0), new(2, 6, 0xFF, 3, 2)] };
        var scripts = new Dictionary<string, byte[]>
        {
            [Root + "collision/f_0170_002.cnut"] = ScriptCallArgsTests.Bytes(ScriptCallArgsTests.TopLevel(("questID", 7)),
                helper, ScriptCallArgsTests.CallWithSlot("c001", "REPORT_QUEST", "questID")),
            [Root + "npc/npc_QUEST_007_001.cnut"] = ScriptCallArgsTests.Bytes(ScriptCallArgsTests.TopLevel(("questID", 7)), unknown),
        };

        var loop = QuestScripts.Read(scripts.Keys, p => scripts.GetValueOrDefault(p)).For(7, ["npc/npc_QUEST_007_001"]);

        Assert.Equal([new QuestStep("collision/f_0170_002", "c001", "REPORT_QUEST"),
            new QuestStep("npc/npc_QUEST_007_001", "talk01", "REPORT_QUEST", By: QuestScripts.ByTable)], loop.TurnIns);
    }

    [Fact]
    public void TheQuestsFileListsByAsUnverifiedOnlyWhenAStepIsTheTables()
    {
        var people = new[] { new QuestNpc(7, 2, "npc_a", "npc_QUEST_007_001", ["talk01"], 28, null, null, [], [], "11111", "1111") };
        var records = QuestTable.Parse(QuestRecordBytes(7))!;
        var joins = new QuestJoins(_ => null, _ => null, _ => [], _ => null, []);

        var json = Quests.Write(Quests.Build(records, [], people, [], joins, SlotScripts()), joins);

        using var doc = JsonDocument.Parse(json);
        var unverified = doc.RootElement.GetProperty("unverified").EnumerateArray().Select(e => e.GetString()).ToList();
        Assert.DoesNotContain("by", unverified);
        // Steps the script resolves stay unverified until a session confirms the readings they rest on (#2437).
        Assert.Contains("starts", unverified);
        Assert.Contains("ends", unverified);
    }

    [Fact]
    public void TheDevSampleFunctionIsLeftOut()
    {
        var scripts = new Dictionary<string, byte[]>
        {
            [Root + "collision/f_1101_003.cnut"] = Script(Fn("script_skip_sample", ("ACCEPT_QUEST", [7L]), ("REPORT_QUEST", [7L])),
                Fn("c001", ("REPORT_QUEST", [7L]))),
        };

        var loop = QuestScripts.Read(scripts.Keys, p => scripts.GetValueOrDefault(p)).For(7, []);

        Assert.Empty(loop.Accepts);
        Assert.Equal([new QuestStep("collision/f_1101_003", "c001", "REPORT_QUEST")], loop.TurnIns);
    }

    // A QUEST table holding quest 7 alone: a type 3 row whose +0x1a is its own index, everything else unset.
    private static byte[] QuestRecordBytes(int number)
    {
        var bytes = new byte[0x10 + ((number + 1) * 0xe0)];
        "QUEST"u8.CopyTo(bytes);
        System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(8), number + 1);
        var start = 0x10 + (number * 0xe0);
        bytes.AsSpan(start, 0x60).Fill(0xff);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(start + 0x6), 3);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(start + 0x1a), (ushort)number);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(start + 0x20), 0);
        return bytes;
    }
}
