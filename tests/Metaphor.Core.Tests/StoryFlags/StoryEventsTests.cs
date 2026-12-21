using System.Text;
using Metaphor.Features.Field;
using Metaphor.StoryFlags;

namespace Metaphor.Core.Tests.StoryFlags;

/// <summary>Story events (#1870): flags followed through registers and one hop into helpers, unknown setters at their
/// call sites, and each block's trigger and place from the trigger tables. Made-up functions, flags and names only,
/// never the game's scripts.</summary>
[Trait("Category", "Unit")]
public sealed class StoryEventsTests
{
    // A Squirrel assembler whose calls use registers as the compiler does: PREPCALLK loads the closure into `Closure`
    // and `this` into the next register, the arguments follow, and CALL names the closure, the base and the count.
    private sealed class Asm
    {
        public const byte Closure = 10;
        private readonly List<object?> constants = [];
        private readonly List<SquirrelInstruction> code = [];

        public int Count => code.Count;

        public Asm Op(byte op, int arg1 = 0, byte arg0 = 0, byte arg2 = 0, byte arg3 = 0)
        {
            code.Add(new(arg1, op, arg0, arg2, arg3));
            return this;
        }

        public Asm Int(byte register, int value) => Op(ScriptSteps.LoadInt, value, register);

        public Asm Move(byte to, byte from) => Op(RegisterValues.Move, from, to);

        // name(arguments...), each argument copied from a register; the result to `result`.
        public Asm Call(string name, byte result = 0xff, params byte[] arguments)
        {
            Op(ScriptSteps.PrepCallK, Constant(name), Closure, 0, Closure + 1);
            for (var i = 0; i < arguments.Length; i++)
            {
                Move((byte)(Closure + 2 + i), arguments[i]);
            }
            return Op(ScriptSteps.Call, Closure, result, Closure + 1, (byte)(arguments.Length + 1));
        }

        // name(map, position) with both loaded as integer constants, as an entry script loads a map (#2377).
        public Asm Load(string name, int map, int position) =>
            Op(ScriptSteps.PrepCallK, Constant(name), Closure, 0, Closure + 1).Int(Closure + 2, map).Int(Closure + 3, position)
                .Op(ScriptSteps.Call, Closure, 0xff, Closure + 1, 3);

        // name(text, number), as a gimmick registers the battle its enemies start: Register("e_2", 0) (#2397).
        public Asm Register(string name, string text, int number) =>
            Op(ScriptSteps.PrepCallK, Constant(name), Closure, 0, Closure + 1).Op(ScriptSteps.Load, Constant(text), Closure + 2)
                .Int(Closure + 3, number).Op(ScriptSteps.Call, Closure, 0xff, Closure + 1, 3);

        public Asm IfFalseSkip(byte register, int skip) => Op(ScriptSteps.Jz, skip, register);

        public Asm Jump(int skip) => Op(ScriptSteps.Jmp, skip);

        public SquirrelFunction Build(string name, int parameters = 1) => new(name, constants, code, parameters);

        private int Constant(object value)
        {
            var at = constants.IndexOf(value);
            if (at < 0)
            {
                constants.Add(value);
                at = constants.Count - 1;
            }
            return at;
        }
    }

    private static (IReadOnlyList<ScriptStep> Steps, List<UnknownFlag> Unknowns) Read(SquirrelFunction function,
        IReadOnlyDictionary<string, FlagHelper>? helpers = null)
    {
        var unknowns = new List<UnknownFlag>();
        var unresolved = 0;
        var steps = ScriptSteps.Read(function, helpers, unknowns, ref unresolved);
        Assert.Equal(unknowns.Count, unresolved);
        return (steps, unknowns);
    }

    [Fact]
    public void AFlagCopiedThroughRegistersIsNamed()
    {
        var f = new Asm().Int(3, 0x1234).Move(4, 3).Call("BitOn", 0xff, 4).Build("f");

        var (steps, unknowns) = Read(f);

        Assert.Equal([new ScriptStep(2, StepKind.Set, 0x1234)], steps);
        Assert.Empty(unknowns);
    }

    [Fact]
    public void AFlagEitherOfTwoBranchesLoadsIsBoth()
    {
        // if (r1) r3 = 0x10 else r3 = 0x20; BitOff(r3)
        var f = new Asm().IfFalseSkip(1, 2).Int(3, 0x10).Jump(1).Int(3, 0x20).Call("BitOff", 0xff, 3).Build("f");

        var (steps, _) = Read(f);

        Assert.Equal([0x10, 0x20], steps.Where(s => s.Kind == StepKind.Clear).Select(s => s.Flag).Order());
    }

    [Fact]
    public void ARegisterACallMayOverwriteIsUnknown()
    {
        // r12 holds a flag, but a call based at r11 may overwrite every register from 11 up.
        var f = new Asm().Int(12, 0x10).Call("Other").Op(RegisterValues.Move, 12, 3).Call("BitOn", 0xff, 3).Build("f");

        var (steps, unknowns) = Read(f);

        Assert.DoesNotContain(steps, s => s.Kind == StepKind.Set);
        Assert.Equal([new UnknownFlag("BitOn", 4)], unknowns);
    }

    [Fact]
    public void NothingIsKnownInATrapsHandler()
    {
        // try { r3 = 0x10 } catch { BitOn(r3) }: the handler may run before or after the load.
        var f = new Asm().Op(RegisterValues.PushTrap, 2).Int(3, 0x10).Jump(3).Call("BitOn", 0xff, 3).Build("f");

        var values = RegisterValues.Of(f);

        Assert.True(values.At(2, 3).IsConstant);
        Assert.False(values.At(3, 3).IsConstant);
    }

    [Fact]
    public void AValueFromAnyOtherInstructionIsUnknown()
    {
        var f = new Asm().Int(3, 0x10).Op(0x11, 0, 3, 3, 4).Call("BitOn", 0xff, 3).Build("f");

        var (_, unknowns) = Read(f);

        Assert.Equal([new UnknownFlag("BitOn", 2)], unknowns);
    }

    [Fact]
    public void AHelpersParameterFlagIsNamedByItsCallers()
    {
        // function Done(flag) { BitOn(flag) }, called as Done(0x55) and Done(r5).
        var helper = new Asm().Call("BitOn", 0xff, 1).Build("Done", parameters: 2);
        var caller = new Asm().Int(3, 0x55).Call("Done", 0xff, 3).Call("Done", 0xff, 5).Build("c");
        var helpers = FlagHelpers.Of([helper, caller]);

        var (own, ownUnknowns) = Read(helper, helpers);
        var (steps, unknowns) = Read(caller, helpers);

        Assert.Empty(own);
        Assert.Equal([new UnknownFlag("BitOn", 0, Parameter: 1)], ownUnknowns);
        Assert.Equal([new ScriptStep(1, StepKind.Set, 0x55)], steps);
        Assert.Equal([new UnknownFlag("BitOn", 4, Via: "Done")], unknowns);
    }

    [Fact]
    public void AHelpersFixedSetsHappenAtEachCall()
    {
        // function Mark() { BitOn(0x66); if (r1) BitOn(0x67) }: only 0x66 is set on every call.
        var helper = new Asm().Int(3, 0x66).Call("BitOn", 0xff, 3).IfFalseSkip(1, 4).Int(3, 0x67).Call("BitOn", 0xff, 3)
            .Build("Mark");
        var caller = new Asm().Call("Mark").Build("c");

        var (steps, _) = Read(caller, FlagHelpers.Of([helper]));

        Assert.Equal([new ScriptStep(0, StepKind.Set, 0x66)], steps);
    }

    [Fact]
    public void AReturnedHelperTestTakesItsPolarityFromTheCaller()
    {
        // function IsDone(flag) { return BitGet(flag) }; if (!IsDone(0x77)) { BitOn(0x78) }
        var helper = new Asm().Call("BitGet", 2, 1).Op(ScriptSteps.Return, 2, 1).Build("IsDone", parameters: 2);
        var caller = new Asm().Int(3, 0x77).Call("IsDone", 4, 3).Op(ScriptSteps.Not, 4, 5).IfFalseSkip(5, 4)
            .Int(3, 0x78).Call("BitOn", 0xff, 3);
        var function = caller.Build("c");
        var helpers = FlagHelpers.Of([helper]);
        var unresolved = 0;

        var nodes = StoryNodes.Build("s.cnut", "c", ScriptSteps.Read(function, helpers, null, ref unresolved), null);

        Assert.True(helpers["IsDone"].ByParameter is [{ Returned: true }]);
        Assert.Equal([0x77], Assert.Single(nodes).NeedsOff);
    }

    [Fact]
    public void AHelperWithNoCallerInItsScriptIsAnUnknownSetter()
    {
        var helper = new Asm().Call("BitOn", 0xff, 1).Build("Done", parameters: 2);
        var unknowns = new List<UnknownSetter>();
        var unresolved = 0;

        ScriptFolder.FromScript("s.cnut", [helper], null, ref unresolved, unknowns);

        Assert.Equal(1, unresolved);
        var unknown = Assert.Single(unknowns);
        Assert.Equal(("s.cnut", "Done", new UnknownFlag("BitOn", 0, Parameter: 1)), (unknown.Script, unknown.Function, unknown.Call));
    }

    [Fact]
    public void AHelperCallWithNoCallInReachIsAnUnknownSetter()
    {
        // Done(flag) loaded, but the CALL after it calls another closure.
        var helper = new Asm().Call("BitOn", 0xff, 1).Build("Done", parameters: 2);
        var caller = new Asm().Op(ScriptSteps.PrepCallK, 0, Asm.Closure, 0, Asm.Closure + 1)
            .Op(ScriptSteps.Call, 20, 0xff, 21, 1).Build("c");
        var function = new SquirrelFunction("c", ["Done"], caller.Code);

        var (_, unknowns) = Read(function, FlagHelpers.Of([helper]));

        Assert.Equal([new UnknownFlag("BitOn", 0, Via: "Done")], unknowns);
    }

    [Fact]
    public void ATestOfOneOfSeveralFlagsGuardsNothing()
    {
        // if (BitGet(r1 ? 0x10 : 0x20)) BitOn(0x30)
        var f = new Asm().IfFalseSkip(1, 2).Int(3, 0x10).Jump(1).Int(3, 0x20).Call("BitGet", 4, 3).IfFalseSkip(4, 4)
            .Int(3, 0x30).Call("BitOn", 0xff, 3).Build("f");
        var unresolved = 0;

        var node = Assert.Single(StoryNodes.Build("s.cnut", "f", ScriptSteps.Read(f, ref unresolved), null));

        Assert.Empty(node.Needs);
        Assert.Equal([0x30], node.Sets);
    }

    [Fact]
    public void MoreConstantsThanKeptAreUnknown()
    {
        // r3 = 0x0f, then a chain of branches, each maybe loading another constant into r3.
        var asm = new Asm().Int(3, 0x0f);
        for (var i = 0; i < RegisterValues.MaxConstants; i++)
        {
            asm.IfFalseSkip(1, 2).Int(3, 0x10 + i).Jump(0);
        }
        var f = asm.Int(4, 0).Build("f");
        var values = RegisterValues.Of(f);

        Assert.Equal([0x0f, 0x10], values.At(4, 3).Constants.ToArray());
        Assert.False(values.At(f.Code.Count - 1, 3).IsConstant);
    }

    [Fact]
    public void ALoopReachesAFixedPoint()
    {
        // r3 = 0x10; loop: BitOn(r3); r3 = 0x11; if (r1) goto loop
        var f = new Asm().Int(3, 0x10).Call("BitOn", 0xff, 3).Int(3, 0x11).IfFalseSkip(1, 1).Jump(-6).Build("f");

        var (steps, _) = Read(f);

        Assert.Equal([0x10, 0x11], steps.Where(s => s.Kind == StepKind.Set).Select(s => s.Flag).Order());
    }

    [Fact]
    public void DmoveCopiesInOrderAndLoadNullsForgets()
    {
        // r3 = 0x10; r5 = 0x20; DMOVE r4 = r3, r6 = r4; LOADNULLS r5..r5
        var f = new Asm().Int(3, 0x10).Int(5, 0x20).Op(RegisterValues.DMove, 3, 4, 6, 4).Op(RegisterValues.LoadNulls, 1, 5)
            .Int(7, 0).Build("f");
        var values = RegisterValues.Of(f);

        Assert.Equal([0x10], values.At(3, 6).Constants.ToArray());
        Assert.False(values.At(4, 5).IsConstant);
    }

    [Fact]
    public void ACallForgetsEveryRegisterInAFunctionThatMakesAClosure()
    {
        var f = new Asm().Int(3, 0x10).Op(RegisterValues.Closure, 0, 9).Call("Other").Int(7, 0).Build("f");

        Assert.False(RegisterValues.Of(f).At(f.Code.Count - 1, 3).IsConstant);
    }

    [Fact]
    public void ANestedCallInTheArgumentsStillPairs()
    {
        // BitOn(Foo()): the flag is a call's result, so unknown, but the call is found and counted.
        var asm = new Asm();
        asm.Op(ScriptSteps.PrepCallK, 1, Asm.Closure, 0, Asm.Closure + 1)
            .Op(ScriptSteps.PrepCallK, 2, 20, 0, 21).Op(ScriptSteps.Call, 20, Asm.Closure + 2, 21, 1)
            .Op(ScriptSteps.Call, Asm.Closure, 0xff, Asm.Closure + 1, 2);
        var f = new SquirrelFunction("f", ["x", "BitOn", "Foo"], asm.Build("f").Code);

        var (_, unknowns) = Read(f);

        Assert.Equal([new UnknownFlag("BitOn", 0)], unknowns);
        Assert.Equal(3, ScriptSteps.Paired(f.Code, 0));
    }

    [Fact]
    public void AChoiceAfterTheEffectIsNotBeforeIt()
    {
        var f = new Asm().Int(3, 0x10).Call("BitOn", 0xff, 3).Call("MsgGetSelectedID").Build("f");
        var unresolved = 0;

        Assert.False(Assert.Single(StoryNodes.Build("s.cnut", "f", ScriptSteps.Read(f, ref unresolved), null)).AfterChoice);
    }

    [Fact]
    public void TheCalendarAndAChoiceAreMarked()
    {
        var f = new Asm().Call("MsgGetSelectedID").Int(3, 0x10).Call("BitOn", 0xff, 3).Call("SeqCallCalendar").Build("f");
        var unresolved = 0;

        var node = Assert.Single(StoryNodes.Build("s.cnut", "f", ScriptSteps.Read(f, ref unresolved), null));

        Assert.True(node.Calendar);
        Assert.True(node.AfterChoice);
        Assert.Equal([0x10], node.Sets);
    }

    [Fact]
    public void TheNpcTableNamesEachScriptsTalks()
    {
        // The second record's third name is another NPC's, as a shared script's record has it; a lone name between
        // records starts none.
        var bytes = Table("NPCTBL",
            ["npc_0001_001_A_01_01", "npc_0001_001_A_01", "npc_0001_001_A_01", "talk01", "talk02"],
            ["npc_0001_001_A_01_02"],
            ["npc_0001_001_C_01_01", "npc_SHARED", "npc_0001_001_D_03", "talk02"],
            ["npc_0001_001_A_01_02", "npc_0001_001_A_01", "npc_0001_001_A_01", "talk01"]);

        var talks = NpcTable.Parse(bytes)!;

        Assert.Equal(["npc_0001_001_A_01:talk01", "npc_0001_001_A_01:talk02", "npc_SHARED:talk02"],
            talks.Select(t => $"{t.Script}:{t.Function}"));
        Assert.Equal(["npc_0001_001_A_01_01", "npc_0001_001_A_01_02"], talks[0].Npcs);
        Assert.Null(NpcTable.Parse(Table("DORTBL", ["a", "b", "c", "talk01"])));
    }

    [Theory]
    [InlineData("COMMON/field/source/script/collision/f_0150_004.cnut", "c001", "walk-in", "volume", "c001")]
    [InlineData("COMMON/field/source/script/collision/f_0150_004.cnut", "c002", "interact", "volume", "c002")]
    [InlineData("COMMON/field/source/script/collision/f_0150_004.cnut", "helper", "call", null, null)]
    [InlineData("COMMON/field/source/script/door/door_0150_004.cnut", "KING01_INN02", "interact", "door", "KING01_INN02")]
    [InlineData("COMMON/field/source/script/npc/npc_0150_004_A_01.cnut", "talk01", "talk", "npc", "npc_0150_004_A_01")]
    [InlineData("COMMON/field/source/script/npc/npc_0150_004_A_01.cnut", "talk09", "call", null, null)]
    [InlineData("COMMON/field/source/script/init/fini_0150_004.cnut", "init", "entry", null, null)]
    [InlineData("COMMON/scheduler/script/schedule_01_06.cnut", "day_02_asa", "calendar", null, null)]
    [InlineData("COMMON/field/source/script/gimmick/gimmick_0150_004.cnut", "setup", "gimmick", null, null)]
    [InlineData("COMMON/field/source/script/gimmick/gimmick_0150_004.cnut", "s_1", "gimmick", "gimmick", "s_1")]
    [InlineData("COMMON/field/source/script/gimmick/gimmick_0150_005.cnut", "s_1", "gimmick", null, null)]
    [InlineData("EN/ui/script/ui_la.cnut", "f", "menu", null, null)]
    public void ATablesRowGivesTheTriggerAndPlace(string script, string function, string trigger, string? kind, string? key)
    {
        var tables = new TriggerTables();
        tables.Hits["f_0150_004"] = new Dictionary<string, HitRow>
        {
            ["collision_001"] = new("c001", null, null, 1),
            ["collision_002"] = new("c002", null, null, 2),
        };
        tables.Doors["f_0150_004"] = new HashSet<string> { "KING01_INN02" };
        tables.Gimmicks["f_0150_004"] = new HashSet<string> { "s_1", "gate_1" };
        tables.Talks["npc_0150_004_A_01"] = [("f_0150_004", new NpcTalk("npc_0150_004_A_01", "talk01", ["npc_0150_004_A_01_01"]))];
        var node = new StoryNode(script, function, [], [], [0x10], [], [], StoryGraph.When(script, function));

        var e = StoryEvents.For(node, tables);

        Assert.Equal(trigger, e.Trigger);
        Assert.Equal(kind, e.Place?.Kind);
        Assert.Equal(key, e.Place?.Key);
    }

    [Fact]
    public void ATalkKeepsEveryFieldWhoseTableNamesItsScript()
    {
        var tables = new TriggerTables();
        tables.Talks["npc_BARRACK"] =
        [
            ("f_0002_001", new NpcTalk("npc_BARRACK", "talk01", ["npc_0002_001_CLIFF_10_01"])),
            ("f_0011_007", new NpcTalk("npc_BARRACK", "talk01", ["npc_0011_007_BARRACK_01"])),
            ("f_0011_007", new NpcTalk("npc_BARRACK", "talk01", ["npc_0011_007_BARRACK_02"])),
            ("f_0002_001", new NpcTalk("npc_BARRACK", "talk02", ["npc_0002_001_OTHER"])),
        ];
        var node = new StoryNode("COMMON/field/source/script/npc/npc_BARRACK.cnut", "talk01", [], [], [0x10], [], [], null);

        var e = StoryEvents.For(node, tables);

        Assert.Equal("f_0002_001", e.Place?.Field);
        var also = Assert.Single(e.Place!.Also);
        Assert.Equal("f_0011_007", also.Field);
        Assert.Equal(["npc_0011_007_BARRACK_01"], also.Names);
        Assert.Equal(["f_0002_001", "f_0011_007"], e.Place.All().Select(p => p.Field));
    }

    [Fact]
    public void TheTablesTakeEachFieldsGimmickRecordNames()
    {
        var folder = Directory.CreateTempSubdirectory("metaphor-gmk-");
        try
        {
            var layout = Directory.CreateDirectory(Path.Combine(folder.FullName, "layout", "gimmick"));
            var bytes = new byte[0x10 + (2 * 0xa0)];
            Encoding.ASCII.GetBytes("GMK\0").CopyTo(bytes, 0);
            bytes[0xc] = 2;
            Encoding.ASCII.GetBytes("s_1").CopyTo(bytes, 0x10 + 4);
            Encoding.ASCII.GetBytes("gate_1").CopyTo(bytes, 0xb0 + 4);
            File.WriteAllBytes(Path.Combine(layout.FullName, "f_0150_004.gmk"), bytes);
            File.WriteAllBytes(Path.Combine(layout.FullName, "f_0150_005.gmk"), [1, 2, 3]);
            // An older copy, which sorts after the current one, is never read.
            var old = Directory.CreateDirectory(Path.Combine(folder.FullName, "layout_old", "gimmick"));
            Encoding.ASCII.GetBytes("old_1\0").CopyTo(bytes, 0x10 + 4);
            File.WriteAllBytes(Path.Combine(old.FullName, "f_0150_004.gmk"), bytes);

            var tables = EventFolder.Tables(folder.FullName, out var counts);

            Assert.Equal(["gate_1", "s_1"], tables.Gimmicks["f_0150_004"].Order(StringComparer.Ordinal));
            Assert.False(tables.Gimmicks.ContainsKey("f_0150_005"));
            Assert.Equal(1, counts[".gmk"]);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Fact]
    public void EventsOfAnUnlinkedFunctionSharedByScriptsAreOneAndUnknownsAreCounted()
    {
        var shared = new Asm().Int(3, 0x10).Call("BitOn", 0xff, 3).Call("BitOn", 0xff, 5).Build("lib");
        var hit = new Asm().Int(3, 0x20).Call("BitOn", 0xff, 3).Build("c001");
        var tables = new TriggerTables();
        tables.Hits["f_0001_001"] = new Dictionary<string, HitRow> { ["collision_001"] = new("c001", null, null, 2) };

        var result = EventFolder.Build(
            [("x/field/source/script/collision/f_0001_001.cnut", new[] { shared, hit }),
                ("x/field/source/script/collision/f_0001_002.cnut", new[] { shared }), ("x/bad.cnut", null)], tables);

        Assert.Equal(1, result.Unreadable);
        Assert.Equal(["call:*:lib", "interact:x/field/source/script/collision/f_0001_001.cnut:c001"],
            result.Events.Select(e => $"{e.Trigger}:{e.Node.Id}").Order(StringComparer.Ordinal));
        Assert.Equal(2, Assert.Single(result.Unknowns).Scripts);
        Assert.Contains("events 2 (call 1, interact 1); unknown setters 1 distinct, 2 call sites", EventWriter.Summary(result),
            StringComparison.Ordinal);
    }

    [Fact]
    public void AnNpcHelperItsTalkCallsIsPlacedOnThatTalkAfterIt()
    {
        // function counted() { if (r1) BitOn(0x20) }, which talk01 calls (#2397: npc_D07_02_01_2's talk01 calls
        // DNG_G_D7_NPC_TALKEDEVENT, which sets the next dungeon flag once four talks are done).
        var helper = new Asm().IfFalseSkip(1, 4).Int(3, 0x20).Call("BitOn", 0xff, 3).Build("counted");
        var talk = new Asm().Int(3, 0x10).Call("BitOn", 0xff, 3).Call("counted").Build("talk01");
        var tables = new TriggerTables();
        tables.Talks["npc_X_01_2"] = [("f_0150_004", new NpcTalk("npc_X_01_2", "talk01", ["npc_000"]))];

        var result = EventFolder.Build([("x/field/source/script/npc/npc_X_01_2.cnut", new[] { helper, talk })], tables);

        var placed = Assert.Single(result.Events, e => e.Node.Function == "counted" && e.Place?.Kind is not null);
        Assert.Equal(("talk", "npc_X_01_2", "npc_000"), (placed.Trigger, placed.Place!.Key, placed.Place.Names![0]));
        Assert.Equal(["talk01"], placed.Place.CalledBy);
        Assert.Null(Assert.Single(result.Events, e => e.Node.Function == "talk01").Place!.CalledBy);
        using var json = System.Text.Json.JsonDocument.Parse(EventWriter.Json(result, new Dictionary<int, string>()));
        var written = json.RootElement.GetProperty("events").EnumerateArray()
            .Single(e => e.TryGetProperty("calledBy", out var by) && by.ValueKind == System.Text.Json.JsonValueKind.Array);
        Assert.Equal("talk01", written.GetProperty("calledBy")[0].GetString());
    }

    [Fact]
    public void AFunctionThatRegistersABattleNamesIt()
    {
        // s_3() { BitOn(0x10); FldEntryEnemyCheckScript_Register("e_2", 0) }, as map 189's lever does (#2397).
        var lever = new Asm().Int(3, 0x10).Call("BitOn", 0xff, 3).Register(EventFolder.RegisterBattle, "e_2", 0).Build("s_3");
        var tables = new TriggerTables();
        tables.Gimmicks["f_0150_004"] = new HashSet<string> { "s_3" };

        var result = EventFolder.Build([("x/field/source/script/gimmick/gimmick_0150_004.cnut", new[] { lever })], tables);

        Assert.Equal(["e_2"], Assert.Single(result.Events).Registers);
        using var json = System.Text.Json.JsonDocument.Parse(EventWriter.Json(result, new Dictionary<int, string>()));
        Assert.Equal("e_2", json.RootElement.GetProperty("events")[0].GetProperty("registers")[0].GetString());
    }

    [Fact]
    public void AGimmickHelperOnlyItsRecordsCallIsPlacedOnThem()
    {
        // function check() { if (r1) BitOn(0x10) }, called by the gimmick records s_2 and s_1 and by setup, which is no
        // record (#2397: gimmick_0155_005's suimencheck, which its levers s_1 to s_6 call).
        var helper = new Asm().IfFalseSkip(1, 4).Int(3, 0x10).Call("BitOn", 0xff, 3).Build("check");
        var two = new Asm().Call("check").Build("s_2");
        var one = new Asm().Call("check").Build("s_1");
        var setup = new Asm().Call("check").Build("setup");
        var tables = new TriggerTables();
        tables.Gimmicks["f_0150_004"] = new HashSet<string> { "s_1", "s_2" };

        var result = EventFolder.Build(
            [("x/field/source/script/gimmick/gimmick_0150_004.cnut", new[] { helper, two, one, setup }),
                ("x/field/source/script/obj/obj_0150_004.cnut", new[] { helper, one })], tables);

        var placed = Assert.Single(result.Events, e => e.Node.Function == "check" && e.Place?.Kind is not null);
        Assert.Equal(("gimmick", "s_1"), (placed.Trigger, placed.Place!.Key));
        Assert.Equal(["s_1", "s_2"], placed.Place.Names);
        Assert.Equal(["s_1", "s_2"], placed.Place.CalledBy!.Order(StringComparer.Ordinal));
        // An object script's helper stays a call no table links.
        Assert.Contains(result.Events, e => e.Node.Function == "check" && e.Place?.Kind is null);
    }

    [Fact]
    public void TheEventsJsonNamesOnlyTheFlagsItUses()
    {
        var tables = new TriggerTables();
        var result = EventFolder.Build([("a.cnut", new[] { new Asm().Int(3, 0x10).Call("BitOn", 0xff, 3).Build("f") })], tables);

        var json = EventWriter.Json(result, new Dictionary<int, string> { [0x10] = "USED", [0x11] = "UNUSED" });

        Assert.Contains("\"0x10\": \"USED\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("UNUSED", json, StringComparison.Ordinal);
    }

    [Fact]
    public void TheEventsJsonListsTheMapsABlockLoads()
    {
        // BitOn(0x10); DNG_G_callfield_areachange_eventend(566, 0): map 568's entry moves the player on (#2377).
        var f = new Asm().Int(3, 0x10).Call("BitOn", 0xff, 3).Load("DNG_G_callfield_areachange_eventend", 566, 0).Build("f");
        var result = EventFolder.Build([("a.cnut", new[] { f })], new TriggerTables());

        using var doc = System.Text.Json.JsonDocument.Parse(EventWriter.Json(result, new Dictionary<int, string>()));

        var load = Assert.Single(Assert.Single(doc.RootElement.GetProperty("events").EnumerateArray()).GetProperty("loads")
            .EnumerateArray());
        Assert.Equal((566, 0), (load.GetProperty("map").GetInt32(), load.GetProperty("position").GetInt32()));
    }

    [Fact]
    public void TheEventsJsonKeepsTheBranchEachEffectIsOn()
    {
        // if (x) { BitOn(0x10); } else { SeqCallCalendar(); } (#2326)
        var f = new Asm().IfFalseSkip(9, 5).Int(3, 0x10).Call("BitOn", 0xff, 3).Jump(2).Call("SeqCallCalendar").Build("f");
        var branched = EventFolder.Build([("a.cnut", new[] { f })], new TriggerTables());
        var plain = EventFolder.Build([("a.cnut", new[] { new Asm().Int(3, 0x10).Call("BitOn", 0xff, 3).Build("f") })],
            new TriggerTables());

        var json = EventWriter.Json(branched, new Dictionary<int, string>());

        using var doc = System.Text.Json.JsonDocument.Parse(json);
        var e = Assert.Single(doc.RootElement.GetProperty("events").EnumerateArray());
        Assert.True(e.GetProperty("calendar").GetBoolean());
        var branches = e.GetProperty("branches").EnumerateArray().ToList();
        Assert.Equal(2, branches.Count);
        Assert.Equal("0x10", Assert.Single(branches[0].GetProperty("sets").EnumerateArray()).GetString());
        Assert.False(branches[0].GetProperty("calendar").GetBoolean());
        Assert.True(branches[1].GetProperty("calendar").GetBoolean());
        Assert.Contains("\"branches\": []", EventWriter.Json(plain, new Dictionary<int, string>()), StringComparison.Ordinal);
    }

    [Fact]
    public void ASharedEntryBlockNamesTheFieldsWhoseEntryScriptsHoldIt()
    {
        // #2349 row 73: one init in several fields' entry scripts merges to *:init, whose id names no field.
        var init = new Asm().Int(3, 0x10).Call("BitOn", 0xff, 3).Build("init");
        var result = EventFolder.Build(
            [("x/field/source/script/init/fini_0015_003.cnut", new[] { init }),
                ("x/field/source/script/init/fini_0005_001.cnut", new[] { init }),
                ("x/field/source/script/collision/f_0005_002.cnut", new[] { init })], new TriggerTables());

        var json = EventWriter.Json(result, new Dictionary<int, string>());

        using var doc = System.Text.Json.JsonDocument.Parse(json);
        var events = doc.RootElement.GetProperty("events").EnumerateArray().ToList();
        var entry = Assert.Single(events, e => e.GetProperty("trigger").GetString() == "entry");
        Assert.Equal("*:init", entry.GetProperty("id").GetString());
        Assert.Equal(System.Text.Json.JsonValueKind.Null, entry.GetProperty("field").ValueKind);
        Assert.Equal(["f_0005_001", "f_0015_003"], entry.GetProperty("entryFields").EnumerateArray().Select(f => f.GetString()));
        // The collision script's copy is its own trigger's event, of one script: no entry fields.
        var call = Assert.Single(events, e => e.GetProperty("trigger").GetString() == "call");
        Assert.Empty(call.GetProperty("entryFields").EnumerateArray());
    }

    [Fact]
    public void TheEventsCommandWritesItsFile()
    {
        var root = Directory.CreateTempSubdirectory("story-events-");
        try
        {
            var output = new StringWriter();

            var code = StoryFlagsCommand.Run(["--events", root.FullName, "--out", Path.Combine(root.FullName, "out")], output,
                TextWriter.Null);

            Assert.Equal(0, code);
            Assert.Contains("scripts 0, unreadable 0; events 0", output.ToString(), StringComparison.Ordinal);
            Assert.True(File.Exists(Path.Combine(root.FullName, "out", "story-events.json")));
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    // A table: the magic, then per record some row bytes, three 0x20-byte names and the 0x10-byte talk names.
    private static byte[] Table(string magic, params string[][] records)
    {
        var bytes = new List<byte>(Encoding.ASCII.GetBytes(magic)) { 0, 0, 0x83, 0 };
        foreach (var record in records)
        {
            bytes.AddRange([0xfd, 0x03, 0xff, 0xff, 0x2d, 0, 0, 0]);
            for (var i = 0; i < record.Length; i++)
            {
                var field = new byte[i < 3 ? 0x20 : 0x10];
                Encoding.ASCII.GetBytes(record[i]).CopyTo(field, 0);
                bytes.AddRange(field);
            }
        }
        return [.. bytes];
    }
}
