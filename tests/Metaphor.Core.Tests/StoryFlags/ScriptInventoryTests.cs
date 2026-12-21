using Metaphor.Features.Field;
using Metaphor.StoryFlags;

namespace Metaphor.Core.Tests.StoryFlags;

/// <summary>The script inventory (#1870): calls by name paired to their CALL by register, tallied over distinct
/// functions, and the formats a folder holds. Made-up functions, flags and files only, never the game's.</summary>
[Trait("Category", "Unit")]
public sealed class ScriptInventoryTests
{
    // PREPCALLK name -> register `to`; CALL the closure in `closure` with `args` arguments (this included) from
    // register `from`, so a one-argument call's argument is in `from + 1`.
    private static SquirrelInstruction Prep(int constant, byte to) => new(constant, ScriptSteps.PrepCallK, to, 0, 0);

    private static SquirrelInstruction Call(byte closure, byte args, byte from = 3, byte op = ScriptSteps.Call) =>
        new(closure, op, 0, from, args);

    private static SquirrelInstruction LoadInt(int value, byte to) => new(value, ScriptSteps.LoadInt, to, 0, 0);

    private static SquirrelInstruction Load(int constant, byte to) => new(constant, ScriptSteps.Load, to, 0, 0);

    private static SquirrelInstruction Move(byte from, byte to) => new(from, 0x0a, to, 0, 0);

    [Fact]
    public void ACallNestedInAnotherCallsArgumentsPairsWithItsOwnLookup()
    {
        // f(g(7)): f's lookup comes first, g's call closes before f's.
        var function = new SquirrelFunction("outer", ["f", "g"],
            [Prep(0, 5), Prep(1, 7), LoadInt(7, 9), Call(7, 2, 8), Call(5, 2, 6)]);

        var calls = ScriptCalls.Read(function);

        Assert.Equal([new NamedCall("g", CallArgument.Number, 7), new NamedCall("f", CallArgument.Other)], calls.Named);
        Assert.Equal(0, calls.Unnamed);
    }

    [Fact]
    public void AConstantLoadedIntoAnotherRegisterThanTheArgumentIsNotTheArgument()
    {
        var function = new SquirrelFunction("x", ["BitOn"], [Prep(0, 3), LoadInt(0x10, 9), Call(3, 2)]);

        Assert.Equal([new NamedCall("BitOn", CallArgument.Other)], ScriptCalls.Read(function).Named);
    }

    [Fact]
    public void ACallOfSeveralArgumentsKeepsItsFirstTextArgument()
    {
        // Register("e_2", 0), as a gimmick registers the battle its enemies start (#2397).
        var function = new SquirrelFunction("s_3", ["Register", "e_2"], [Prep(0, 3), Load(1, 4), LoadInt(0, 5), Call(3, 3)]);

        Assert.Equal([new NamedCall("Register", CallArgument.Other, First: "e_2")], ScriptCalls.Read(function).Named);
    }

    [Fact]
    public void ATailCallIsACall()
    {
        var function = new SquirrelFunction("x", ["BitGet"], [Prep(0, 3), LoadInt(0x10, 4), Call(3, 2, op: ScriptSteps.TailCall)]);

        Assert.Equal([new NamedCall("BitGet", CallArgument.Number, 0x10)], ScriptCalls.Read(function).Named);
    }

    [Fact]
    public void ReadsNoArgumentATextArgumentAVariableAndAnUnnamedCallee()
    {
        var function = new SquirrelFunction("x", ["SeqCallCalendar", "SeqCallEvent", "e99_001_001", "BitOn"],
            [
                Prep(0, 3), Call(3, 1),
                Prep(1, 3), Load(2, 4), Call(3, 2),
                Prep(3, 3), Move(1, 4), Call(3, 2),
                Call(6, 1, 6),
            ]);

        var calls = ScriptCalls.Read(function);

        Assert.Equal(
            [
                new NamedCall("SeqCallCalendar", CallArgument.None),
                new NamedCall("SeqCallEvent", CallArgument.Text, Text: "e99_001_001"),
                new NamedCall("BitOn", CallArgument.Other),
            ],
            calls.Named);
        Assert.Equal(1, calls.Unnamed);
    }

    private static SquirrelFunction Setter(string name, int flag) =>
        new(name, ["BitOn"], [Prep(0, 3), LoadInt(flag, 4), Call(3, 2)]);

    [Fact]
    public void TallyCountsALibraryFunctionOnceAndSortsScriptsByKind()
    {
        var library = new SquirrelFunction("helper", ["BitGet"], [Prep(0, 3), Move(1, 4), Call(3, 2)]);
        var scripts = new List<(string, IReadOnlyList<SquirrelFunction>)>
        {
            ("COMMON/field/source/script/npc/npc_a.cnut", [Setter("talk01", 0x10), library]),
            ("COMMON/field/source/script/npc/npc_b.cnut", [Setter("talk01", 0x11), library]),
            ("COMMON/scheduler/script/s.cnut", [Setter("day_01_asa", 0x10)]),
        };

        var report = ScriptInventory.Tally(scripts, [], new Dictionary<int, string> { [0x10] = "SNR_PROGRESS_X" });

        Assert.Equal(4, report.Functions);
        Assert.Equal(5, report.FunctionCopies);
        var bitOn = Assert.Single(report.Calls, c => c.Name == "BitOn");
        Assert.Equal((3, 3, false), (bitOn.Calls, bitOn.Numbers, bitOn.Defined));
        Assert.Equal(new HashSet<int> { 0x10, 0x11 }, report.Flags["BitOn"]);
        Assert.Equal(1, report.VariableFlagFunctions["helper"]);
        // The library copy counts once as a call, but both scripts call it.
        var bitGet = Assert.Single(report.Calls, c => c.Name == "BitGet");
        Assert.Equal((1, 2), (bitGet.Calls, bitGet.Scripts));
        var npc = Assert.Single(report.Kinds, k => k.Kind == "field/npc");
        Assert.Equal(new KindRow("field/npc", 2, 3, 2, 0), npc);
        Assert.Equal(2, Assert.Single(report.Callers, c => c.Name == "BitOn").ByKind["field/npc"]);
    }

    [Theory]
    [InlineData("COMMON/field/source/script/collision/f_0001_001.cnut", "field/collision")]
    [InlineData("COMMON/scheduler/script/schedule_01_06.cnut", "scheduler/script")]
    [InlineData("EN/ui/script/ui_la.cnut", "ui/script")]
    [InlineData("COMMON/shop/shop_script.cnut", "shop")]
    public void KindIsTheFieldFolderOrTheArchiveFolder(string path, string kind) =>
        Assert.Equal(kind, ScriptInventory.Kind(path));

    [Fact]
    public void FlagNamesAreReadFromNameEqualsNumberLines()
    {
        var names = ScriptInventory.ParseFlagNames(["A_FLAG = 0,\r", "SNR_PROGRESS_E01_START = 17,", "junk", "B = x,"]);

        Assert.Equal(new Dictionary<int, string> { [0] = "A_FLAG", [17] = "SNR_PROGRESS_E01_START" }, names);
    }

    [Theory]
    [InlineData("SNR_PROGRESS_E01_START", "SNR_PROGRESS")]
    [InlineData("DNG_0150_001", "DNG")]
    [InlineData("SYS_FLAG_DASH", "SYS_FLAG")]
    public void AFlagPrefixIsUpToTwoWordsBeforeANumber(string name, string prefix) =>
        Assert.Equal(prefix, InventoryWriter.Prefix(name));

    [Fact]
    public void TheReportNamesStoryFlagsNoConstantSetterSets()
    {
        var names = new Dictionary<int, string> { [0x20] = "SNR_PROGRESS_A", [0x21] = "SNR_PROGRESS_B", [0x30] = "FLD_X" };
        var report = ScriptInventory.Tally([("COMMON/a/b.cnut", [Setter("f", 0x20)])], [], names);

        var markdown = InventoryWriter.Markdown(report);

        Assert.Contains("`SNR_PROGRESS` flags named: 2 (0x20 to 0x21); set by a constant `BitOn`: 1; not: 0x21.", markdown);
    }

    [Fact]
    public void InventoryListsEveryFormatWithItsReaderAndWhyFilesFailed()
    {
        var root = Directory.CreateTempSubdirectory("inventory-test-").FullName;
        try
        {
            File.WriteAllBytes(Path.Combine(root, "a.cnut"), [1, 2, 3, 4]);
            File.WriteAllBytes(Path.Combine(root, "b.hittbl"), "COLLIS_TABLE\0\0\0\0\0\0\0\0"u8.ToArray());
            File.WriteAllBytes(Path.Combine(root, "c.ecs"), [0]);
            var output = new StringWriter();

            var code = StoryFlagsCommand.Run(["--inventory", root], output, TextWriter.Null);

            Assert.Equal(0, code);
            var text = output.ToString();
            Assert.Contains("| `.cnut` | 1 | `SquirrelScript` | 0 | 1 not compiled Squirrel (starts 01020304) |", text);
            Assert.Contains("| `.hittbl` | 1 | `FieldExits.ParseTable` | 0 | 1 another table (\"COLLIS_TABLE\") |", text);
            Assert.Contains("| `.ecs` | 1 | none |  |  |", text);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void InventoryWithOutWritesTheReportAndTheCallTable()
    {
        var root = Directory.CreateTempSubdirectory("inventory-test-").FullName;
        try
        {
            var scripts = Directory.CreateDirectory(Path.Combine(root, "in")).FullName;
            File.WriteAllBytes(Path.Combine(scripts, "d.evt"), "NOPE"u8.ToArray());
            File.WriteAllBytes(Path.Combine(scripts, "e.cnut"), [0xfa, 0xfa, (byte)'R', (byte)'I', (byte)'Q', (byte)'S', 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0]);
            var outDir = Path.Combine(root, "out");

            var code = StoryFlagsCommand.Run(["--inventory", scripts, "--out", outDir], TextWriter.Null, TextWriter.Null);

            Assert.Equal(0, code);
            var report = File.ReadAllText(Path.Combine(outDir, "script-inventory.md"));
            Assert.Contains("| `.evt` | 1 | `EvtTimeline` | 0 | 1 not an EVT |", report);
            Assert.Contains("| `.cnut` | 1 | `SquirrelScript` | 0 | 1 Squirrel header of another build |", report);
            Assert.StartsWith("name\tcalls\t", File.ReadAllText(Path.Combine(outDir, "script-calls.tsv")), StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }
}
