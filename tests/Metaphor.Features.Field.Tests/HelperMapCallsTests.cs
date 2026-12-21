using static Metaphor.Features.Field.Tests.SquirrelMapCallsTests;

namespace Metaphor.Features.Field.Tests;

/// <summary>A function's map call through the helpers its script defines (#1869,
/// docs/findings/world-model-exits-through-helpers-static.md): one destination within three calls resolves, several or
/// one too deep don't. Made-up bytes only.</summary>
[Trait("Category", "Unit")]
public sealed class HelperMapCallsTests
{
    // A function that calls each named function in turn.
    private static Function Calls(string name, params string[] callees) => new(name, [.. callees],
        [.. callees.SelectMany((_, i) => new (int, byte)[] { (i, PrepCallK), (1, Call) })]);

    private static IReadOnlyDictionary<string, MapCall>? Read(params Function[] functions) =>
        HelperMapCalls.Parse(Script(new("main", [], [], functions)));

    [Fact]
    public void AFunctionThatCallsAHelperWhichLoadsAMapLeadsThere()
    {
        var calls = Read(Calls("Col_InnToDungeon", "BitGet", "InnToDungeon_OK"), Exit("InnToDungeon_OK", 157, 0));

        Assert.NotNull(calls);
        Assert.Equal(new MapCall(157, 0), calls["Col_InnToDungeon"]);
        Assert.Equal(new MapCall(157, 0), calls["InnToDungeon_OK"]);
    }

    [Fact]
    public void HelpersThatLeadToSeveralPlacesLeaveItUnresolved()
    {
        var calls = Read(Calls("w_1", "ReturnHome", "goToTravel"), Exit("ReturnHome", 1, 0), Exit("goToTravel", 114, 33));

        Assert.NotNull(calls);
        Assert.False(calls.ContainsKey("w_1"));
    }

    [Fact]
    public void AHelperThreeCallsDeepCountsAndFourDoesNot()
    {
        var calls = Read(Calls("three", "a"), Calls("four", "three"), Calls("a", "b"), Calls("b", "c"), Exit("c", 5, 1));

        Assert.NotNull(calls);
        Assert.Equal(new MapCall(5, 1), calls["three"]);
        Assert.False(calls.ContainsKey("four"));
    }

    [Fact]
    public void ACallThatLoadsTheSamePlaceTwiceIsOnePlace()
    {
        var calls = Read(Calls("e_1", "x", "y"), Exit("x", 7, 2), Exit("y", 7, 2));

        Assert.Equal(new MapCall(7, 2), Assert.IsType<Dictionary<string, MapCall>>(calls)["e_1"]);
    }

    [Fact]
    public void AHelperThatLoadsTwiceOrWithArgumentsItCannotNameLeavesItUnresolved()
    {
        // twice: its first call names 7/2, its branch loads 8/0; picked: the destination is a register.
        var twice = new Function("twice", ["Func_CallField_MapID"],
            [(0, PrepCallK), (7, LoadInt), (2, LoadInt), (1, Call), (0, PrepCallK), (8, LoadInt), (0, LoadInt), (1, Call)]);
        var picked = new Function("picked", ["MAP_CHANGE"], [(0, PrepCallK), (1, 10), (1, 10), (1, Call)]);

        var calls = Read(Calls("e_1", "twice"), twice, Calls("e_2", "picked", "y"), picked, Exit("y", 7, 2));

        Assert.NotNull(calls);
        Assert.Equal(new MapCall(7, 2), calls["twice"]);
        Assert.False(calls.ContainsKey("e_1"));
        Assert.False(calls.ContainsKey("e_2"));
    }

    [Fact]
    public void BytesThatAreNoScriptGiveNull() => Assert.Null(HelperMapCalls.Parse([1, 2, 3]));

    // A ride's kind is the call that makes it (#2440): the script's own boat wrapper, or a plain map call in a helper.
    [Fact]
    public void TheLoaderIsTheCallThatMakesTheMapCallHereOrInAHelper()
    {
        var functions = SquirrelScript.Read(Script(new("main", [], [],
            Wrapper("MAP_CHANGE_BOAT", "Func_CallField_MapID"), Exit("jump_a", 10, 4, "MAP_CHANGE_BOAT"),
            Calls("proc", "BitGet", "back"), Exit("back", 9, 5))))!;

        Assert.Equal("MAP_CHANGE_BOAT", HelperMapCalls.LoaderOf(functions, "jump_a", new(10, 4)));
        Assert.Equal("Func_CallField_MapID", HelperMapCalls.LoaderOf(functions, "proc", new(9, 5)));
        Assert.Null(HelperMapCalls.LoaderOf(functions, "proc", new(10, 4)));
    }
}
