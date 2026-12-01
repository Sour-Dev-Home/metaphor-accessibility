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

    internal sealed record Function(
        string Name, object?[] Constants, (int Arg, byte Op)[] Code, params Function[] Nested);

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
        foreach (var count in new long[] { function.Constants.Length, 1, 0, 0, 1, 0, function.Code.Length, function.Nested.Length })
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
        writer.Write("TRAP"u8);
        writer.Write("TRAP"u8);
        writer.Write("TRAP"u8);
        writer.Write(new byte[16]);
        writer.Write("TRAP"u8);
        writer.Write("TRAP"u8);
        foreach (var (arg, op) in function.Code)
        {
            writer.Write(arg);
            writer.Write(new[] { op, (byte)1, (byte)0, (byte)2 });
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
