using static Metaphor.Features.Field.Tests.SquirrelMapCallsTests;

namespace Metaphor.Features.Field.Tests;

/// <summary>The compiled-script reader every script tool shares (#1619): each function's name, constants and
/// instructions, parents before the functions nested in them. Made-up bytes only, never the game's files.</summary>
[Trait("Category", "Unit")]
public sealed class SquirrelScriptTests
{
    [Fact]
    public void EachFunctionComesWithItsConstantsAndInstructions()
    {
        var functions = SquirrelScript.Read(Script(new("main", ["c000"], [(0, PrepCallK)],
            new Function("c000", ["BitOn", 7L, null], [(0, PrepCallK), (0x1166, LoadInt), (1, Call)]))));

        Assert.NotNull(functions);
        Assert.Equal(["main", "c000"], functions.Select(f => f.Name));
        Assert.Equal(["BitOn", 7L, null], functions[1].Constants);
        // The test script's instructions all carry the byte arguments 1, 0 and 2.
        Assert.Equal(new SquirrelInstruction(0x1166, LoadInt, 1, 0, 2), functions[1].Code[1]);
        Assert.Equal(3, functions[1].Code.Count);
    }

    [Fact]
    public void BytesThatAreNotAWholeScriptAreNull()
    {
        Assert.Null(SquirrelScript.Read(Script(new("main", [], []), end: false)));
        Assert.Null(SquirrelScript.Read("RIQS"u8));
    }
}
