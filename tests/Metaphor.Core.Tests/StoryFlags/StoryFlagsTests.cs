using Metaphor.Features.Field;
using Metaphor.StoryFlags;

namespace Metaphor.Core.Tests.StoryFlags;

/// <summary>The story flag graph tool (#1619): script functions' flag tests, sets and scene calls become guarded nodes,
/// linked setter to needer and put in story order. Made-up functions, flags and scene ids only, never the game's
/// scripts.</summary>
[Trait("Category", "Unit")]
public sealed class StoryFlagsTests
{
    // A small Squirrel assembler: constants are collected as the code names them, registers are fixed.
    private sealed class Code
    {
        private const byte Result = 5, Loaded = 6, Compared = 7;
        private readonly List<object?> constants = [];
        private readonly List<SquirrelInstruction> code = [];

        public int Count => code.Count;

        public Code Op(byte op, int arg1 = 0, byte arg0 = 0, byte arg2 = 0, byte arg3 = 0)
        {
            code.Add(new(arg1, op, arg0, arg2, arg3));
            return this;
        }

        // BitGet(flag), result in its register; then the comparison, if any.
        public Code Get(int flag, string? compare = null)
        {
            Op(ScriptSteps.PrepCallK, Constant("BitGet"), Result).Op(ScriptSteps.LoadInt, flag, 4).Op(ScriptSteps.Call, 1, Result);
            return compare switch
            {
                "== 1" => Op(ScriptSteps.LoadInt, 1, Loaded).Op(ScriptSteps.Eq, Loaded, Compared, Result),
                "== 0" => Op(ScriptSteps.LoadInt, 0, Loaded).Op(ScriptSteps.Eq, Loaded, Compared, Result),
                "!= 1" => Op(ScriptSteps.LoadInt, 1, Loaded).Op(ScriptSteps.Ne, Loaded, Compared, Result),
                "!" => Op(ScriptSteps.Not, Result, Compared),
                _ => this,
            };
        }

        // A JZ on the comparison's register (or BitGet's own, `bare`) that skips `skip` instructions.
        public Code IfFalseSkip(int skip, bool bare = false) => Op(ScriptSteps.Jz, skip, bare ? Result : Compared);

        public Code Jump(int skip) => Op(ScriptSteps.Jmp, skip);

        public Code Return() => Op(ScriptSteps.Return);

        public Code On(int flag) => Call("BitOn", flag);

        public Code Off(int flag) => Call("BitOff", flag);

        public Code Calendar() => Op(ScriptSteps.PrepCallK, Constant("SeqCallCalendar"), 1).Op(ScriptSteps.Call, 1, 1);

        public Code Scene(string id) =>
            Op(ScriptSteps.PrepCallK, Constant("SeqCallEvent"), 1).Op(ScriptSteps.Load, Constant(id), 2).Op(ScriptSteps.Call, 1, 1);

        // A map load with two constants, as map 568's entry script calls DNG_G_callfield_areachange_eventend (#2377).
        public Code Load(int map, int position) =>
            Op(ScriptSteps.PrepCallK, Constant("DNG_G_callfield_areachange_eventend"), 1)
                .Op(ScriptSteps.LoadInt, map, 2).Op(ScriptSteps.LoadInt, position, 3).Op(ScriptSteps.Call, 1, 1);

        public SquirrelFunction Build(string name) => new(name, constants, code);

        private Code Call(string name, int flag) =>
            Op(ScriptSteps.PrepCallK, Constant(name), 1).Op(ScriptSteps.LoadInt, flag, 2).Op(ScriptSteps.Call, 1, 1);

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

    private static IReadOnlyList<ScriptStep> Steps(Code code)
    {
        var unresolved = 0;
        return ScriptSteps.Read(code.Build("f"), ref unresolved);
    }

    private static IReadOnlyList<StoryNode> Nodes(Code code, string script = "s.cnut", string name = "f") =>
        StoryNodes.Build(script, name, Steps(code), null);

    private static StoryNode Node(string id, int[]? needs = null, int[]? sets = null, string[]? scenes = null,
        string? when = null, int[]? needsOff = null) =>
        new("s.cnut", id, needs ?? [], needsOff ?? [], sets ?? [], [], scenes ?? [], when) { Id = id };

    [Theory]
    [InlineData("== 1", true)]
    [InlineData("== 0", false)]
    [InlineData("!= 1", false)]
    [InlineData("!", false)]
    public void ATestsPolarityComesFromHowItsResultIsCompared(string compare, bool on)
    {
        var test = Assert.Single(Steps(new Code().Get(0x1234, compare)), s => s.Kind == StepKind.Test);

        Assert.Equal(0x1234, test.Flag);
        Assert.Equal(on, test.On);
    }

    [Fact]
    public void AResultJumpedOnAsItIsMeansOn()
    {
        var test = Steps(new Code().Get(0x10).IfFalseSkip(0, bare: true))[0];

        Assert.True(test.On);
    }

    [Fact]
    public void AResultUsedAnyOtherWayHasNoPolarity()
    {
        var test = Steps(new Code().Get(0x10).Op(ScriptSteps.LoadInt, 2, 6).Op(ScriptSteps.Eq, 6, 7, 5))[0];

        Assert.Null(test.On);
    }

    [Fact]
    public void SetsClearsAndScenesAreSteps()
    {
        var steps = Steps(new Code().On(0x20).Off(0x21).Scene("e09_001_001"));

        Assert.Equal([StepKind.Set, StepKind.Clear, StepKind.Scene], steps.Select(s => s.Kind));
        Assert.Equal([0x20, 0x21], steps.Take(2).Select(s => s.Flag));
        Assert.Equal("e09_001_001", steps[2].Scene);
    }

    [Fact]
    public void AStringThatIsNotASceneIdIsNoScene()
    {
        Assert.Empty(Steps(new Code().Scene("made_up_name")));
    }

    [Fact]
    public void AFlagFromAVariableIsCountedNotGuessed()
    {
        var code = new Code();
        code.Op(ScriptSteps.PrepCallK, 0, 1).Op(10, 3, 2).Op(ScriptSteps.Call, 1, 1);
        var function = new SquirrelFunction("f", ["BitOn"], code.Build("f").Code);
        var unresolved = 0;

        Assert.Empty(ScriptSteps.Read(function, ref unresolved));
        Assert.Equal(1, unresolved);
    }

    [Fact]
    public void ABlockNeedsTheFlagsItsIfTests()
    {
        // if (BitGet(A) == 1 && BitGet(B) == 0) { BitOn(C); SeqCallEvent("e09_001_001"); }
        var code = new Code().Get(0xa, "== 1").Get(0xb, "== 0").IfFalseSkip(6).On(0xc).Scene("e09_001_001").Return();

        var node = Assert.Single(Nodes(code));

        Assert.Equal([0xa], node.Needs);
        Assert.Equal([0xb], node.NeedsOff);
        Assert.Equal([0xc], node.Sets);
        Assert.Equal(["e09_001_001"], node.Scenes);
        Assert.Equal("s.cnut:f", node.Id);
    }

    [Fact]
    public void AnElseBlockNeedsTheFlagTheOtherWay()
    {
        // if (BitGet(A) == 1) { BitOn(B); } else { BitOn(C); }
        var code = new Code().Get(0xa, "== 1").IfFalseSkip(4).On(0xb).Jump(3).On(0xc);

        var nodes = Nodes(code);

        Assert.Equal(2, nodes.Count);
        Assert.Equal([0xa], nodes[0].Needs);
        Assert.Equal([0xb], nodes[0].Sets);
        Assert.Equal([0xa], nodes[1].NeedsOff);
        Assert.Equal([0xc], nodes[1].Sets);
        Assert.Equal(["s.cnut:f#1:+0xb", "s.cnut:f#2:+0xc"], nodes.Select(n => n.Id));
    }

    [Fact]
    public void AnEarlyReturnGuardsWhatComesAfter()
    {
        // if (BitGet(A) == 1) return; BitOn(B);
        var code = new Code().Get(0xa, "== 1").IfFalseSkip(1).Return().On(0xb);

        Assert.Equal([0xa], Assert.Single(Nodes(code)).NeedsOff);
    }

    [Fact]
    public void AnElseOfTwoTestsNeedsNeitherFlagReversed()
    {
        // if (BitGet(A) == 1 && BitGet(B) == 1) { BitOn(C); } else { BitOn(D); }: the else runs on "not A or not B".
        var code = new Code().Get(0xa, "== 1").Get(0xb, "== 1").IfFalseSkip(4).On(0xc).Jump(3).On(0xd);

        var nodes = Nodes(code);

        Assert.Equal([0xa, 0xb], nodes[0].Needs);
        Assert.Empty(nodes[1].Needs);
        Assert.Empty(nodes[1].NeedsOff);
    }

    [Fact]
    public void ACompiledAndOfTwoComparisonsGuardsItsBlock()
    {
        // if (BitGet(A) == 1 && BitGet(B) == 0) { BitOn(C); }, as the game's compiler writes it: _OP_AND skips the second
        // test when the first is false, and _OP_MOVE copies the second's result into the register the JZ tests
        // (fini_0156_009.cnut's post_fadein_init, 0x11b6 and 0x2e20, #2326).
        var code = new Code().Get(0xa, "== 1").Op(ScriptSteps.And, 6, 7, 7).Get(0xb, "== 0").Op(RegisterValues.Move, 7, 1)
            .Op(ScriptSteps.Jz, 3, 1).On(0xc);

        var node = Assert.Single(Nodes(code));

        Assert.Equal([0xa], node.Needs);
        Assert.Equal([0xb], node.NeedsOff);
        Assert.Equal([0xc], node.Sets);
    }

    [Fact]
    public void TheElseOfANonFlagAndAFlagTestNeedsNothing()
    {
        // if (x && BitGet(A) == 0) { BitOn(B); } else { BitOn(C); }: the else runs on "not x or A", so it needs no flag
        // (gallicaTalk.cnut's tests of 0x1203, #2326). x is in register 1, moved over by the test's result.
        var code = new Code().Op(ScriptSteps.And, 6, 1, 1).Get(0xa, "== 0").Op(RegisterValues.Move, 7, 1)
            .Op(ScriptSteps.Jz, 4, 1).On(0xb).Jump(3).On(0xc);

        var nodes = Nodes(code);

        Assert.Equal([0xa], nodes.Single(n => n.Sets.Contains(0xb)).NeedsOff);
        var other = nodes.Single(n => n.Sets.Contains(0xc));
        Assert.Empty(other.Needs);
        Assert.Empty(other.NeedsOff);
    }

    [Fact]
    public void TheElseOfAFlagTestAndANonFlagNeedsNothing()
    {
        // if (BitGet(A) == 1 && x) { BitOn(B); } else { BitOn(C); }: the AND reads A's register, x is moved over it.
        var code = new Code().Get(0xa, "== 1").Op(ScriptSteps.And, 1, 7, 7).Op(RegisterValues.Move, 9, 7)
            .Op(ScriptSteps.Jz, 4, 7).On(0xb).Jump(3).On(0xc);

        var nodes = Nodes(code);

        Assert.Equal([0xa], nodes.Single(n => n.Sets.Contains(0xb)).Needs);
        var other = nodes.Single(n => n.Sets.Contains(0xc));
        Assert.Empty(other.Needs);
        Assert.Empty(other.NeedsOff);
    }

    [Fact]
    public void AConditionMovedTwiceEndsInTheLastRegister()
    {
        // if (BitGet(A) == 1 && (y && BitGet(B) == 1)) { BitOn(C); }: the inner && moves B's result twice.
        var code = new Code().Get(0xa, "== 1").Op(ScriptSteps.And, 9, 7, 7).Get(0xb, "== 1").Op(RegisterValues.Move, 7, 2)
            .Op(RegisterValues.Move, 2, 1).Op(ScriptSteps.Jz, 3, 1).On(0xc);

        Assert.Equal([0xa, 0xb], Assert.Single(Nodes(code)).Needs);
    }

    [Fact]
    public void ACalendarCallOnOnlyOneOfTwoBranchesIsOnItsBranch()
    {
        // if (x) { BitOn(A); } else { SeqCallCalendar(); }: x is no flag, so both effects are one block (#2326).
        var code = new Code().Op(ScriptSteps.Jz, 4, 9).On(0xa).Jump(2).Calendar();

        var node = Assert.Single(Nodes(code));

        Assert.True(node.Calendar);
        Assert.Equal([0xa], node.Sets);
        Assert.Equal(2, node.Branches.Count);
        Assert.Equal([0xa], node.Branches[0].Sets);
        Assert.False(node.Branches[0].Calendar);
        Assert.Empty(node.Branches[1].Sets);
        Assert.True(node.Branches[1].Calendar);
        Assert.False(node.CalendarAlways);
    }

    [Fact]
    public void AMapLoadUnderTheBlocksOwnGuardRunsWithIt()
    {
        // if (BitGet(A) == 0) { BitOn(A); load(566, 0); }: map 568's post_fadein_init (#2377).
        var code = new Code().Get(0xa, "== 0").IfFalseSkip(7).On(0xa).Load(566, 0);

        var node = Assert.Single(Nodes(code));

        Assert.Equal([0xa], node.NeedsOff);
        Assert.Equal([new MapCall(566, 0)], node.Loads);
    }

    [Fact]
    public void AMapLoadOnOneBranchOfTheBlockIsNotTakenAsEveryRuns()
    {
        // BitOn(A); if (x) { load(566, 0); }: x is no flag, so the load may not run.
        var code = new Code().On(0xa).Op(ScriptSteps.Jz, 4, 9).Load(566, 0);

        var node = Assert.Single(Nodes(code));

        Assert.Empty(node.Loads);
    }

    [Fact]
    public void ACalendarCallAfterTheBranchesRunsEveryTime()
    {
        // if (x) { BitOn(A); } SeqCallCalendar();
        var code = new Code().Op(ScriptSteps.Jz, 3, 9).On(0xa).Calendar();

        var node = Assert.Single(Nodes(code));

        Assert.True(node.Calendar);
        var branch = Assert.Single(node.Branches);
        Assert.Equal([0xa], branch.Sets);
        Assert.True(branch.Calendar);
        Assert.True(node.CalendarAlways);
    }

    [Fact]
    public void ASetNestedInsideTheCalendarsBranchRunsWithTheCall()
    {
        // if (x) { SeqCallCalendar(); if (y) { BitOn(A); } } else { BitOn(B); }
        var code = new Code().Op(ScriptSteps.Jz, 7, 9).Calendar().Op(ScriptSteps.Jz, 3, 8).On(0xa).Jump(3).On(0xb);

        var node = Assert.Single(Nodes(code));

        Assert.False(node.CalendarAlways);
        Assert.True(node.Branches.Single(b => b.Sets.Contains(0xa)).Calendar);
        Assert.False(node.Branches.Single(b => b.Sets.Contains(0xb)).Calendar);
    }

    [Fact]
    public void ACalendarCallOnBothBranchesRunsWithEachBranchsSets()
    {
        // if (x) { BitOn(A); SeqCallCalendar(); } else { BitOn(B); SeqCallCalendar(); }
        var code = new Code().Op(ScriptSteps.Jz, 6, 9).On(0xa).Calendar().Jump(5).On(0xb).Calendar();

        var node = Assert.Single(Nodes(code));

        Assert.Equal(2, node.Branches.Count);
        Assert.All(node.Branches, b => Assert.True(b.Calendar));
    }

    [Fact]
    public void EffectsUnderTheSameConditionsAreOnNoBranch()
    {
        // if (x) { BitOn(A); SeqCallCalendar(); }: a condition every effect shares is the block's own.
        var code = new Code().Op(ScriptSteps.Jz, 5, 9).On(0xa).Calendar();

        Assert.Empty(Assert.Single(Nodes(code)).Branches);
    }

    [Fact]
    public void AReturnNestedInsideABlockGuardsNothingAfterIt()
    {
        // if (BitGet(C) == 1) { if (BitGet(A) == 0) return; BitOn(X); } BitOn(Y): Y runs when C is off too.
        var code = new Code().Get(0xc, "== 1").IfFalseSkip(10).Get(0xa, "== 0").IfFalseSkip(1).Return().On(0x10).On(0x11);

        var y = Nodes(code).Single(n => n.Sets.Contains(0x11));

        Assert.Empty(y.Needs);
        Assert.Empty(y.NeedsOff);
    }

    [Fact]
    public void ATestWhoseResultTheJumpDoesNotReadGuardsNothing()
    {
        // local a = BitGet(A) == 1; if (x) BitOn(B);
        var code = new Code().Get(0xa, "== 1").Op(ScriptSteps.Jz, 3, 9).On(0xb);

        Assert.Empty(Assert.Single(Nodes(code)).Needs);
    }

    [Fact]
    public void AReturnedCallStillCounts()
    {
        // return SeqCallEvent("e09_001_001"): a tail call.
        var code = new Code().Op(ScriptSteps.PrepCallK, 0, 1).Op(ScriptSteps.Load, 1, 2).Op(ScriptSteps.TailCall, 1, 1);
        var function = new SquirrelFunction("f", ["SeqCallEvent", "e09_001_001"], code.Build("f").Code);
        var unresolved = 0;

        var steps = ScriptSteps.Read(function, ref unresolved);

        Assert.Equal([StepKind.Scene, StepKind.Return], steps.Select(s => s.Kind));
    }

    [Fact]
    public void AnAnyOfConditionGuardsNothing()
    {
        // if (BitGet(A) || BitGet(B) == 1) BitOn(C);
        var code = new Code().Get(0xa).Op(ScriptSteps.Or, 4, 5, 5).Get(0xb, "== 1").IfFalseSkip(3).On(0xc);

        var node = Assert.Single(Nodes(code));

        Assert.Empty(node.Needs);
        Assert.Empty(node.NeedsOff);
    }

    [Fact]
    public void AHitRowAddsItsFlagsToTheFunctionItNames()
    {
        var unresolved = 0;
        var table = new Dictionary<string, HitRow>
        {
            ["collision_001"] = new("c001", 0x40, 0x41),
            ["collision_002"] = new("c001", 0x40, 0x41),
            ["collision_003"] = new("c002", 0x50, null),
            ["collision_004"] = new("c002", 0x51, null),
        };

        var nodes = ScriptFolder.FromScript("f.cnut",
            [new Code().On(0x1).Build("c001"), new Code().On(0x2).Build("c002")], table, ref unresolved);

        Assert.Equal([0x40], nodes[0].Needs);
        Assert.Equal([0x41], nodes[0].NeedsOff);
        // Rows that name c002 disagree on the flag, so none is added.
        Assert.Empty(nodes[1].Needs);
    }

    [Fact]
    public void TheHitTableSitsBesideTheCollisionScript()
    {
        Assert.Equal(Path.Combine("root", "field/source/layout/collision/f_0001_001.hittbl"),
            ScriptFolder.TablePath("root", "field/source/script/collision/f_0001_001.cnut"));
        Assert.Null(ScriptFolder.TablePath("root", "field/source/script/init/fini_0001_001.cnut"));
    }

    [Fact]
    public void ABlockTwoScriptsShareIsOneNode()
    {
        var unresolved = 0;
        var shared = new Code().On(0x1).Build("lib");
        var nodes = ScriptFolder.FromScript("a.cnut", [shared], null, ref unresolved)
            .Concat(ScriptFolder.FromScript("b.cnut", [shared, new Code().On(0x2).Build("own")], null, ref unresolved))
            .ToList();

        var merged = ScriptFolder.Shared(nodes);

        Assert.Equal(["*:lib", "b.cnut:own"], merged.Select(n => n.Id));
    }

    [Fact]
    public void ASetterComesBeforeTheNodeThatNeedsItsFlag()
    {
        var graph = StoryGraph.Build([Node("needs", needs: [0x101]), Node("sets", sets: [0x101])], 0x100, 0x110);

        Assert.Equal(["sets", "needs"], graph.Nodes.Select(n => n.Id));
        Assert.Equal(new StoryEdge("sets", "needs", 0x101), Assert.Single(graph.Edges));
        Assert.True(graph.Reaches("sets", "needs"));
        Assert.False(graph.Reaches("needs", "sets"));
    }

    [Fact]
    public void ANodeTouchingALaterStoryFlagIsLeftOut()
    {
        var graph = StoryGraph.Build(
            [Node("now", sets: [0x101]), Node("later", needs: [0x101, 0x120]), Node("next", sets: [0x101, 0x121]),
                Node("elsewhere", sets: [0x500])],
            0x100, 0x110, storyEnd: 0x1ff);

        Assert.Equal(["now"], graph.Nodes.Select(n => n.Id));
    }

    [Fact]
    public void CalendarSlotsAreChainedInOrder()
    {
        var graph = StoryGraph.Build(
            [Node("night", sets: [0x102], when: "06-02 yoru"), Node("dawn", sets: [0x101], when: "06-02 yoake"),
                Node("next day", sets: [0x103], when: "06-03 asa")],
            0x100, 0x110);

        Assert.Equal(["dawn", "night", "next day"], graph.Nodes.Select(n => n.Id));
    }

    [Theory]
    [InlineData("scheduler/script/schedule_01_06.cnut", "day_02_asa", "06-02 asa")]
    [InlineData("scheduler/script/schedule_01_06.cnut", "novel_e09_001_001", null)]
    [InlineData("field/source/script/init/fini_0001_001.cnut", "day_02_asa", null)]
    public void ASchedulerDayFunctionHasACalendarSlot(string script, string function, string? when)
    {
        Assert.Equal(when, StoryGraph.When(script, function));
    }

    [Theory]
    [InlineData("field/source/script/init/fini_0150_001.cnut", "0150_001")]
    [InlineData("field/source/script/door/door_0150_001.cnut", "0150_001")]
    [InlineData("field/source/script/collision/f_0150_001.cnut", "0150_001")]
    [InlineData("field/source/script/npc/npc_0001_001_KING_50.cnut", null)]
    public void AFieldScriptNamesItsField(string script, string? field)
    {
        Assert.Equal(field, StoryGraph.Field(script));
    }

    [Fact]
    public void ScenesOfTheSameChapterJoinUpToTheLastOnePlayed()
    {
        var graph = StoryGraph.Build(
            [Node("story", sets: [0x101], scenes: ["e09_005_001"]), Node("dungeon", sets: [0x2900], scenes: ["e09_003_001"]),
                Node("after", scenes: ["e09_007_001"]), Node("other chapter", scenes: ["e08_001_001"])],
            0x100, 0x110);

        Assert.Equal(["dungeon", "story"], graph.Nodes.Select(n => n.Id));
    }

    [Fact]
    public void TheCheckFindsAPairTheGraphOrdersTheOtherWay()
    {
        var graph = StoryGraph.Build(
            [Node("first", sets: [0x101], scenes: ["e09_001_001"]), Node("second", needs: [0x101], scenes: ["e09_002_001"])],
            0x100, 0x110);

        var agrees = EvidenceCheck.Run(graph, ["scene e09_001_001", "scene e09_002_001", "scene e09_009_009", "noise"]);
        var against = EvidenceCheck.Run(graph, ["scene e09_002_001", "scene e09_001_001"]);

        Assert.Equal(["scene e09_001_001", "scene e09_002_001"], agrees.Matched);
        Assert.Equal(["scene e09_009_009"], agrees.Missing);
        Assert.Empty(agrees.Contradictions);
        Assert.Equal((1, 1, 0), (agrees.OrderedPairs, agrees.ListAgrees, agrees.ListDisagrees));
        Assert.Equal(("scene e09_002_001", "scene e09_001_001"), Assert.Single(against.Contradictions));
        Assert.Equal(1, against.ListDisagrees);
    }

    [Fact]
    public void AFlagSeenLaterSaysNothingAboutOrder()
    {
        // The mod logs a flag when it first reads it, which can be long after the flag was set.
        var graph = StoryGraph.Build(
            [Node("first", sets: [0x101], scenes: ["e09_001_001"]), Node("second", needs: [0x101], scenes: ["e09_002_001"])],
            0x100, 0x110);

        var result = EvidenceCheck.Run(graph, ["scene e09_002_001", "flag 0x101"]);

        Assert.Empty(result.Contradictions);
        Assert.Equal(2, result.Matched.Count);
    }

    [Fact]
    public void TheJsonAndMarkdownHoldOnlyIdsAndFlags()
    {
        var graph = StoryGraph.Build(
            [Node("first", sets: [0x101], scenes: ["e09_001_001"]), Node("second", needs: [0x101])], 0x100, 0x110);

        var json = GraphWriter.Json(graph);
        var markdown = GraphWriter.Markdown(graph, 0x100, 0x110);

        Assert.Contains("\"needs\": [\n        \"0x101\"", json.Replace("\r\n", "\n", StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.Contains("| 1 | `first` |  |  |  | 0x101 |  | e09_001_001 |", markdown, StringComparison.Ordinal);
        Assert.Contains("2 nodes, 1 edges", markdown, StringComparison.Ordinal);
    }

    [Fact]
    public void TheCommandRefusesBadArgumentsAndMissingFolders()
    {
        var error = new StringWriter();

        Assert.Equal(2, StoryFlagsCommand.Run([], TextWriter.Null, error));
        Assert.Equal(2, StoryFlagsCommand.Run(["a", "b"], TextWriter.Null, error));
        Assert.Equal(2, StoryFlagsCommand.Run(["a", "--from", "0x20", "--to", "0x10"], TextWriter.Null, error));
        Assert.Equal(2, StoryFlagsCommand.Run([Path.Combine(Path.GetTempPath(), "no-such-folder-1619")], TextWriter.Null, error));
        Assert.Contains("no folder named no-such-folder-1619 there", error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void TheCommandWritesTheGraphAndTheCheck()
    {
        var root = Directory.CreateTempSubdirectory("story-flags-");
        try
        {
            var evidence = Path.Combine(root.FullName, "evidence.txt");
            File.WriteAllLines(evidence, ["scene e09_001_001"]);
            var output = new StringWriter();

            var code = StoryFlagsCommand.Run([root.FullName, "--out", Path.Combine(root.FullName, "out"), "--check", evidence],
                output, TextWriter.Null);

            Assert.Equal(0, code);
            Assert.Contains("scripts 0, unreadable 0", output.ToString(), StringComparison.Ordinal);
            Assert.Contains("not in the graph 1: scene e09_001_001", output.ToString(), StringComparison.Ordinal);
            Assert.True(File.Exists(Path.Combine(root.FullName, "out", "story-graph.json")));
            Assert.True(File.Exists(Path.Combine(root.FullName, "out", "story-graph.md")));
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }
}
