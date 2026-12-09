using System.Text;

namespace Metaphor.Features.Field.Tests;

/// <summary>Compiled Squirrel as a field's collision script holds it (#1215,
/// docs/findings/field-script-hit-exits-name-their-destination-static.md): functions with their constants and
/// 8-byte instructions, nested, split by <c>TRAP</c> and ended by <c>LIAT</c>. Made-up bytes only, never the game's
/// files.</summary>
[Trait("Category", "Unit")]
public sealed class SquirrelMapCallsTests
{
    internal const byte LoadInt = 2;
    internal const byte Call = 6;
    internal const byte PrepCallK = 8;

    // Code's instructions get registers 1, 0 and 2; Exact, when set, is written instead with its own registers, and
    // Parameters is the parameter count with this.
    internal sealed record Function(
        string Name, object?[] Constants, (int Arg, byte Op)[] Code, params Function[] Nested)
    {
        public SquirrelInstruction[]? Exact { get; init; }

        public int Parameters { get; init; } = 1;
    }

    internal static byte[] Script(Function root, bool end = true)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(new byte[] { 0xfa, 0xfa });
        writer.Write("RIQS"u8);
        writer.Write(1);
        writer.Write(8);
        writer.Write(4);
        Write(writer, root);
        if (end)
        {
            writer.Write("LIAT"u8);
        }
        writer.Flush();
        return stream.ToArray();
    }

    private static void Write(BinaryWriter writer, Function function)
    {
        writer.Write("TRAP"u8);
        Constant(writer, "./made_up.i");
        Constant(writer, function.Name);
        writer.Write("TRAP"u8);
        var code = function.Exact ?? [.. function.Code.Select(c => new SquirrelInstruction(c.Arg, c.Op, 1, 0, 2))];
        long[] counts = [function.Constants.Length, function.Parameters, 0, 0, 1, 0, code.Length, function.Nested.Length];
        foreach (var count in counts)
        {
            writer.Write(count);
        }
        writer.Write("TRAP"u8);
        foreach (var constant in function.Constants)
        {
            Constant(writer, constant);
        }
        writer.Write("TRAP"u8);
        Constant(writer, "this");
        for (var i = 1; i < function.Parameters; i++)
        {
            Constant(writer, "p" + i);
        }
        writer.Write("TRAP"u8);
        writer.Write("TRAP"u8);
        writer.Write("TRAP"u8);
        writer.Write(new byte[16]);
        writer.Write("TRAP"u8);
        writer.Write("TRAP"u8);
        foreach (var c in code)
        {
            writer.Write(c.Arg1);
            writer.Write(new[] { c.Op, c.Arg0, c.Arg2, c.Arg3 });
        }
        writer.Write("TRAP"u8);
        foreach (var nested in function.Nested)
        {
            Write(writer, nested);
        }
        writer.Write(new byte[17]);
    }

    private static void Constant(BinaryWriter writer, object? constant)
    {
        switch (constant)
        {
            case string text:
                writer.Write(0x08000010u);
                writer.Write((long)text.Length);
                writer.Write(Encoding.ASCII.GetBytes(text));
                break;
            case long number:
                writer.Write(0x05000002u);
                writer.Write(number);
                break;
            case float number:
                writer.Write(0x05000004u);
                writer.Write(number);
                break;
            default:
                writer.Write(0x01000001u);
                break;
        }
    }

    // The opening area's exit as the finding reads it: an event, then Func_CallField_MapID(151, 0).
    internal static Function Exit(string name, int map, int position, string call = "Func_CallField_MapID") => new(
        name, ["SeqCallEvent", "made_up_event", call, 1.5f, null],
        [(0, PrepCallK), (1, 1), (1, Call), (2, PrepCallK), (map, LoadInt), (position, LoadInt), (1, Call)]);

    [Fact]
    public void AFunctionThatCallsAMapWithTwoConstantsGivesItsMapAndPosition()
    {
        var calls = SquirrelMapCalls.Parse(Script(new("main", ["c000", "c002"], [], new Function("c000", [], []), Exit("c002", 151, 0))));

        Assert.NotNull(calls);
        Assert.Equal(new MapCall(151, 0), Assert.Single(calls).Value);
        Assert.Equal("c002", calls.Single().Key);
    }

    [Fact]
    public void TheSequenceFormOfTheCallCountsToo()
    {
        var calls = SquirrelMapCalls.Parse(Script(new("main", [], [], Exit("e_3", 138, 6, "SeqCallField_MapID"))));

        Assert.Equal(new MapCall(138, 6), calls!["e_3"]);
    }

    [Fact]
    public void FunctionsNestedDeeperAreRead()
    {
        var calls = SquirrelMapCalls.Parse(Script(new("main", [], [], new Function("outer", [], [], Exit("inner", 1, 10)))));

        Assert.Equal(new MapCall(1, 10), calls!["inner"]);
    }

    [Fact]
    public void ACallWhoseArgumentsAreNotBothIntegerConstantsIsLeftOut()
    {
        // The shared library's form: the map comes from a variable (a move, opcode 10), not a constant.
        var fromVariable = new Function("DNG_G_callfield", ["Func_CallField_MapID"],
            [(0, PrepCallK), (3, 10), (0, LoadInt), (1, Call)]);
        var oneArgument = new Function("one", ["Func_CallField_MapID"], [(0, PrepCallK), (5, LoadInt), (1, Call)]);
        var noCall = new Function("unfinished", ["Func_CallField_MapID"], [(0, PrepCallK), (5, LoadInt), (0, LoadInt)]);

        var calls = SquirrelMapCalls.Parse(Script(new("main", [], [], fromVariable, oneArgument, noCall)));

        Assert.NotNull(calls);
        Assert.Empty(calls);
    }

    [Fact]
    public void AnotherFunctionsCallIsNotAMapCall()
    {
        var calls = SquirrelMapCalls.Parse(Script(new("main", [], [], new Function("talk", ["SeqCallEvent"],
            [(0, PrepCallK), (151, LoadInt), (0, LoadInt), (1, Call)]))));

        Assert.Empty(calls!);
    }

    [Fact]
    public void AFunctionsFirstMapCallIsKept()
    {
        var two = new Function("two", ["Func_CallField_MapID"],
            [(0, PrepCallK), (7, LoadInt), (1, LoadInt), (1, Call), (0, PrepCallK), (8, LoadInt), (2, LoadInt), (1, Call)]);

        Assert.Equal(new MapCall(7, 1), SquirrelMapCalls.Parse(Script(new("main", [], [], two)))!["two"]);
    }

    // A wrapper as the scripts define DNG_G_callfield(map, position) (#1862): a call, then the map call with its two
    // parameters moved in by one DMOVE (opcode 27: register 5 from 1, register 6 from 2), three arguments from
    // register 4.
    internal static Function Wrapper(string name, string calls, byte map = 1, byte position = 2) =>
        new(name, ["MsgReportClearRequested", calls], [])
        {
            Parameters = 3,
            Exact =
            [
                new(0, PrepCallK, 3, 0, 4), new(0, Call, 255, 4, 1), new(1, PrepCallK, 3, 0, 4),
                new(map, DMove, 5, 6, position), new(3, Call, 255, 4, 3), new(0, LoadInt, 3, 0, 0),
                new(3, Return, 1, 4, 0),
            ],
        };

    internal const byte DMove = 27;
    internal const byte LoadBool = 26;
    private const byte Move = 10;
    private const byte Return = 23;

    // DOOR_MAP_CHANGE(_, _, _, map, position) as the door scripts define it: a wipe with the first three parameters,
    // then Func_CallField_MapID with the fourth and fifth.
    internal static Function DoorMapChange() => new("DOOR_MAP_CHANGE", ["DOOR_MAP_WIPEOUT", "Func_CallField_MapID"], [])
    {
        Parameters = 6,
        Exact =
        [
            new(0, PrepCallK, 6, 0, 7), new(1, DMove, 8, 9, 3), new(4, Move, 10, 0, 0), new(6, Call, 255, 7, 4),
            new(1, PrepCallK, 6, 0, 7), new(4, DMove, 8, 9, 5), new(6, Call, 255, 7, 3), new(0, LoadInt, 6, 0, 0),
        ],
    };

    // A door's function as the door scripts hold it: DOOR_MAP_CHANGE(2, false, 1, map, position).
    internal static Function DoorExit(string name, int map, int position) => new(name, ["DOOR_MAP_CHANGE"],
        [(0, PrepCallK), (2, LoadInt), (0, LoadBool), (1, LoadInt), (map, LoadInt), (position, LoadInt), (1, Call)]);

    [Fact]
    public void AScriptsOwnWrapperOfTheMapCallGivesItsCallersMapAndPosition()
    {
        var calls = SquirrelMapCalls.ParseThroughWrappers(Script(new("main", [], [],
            Wrapper("DNG_G_callfield", "Func_CallField_MapID"), Exit("c007", 140, 0, "DNG_G_callfield"))));

        Assert.NotNull(calls);
        Assert.Equal(new MapCall(140, 0), Assert.Single(calls).Value);
        Assert.Equal("c007", calls.Single().Key);
    }

    [Fact]
    public void AWrapperOfAWrapperDefinedFirstIsFollowed()
    {
        var calls = SquirrelMapCalls.ParseThroughWrappers(Script(new("main", [], [],
            Wrapper("DNG_G_callfield_eventend", "DNG_G_callfield"), Exit("w_2", 390, 0, "DNG_G_callfield_eventend"),
            Wrapper("DNG_G_callfield", "SeqCallField_MapID"))));

        Assert.Equal(new MapCall(390, 0), calls!["w_2"]);
    }

    [Fact]
    public void AWrapperTakingTheMapLaterGivesTheArgumentsAtThosePlaces()
    {
        var calls = SquirrelMapCalls.ParseThroughWrappers(Script(new("main", [], [],
            DoorMapChange(), DoorExit("INN02_KING01", 1, 6))));

        Assert.Equal(new MapCall(1, 6), Assert.Single(calls!).Value);
    }

    [Fact]
    public void AWrapperThatSwapsItsParametersGivesThemSwapped()
    {
        var calls = SquirrelMapCalls.ParseThroughWrappers(Script(new("main", [], [],
            Wrapper("swapped", "Func_CallField_MapID", map: 2, position: 1), Exit("e_1", 5, 9, "swapped"))));

        Assert.Equal(new MapCall(9, 5), calls!["e_1"]);
    }

    [Fact]
    public void AFunctionThatPassesOnNoParameterIsNoWrapper()
    {
        // Register 3 isn't a parameter of a function with this and two, so the wrapper's map is its own, not its
        // caller's.
        var notParameters = Wrapper("DNG_G_callfield", "Func_CallField_MapID", map: 3);
        var undefined = Exit("c001", 7, 0, "DNG_G_unknown");

        var calls = SquirrelMapCalls.ParseThroughWrappers(Script(new("main", [], [], notParameters,
            Exit("c007", 140, 0, "DNG_G_callfield"), undefined)));

        Assert.Empty(calls!);
    }

    // A wrapper w(a, b) whose map call takes registers 5 and 6, moved in one at a time, with extra instructions before
    // the call (opcode `call` 6, or 5 for return f(...)).
    private static Function MoveWrapper(string name, byte map, byte position, byte call,
        params SquirrelInstruction[] before)
    {
        SquirrelInstruction[] code =
        [
            new(0, PrepCallK, 3, 0, 4), new(map, Move, 5, 0, 0), new(position, Move, 6, 0, 0), .. before,
            new(3, call, 255, 4, 3),
        ];
        return new(name, ["Func_CallField_MapID", "callback"], []) { Parameters = 3, Exact = code };
    }

    [Theory]
    [InlineData(Call)]
    [InlineData(5)]
    public void AWrapperMovingEachParameterInIsFollowedForACallOrATailCall(byte call)
    {
        var calls = SquirrelMapCalls.ParseThroughWrappers(Script(new("main", [], [],
            MoveWrapper("w", 1, 2, call), Exit("e_1", 4, 7, "w"))));

        Assert.Equal(new MapCall(4, 7), calls!["e_1"]);
    }

    [Fact]
    public void AnArgumentWrittenAgainOrTakenFromThisIsNoParameter()
    {
        // The position's register gets a callback's result after the move, so it isn't the parameter any more.
        var overwritten = MoveWrapper("w", 1, 2, Call, new(1, PrepCallK, 7, 0, 8), new(7, Call, 6, 8, 1));
        var fromThis = MoveWrapper("t", 0, 2, Call);

        var calls = SquirrelMapCalls.ParseThroughWrappers(Script(new("main", [], [],
            overwritten, fromThis, Exit("e_1", 4, 7, "w"), Exit("e_2", 4, 7, "t"))));

        Assert.Empty(calls!);
    }

    [Theory]
    [InlineData(LoadInt)]
    [InlineData(DMove)]
    public void AParameterWrittenBeforeItsMoveIsNoParameter(byte write)
    {
        // The position's own register 2 gets a constant (or DMOVE's second pair) before it's moved on, so the call's
        // position is the wrapper's own, not its caller's (#1867).
        SquirrelInstruction rewrite = write == DMove ? new(0, DMove, 7, 2, 0) : new(99, LoadInt, 2, 0, 0);
        var rewritten = MoveWrapper("w", 1, 2, Call) with
        {
            Exact = [rewrite, .. MoveWrapper("w", 1, 2, Call).Exact!],
        };

        var calls = SquirrelMapCalls.ParseThroughWrappers(Script(new("main", [], [],
            rewritten, Exit("e_1", 4, 7, "w"))));

        Assert.Empty(calls!);
    }

    [Fact]
    public void ADirectMapCallWinsOverAnEarlierWrapperCall()
    {
        // The direct read's answer stays, so the geometry data only gains (#1862).
        var both = new Function("both", ["DNG_G_callfield", "Func_CallField_MapID"],
            [
                (0, PrepCallK), (223, LoadInt), (0, LoadInt), (1, Call),
                (1, PrepCallK), (1, LoadInt), (23, LoadInt), (1, Call),
            ]);

        var calls = SquirrelMapCalls.ParseThroughWrappers(Script(new("main", [], [],
            Wrapper("DNG_G_callfield", "Func_CallField_MapID"), both)));

        Assert.Equal(new MapCall(1, 23), calls!["both"]);
    }

    [Fact]
    public void TheDirectReadDoesNotFollowWrappers()
    {
        var script = Script(new("main", [], [], Wrapper("DNG_G_callfield", "Func_CallField_MapID"),
            Exit("c007", 140, 0, "DNG_G_callfield"), Exit("c002", 151, 0)));

        Assert.Equal(["c002"], SquirrelMapCalls.Parse(script)!.Keys);
        Assert.Equal(["c002", "c007"], SquirrelMapCalls.ParseThroughWrappers(script)!.Keys.Order());
        Assert.Null(SquirrelMapCalls.ParseThroughWrappers(script.AsSpan(0, script.Length - 1)));
    }

    [Fact]
    public void BytesThatAreNotAWholeScriptAreNull()
    {
        var whole = Script(new("main", [], [], Exit("c002", 151, 0)));

        Assert.Null(SquirrelMapCalls.Parse([]));
        Assert.Null(SquirrelMapCalls.Parse(whole.AsSpan(0, whole.Length - 1)));
        Assert.Null(SquirrelMapCalls.Parse(Script(new("main", [], []), end: false)));
        var notSquirrel = (byte[])whole.Clone();
        notSquirrel[0] = 0;
        Assert.Null(SquirrelMapCalls.Parse(notSquirrel));
    }

    [Fact]
    public void ACountLargerThanTheFileIsNullNotAHugeRead()
    {
        var bytes = Script(new("main", [], [], Exit("c002", 151, 0)));
        // The root's constant count: after the header (18), TRAP, two strings and TRAP.
        var countAt = 18 + 4 + (4 + 8 + "./made_up.i".Length) + (4 + 8 + "main".Length) + 4;
        BitConverter.GetBytes(long.MaxValue).CopyTo(bytes, countAt);

        Assert.Null(SquirrelMapCalls.Parse(bytes));
    }

    [Fact]
    public void NestingDeeperThanTheLimitIsNull()
    {
        var function = Exit("deep", 1, 1);
        for (var i = 0; i < SquirrelMapCalls.MaxDepth + 1; i++)
        {
            function = new Function("f" + i, [], [], function);
        }

        Assert.Null(SquirrelMapCalls.Parse(Script(function)));
    }
}
