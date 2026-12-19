using static Metaphor.Features.Field.Tests.SquirrelMapCallsTests;

namespace Metaphor.Features.Field.Tests;

/// <summary><see cref="SquirrelMapCalls.Loads"/>: every map load of a script, for the failed-map census (#2202). Made-up
/// bytes only, built with <see cref="SquirrelMapCallsTests"/>' writer.</summary>
[Trait("Category", "Unit")]
public sealed class SquirrelMapLoadsTests
{
    [Fact]
    public void EveryMapCallOfAFunctionIsALoadNotOnlyItsFirst()
    {
        var two = new Function("two", ["Func_CallField_MapID"],
            [(0, PrepCallK), (7, LoadInt), (1, LoadInt), (1, Call), (0, PrepCallK), (8, LoadInt), (2, LoadInt), (1, Call)]);

        var loads = SquirrelMapCalls.Loads(Script(new("main", [], [], two)));

        Assert.Equal([new MapLoad("two", "Func_CallField_MapID", 7, 1), new MapLoad("two", "Func_CallField_MapID", 8, 2)],
            loads);
    }

    [Fact]
    public void AWrappersCallIsALoadButItsOwnBodyIsNot()
    {
        var loads = SquirrelMapCalls.Loads(Script(new("main", [], [],
            Wrapper("DNG_G_callfield", "Func_CallField_MapID"), Exit("c007", 140, 0, "DNG_G_callfield"),
            DoorMapChange(), DoorExit("INN02_KING01", 1, 6))));

        Assert.Equal([new MapLoad("c007", "DNG_G_callfield", 140, 0), new MapLoad("INN02_KING01", "DOOR_MAP_CHANGE", 1, 6)],
            loads);
    }

    [Fact]
    public void ALoadWhoseMapIsNoConstantIsKeptWithNoMap()
    {
        // The map from a variable (a move, opcode 10), as a destination picked at run time.
        var fromVariable = new Function("travel", ["Func_CallField_MapID"],
            [(0, PrepCallK), (3, 10), (0, LoadInt), (1, Call)]);

        var loads = SquirrelMapCalls.Loads(Script(new("main", [], [], fromVariable)));

        Assert.Equal([new MapLoad("travel", "Func_CallField_MapID", null, 0)], loads);
    }

    [Fact]
    public void BytesThatAreNotAWholeScriptHaveNoLoads()
    {
        var script = Script(new("main", [], [], Exit("c002", 151, 0)));

        Assert.Null(SquirrelMapCalls.Loads(script.AsSpan(0, script.Length - 1)));
    }
}
