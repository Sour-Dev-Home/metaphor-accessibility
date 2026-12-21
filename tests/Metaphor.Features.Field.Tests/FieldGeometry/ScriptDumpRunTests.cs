using Metaphor.FieldGeometry;

namespace Metaphor.Features.Field.Tests.FieldGeometry;

/// <summary>The script dump a finding quotes from (#2186): a function by instruction, and calls by name and constant
/// across scripts. Made-up scripts only, never the game's files.</summary>
[Trait("Category", "Unit")]
public sealed class ScriptDumpRunTests
{
    private const string Door = "COMMON/field/source/script/door/door_0153_010.cnut";

    private static Dictionary<string, byte[]> Scripts() => new()
    {
        [Door] = DungeonMechanismsTests.Script(
            DungeonMechanismsTests.Fn("door_0005", ("BitGet", [0x2b30L]), ("DNG_G_Doorlocked", [false])),
            DungeonMechanismsTests.Fn("door_0016", ("Quest_GetStatus", [3L]))),
        ["COMMON/field/source/script/npc/npc_D04_10_01.cnut"] = DungeonMechanismsTests.Script(
            DungeonMechanismsTests.Fn("talk01", ("BitOn", [0x2b30L]), ("BitOn", [0x2b31L]))),
    };

    [Fact]
    public void AFunctionPrintsEachInstructionWithTheConstantItNames()
    {
        var output = new StringWriter();
        var scripts = Scripts();

        var code = ScriptDumpRun.Run("--script-dump", ["door/door_0153_010", "door_0005"], p => scripts.GetValueOrDefault(p), [],
            output, TextWriter.Null);

        Assert.Equal(0, code);
        var lines = output.ToString().ReplaceLineEndings("\n").TrimEnd().Split('\n');
        Assert.StartsWith("== door_0005", lines[0], StringComparison.Ordinal);
        Assert.Equal("   0 PREPCALLK   a0=2 a1=0 a2=0 a3=3  \"BitGet\"", lines[1]);
        Assert.Equal("   1 LOADINT     a0=4 a1=11056 a2=0 a3=0", lines[2]);
        Assert.Contains(lines, l => l.EndsWith("\"DNG_G_Doorlocked\"", StringComparison.Ordinal));
    }

    [Fact]
    public void AGetkPrintsByNameWithTheSlotItReadsAndACallFindsTheSlotsValue()
    {
        var scripts = new Dictionary<string, byte[]>
        {
            [Door] = ScriptCallArgsTests.Bytes(ScriptCallArgsTests.TopLevel(("questID", 3)),
                ScriptCallArgsTests.CallWithSlot("talk01", "ACCEPT_QUEST", "questID")),
        };
        var output = new StringWriter();

        ScriptDumpRun.Run("--script-dump", ["door/door_0153_010", "talk01"], p => scripts.GetValueOrDefault(p), [], output, TextWriter.Null);

        Assert.Contains("   1 GETK        a0=4 a1=1 a2=0 a3=0  \"questID\"", output.ToString().ReplaceLineEndings("\n").Split('\n'));
        Assert.Equal(["door/door_0153_010 talk01: ACCEPT_QUEST(0x3)"],
            ScriptDumpRun.Calls(scripts.Keys, p => scripts.GetValueOrDefault(p), ["ACCEPT_QUEST"], []));
    }

    [Fact]
    public void CallsAreFoundByNameAndConstantAcrossScripts()
    {
        var scripts = Scripts();

        var lines = ScriptDumpRun.Calls(scripts.Keys, p => scripts.GetValueOrDefault(p), ["BitOn", "BitGet"], [0x2b30L]).ToList();

        Assert.Equal(["door/door_0153_010 door_0005: BitGet(0x2b30)", "npc/npc_D04_10_01 talk01: BitOn(0x2b30)"], lines);
        Assert.Equal(5, ScriptDumpRun.Calls(scripts.Keys, p => scripts.GetValueOrDefault(p), ["*"], []).Count());
    }

    [Fact]
    public void AMissingScriptOrFunctionAndABadCommandAreRefused()
    {
        var scripts = Scripts();
        byte[]? Read(string p) => scripts.GetValueOrDefault(p);

        Assert.Equal(1, ScriptDumpRun.Run("--script-dump", ["door/none", "f"], Read, [], TextWriter.Null, TextWriter.Null));
        Assert.Equal(1, ScriptDumpRun.Run("--script-dump", ["door/door_0153_010", "door_9"], Read, [], TextWriter.Null, TextWriter.Null));
        Assert.Equal(2, ScriptDumpRun.Run("--script-dump", ["door/door_0153_010"], Read, [], TextWriter.Null, TextWriter.Null));
        var error = new StringWriter();
        Assert.Equal(2, FieldGeometryCommand.Run(["--script-calls", "base.cpk", "BitOn"], _ => null, TextWriter.Null, error));
        Assert.Equal(ScriptDumpRun.Usage, error.ToString().Trim().ReplaceLineEndings("\n"));
    }
}
