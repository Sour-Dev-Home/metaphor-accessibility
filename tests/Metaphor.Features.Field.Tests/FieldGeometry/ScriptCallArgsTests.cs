using Metaphor.FieldGeometry;

namespace Metaphor.Features.Field.Tests.FieldGeometry;

/// <summary>A call's argument resolved through the rest of its script (#2427): a slot of <c>this</c> read with
/// <c>GETK</c> (opcode 9), a parameter every call in the script passes the same constant, and a local moved into place.
/// Made-up functions only, never the game's.</summary>
[Trait("Category", "Unit")]
public sealed class ScriptCallArgsTests
{
    private const byte Load = 1, LoadInt = 2, Call = 6, PrepCallK = 8, GetK = 9, Move = 10, NewSlot = 11, JumpIfFalse = 30;

    // The script's top level: `name <- value` for each pair, a NEWSLOT into register 0's object.
    internal static SquirrelFunction TopLevel(params (string Name, long Value)[] slots)
    {
        var constants = new List<object?>();
        var code = new List<SquirrelInstruction>();
        foreach (var (name, value) in slots)
        {
            constants.Add(name);
            code.Add(new(constants.Count - 1, Load, 2, 0, 0));
            code.Add(new((int)value, LoadInt, 3, 0, 0));
            code.Add(new(0, NewSlot, 0xFF, 2, 3));
        }
        return new("main", [.. constants], [.. code], Parameters: 1);
    }

    // `callee(this.slot)`: the argument read from register `from`'s slot `slot`.
    internal static SquirrelFunction CallWithSlot(string name, string callee, string slot, byte from = 0) => new(name,
        [callee, slot],
        [new(0, PrepCallK, 2, 0, 3), new(1, GetK, 4, from, 0), new(2, Call, 0xFF, 3, 2)], Parameters: 1);

    // `callee(value)` with a constant.
    private static SquirrelFunction CallWith(string name, string callee, long value) => new(name, [callee],
        [new(0, PrepCallK, 2, 0, 3), new((int)value, LoadInt, 4, 0, 0), new(2, Call, 0xFF, 3, 2)], Parameters: 1);

    // `callee(p1)` in a function of one parameter.
    private static SquirrelFunction CallWithParameter(string name, string callee) => new(name, [callee],
        [new(0, PrepCallK, 2, 0, 3), new(1, Move, 4, 0, 0), new(2, Call, 0xFF, 3, 2)], Parameters: 2);

    // The script's bytes, every function nested under the first.
    internal static byte[] Bytes(SquirrelFunction root, params SquirrelFunction[] functions)
    {
        static SquirrelMapCallsTests.Function Of(SquirrelFunction f, SquirrelMapCallsTests.Function[] nested) =>
            new(f.Name!, [.. f.Constants], [], nested) { Exact = [.. f.Code], Parameters = f.Parameters };
        return SquirrelMapCallsTests.Script(Of(root, [.. functions.Select(f => Of(f, []))]));
    }

    private static object? FirstArg(IReadOnlyList<SquirrelFunction> script, string function, string call) =>
        ScriptCallArgs.ReadScript(script).Single(f => f.Function.Name == function).Calls.Single(c => c.Name == call).Args[0];

    [Fact]
    public void ASlotTheScriptSetsToOneConstantIsTheArgumentItsGetkReads()
    {
        var talk = CallWithSlot("talk01", "ACCEPT_QUEST", "questID");

        Assert.Equal(7L, FirstArg([TopLevel(("questID", 7)), talk], "talk01", "ACCEPT_QUEST"));
        // Read alone, without the script, the slot stays unknown.
        Assert.Null(Assert.Single(ScriptCallArgs.Read(talk)).Args[0]);
    }

    [Fact]
    public void ASlotSetToTwoValuesOrReadFromAnotherObjectStaysUnknown()
    {
        Assert.Null(FirstArg([TopLevel(("questID", 7)), TopLevel(("questID", 8)) with { Name = "init" },
            CallWithSlot("talk01", "ACCEPT_QUEST", "questID")], "talk01", "ACCEPT_QUEST"));
        Assert.Null(FirstArg([TopLevel(("questID", 7)), CallWithSlot("talk01", "ACCEPT_QUEST", "questID", from: 5)],
            "talk01", "ACCEPT_QUEST"));
        Assert.Null(FirstArg([TopLevel(("other", 7)), CallWithSlot("talk01", "ACCEPT_QUEST", "questID")], "talk01", "ACCEPT_QUEST"));
    }

    [Fact]
    public void AParameterEveryCallInTheScriptPassesTheSameConstantIsKnown()
    {
        var helper = CallWithParameter("accept_one", "Quest_SetState_Accepted");

        Assert.Equal(9L, FirstArg([helper, CallWith("talk01", "accept_one", 9), CallWith("talk02", "accept_one", 9)],
            "accept_one", "Quest_SetState_Accepted"));
        Assert.Null(FirstArg([helper, CallWith("talk01", "accept_one", 9), CallWith("talk02", "accept_one", 10)],
            "accept_one", "Quest_SetState_Accepted"));
        // No call in the script: the engine may call it with anything.
        Assert.Null(FirstArg([helper], "accept_one", "Quest_SetState_Accepted"));
    }

    [Fact]
    public void ALocalMovedIntoPlaceGivesItsLastWriteWhenEveryPathPassesIt()
    {
        SquirrelFunction Local(params SquirrelInstruction[] before) => new("f", ["REPORT_QUEST"],
            [.. before, new(0, PrepCallK, 2, 0, 3), new(1, Move, 4, 0, 0), new(2, Call, 0xFF, 3, 2)], Parameters: 1);
        var write = new SquirrelInstruction(59, LoadInt, 1, 0, 0);

        Assert.Equal(59L, FirstArg([Local(write)], "f", "REPORT_QUEST"));
        // A jump from inside the stretch to inside it keeps the write on the path.
        Assert.Equal(59L, FirstArg([Local(write, new(0, JumpIfFalse, 5, 0, 0))], "f", "REPORT_QUEST"));
        // A jump from before the write past it, and a call whose frame covers the local, leave it unknown.
        Assert.Null(FirstArg([Local(new(1, JumpIfFalse, 5, 0, 0), write)], "f", "REPORT_QUEST"));
        Assert.Null(FirstArg([Local(write, new(0, Call, 0xFF, 1, 1))], "f", "REPORT_QUEST"));
        // Read alone, the local stays unknown, as before #2427.
        Assert.Null(Assert.Single(ScriptCallArgs.Read(Local(write))).Args[0]);
    }

    [Fact]
    public void TheSlotsAreTheConstantsTheScriptWritesOnce()
    {
        var slots = ScriptSlots.Read([TopLevel(("questID", 7), ("firstFlag", 0x1cea)), TopLevel(("firstFlag", 0x1ceb)) with { Name = "init" }]);

        Assert.Equal(new Dictionary<string, object> { ["questID"] = 7L }, slots);
    }
}
