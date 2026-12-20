using Metaphor.FieldGeometry;

namespace Metaphor.Features.Field.Tests.FieldGeometry;

/// <summary>What opens a lock or a lift (#2186, docs/findings/cathedral-guidance-report-flags-static.md): the function
/// run over every mix of what it waits for. Made-up functions laid out as the game's are, never the game's files.
/// </summary>
[Trait("Category", "Unit")]
public sealed class MechanismGateTests
{
    private const byte LoadInt = 2, Call = 6, PrepCallK = 8, Move = 10, Eq = 15, Ne = 16, Return = 23, LoadBool = 26,
        Jmp = 28, JCmp = 29, Jz = 30, And = 43, Or = 44, Not = 46, Unmodelled = 22;

    private static MechanismNeeds Needs(int[]? flags = null, int[]? items = null, int[]? quests = null, bool side = false) =>
        new(flags ?? [], items ?? [], quests ?? [], side);

    private static Metaphor.Features.Field.SquirrelFunction Fn(object?[] constants, params SquirrelInstruction[] code)
    {
        var f = new SquirrelMapCallsTests.Function("door_0005", constants, []) { Exact = [.. code] };
        return Metaphor.Features.Field.SquirrelScript.Read(DungeonMechanismsTests.Script(f))!.Single(x => x.Name == "door_0005");
    }

    // Map 165's door_0005 as its script runs: past 0x2b32 it opens; before it, 0x2b30 decides between the lock and
    // opening; a flag kept in register 1 then calls the map change.
    private static Metaphor.Features.Field.SquirrelFunction TwoFlagDoor() => Fn(
        ["BitGet", "DNG_G_Doorlocked", "DNG_G_callfield_areachange_dooropen"],
        new(1, LoadBool, 1, 0, 0),
        new(0, PrepCallK, 2, 0, 3), new(0x2b32, LoadInt, 4, 0, 0), new(2, Call, 2, 3, 2),
        new(0, LoadInt, 3, 0, 0), new(3, Eq, 2, 2, 0), new(9, Jz, 2, 0, 0),
        new(0, PrepCallK, 3, 0, 4), new(0x2b30, LoadInt, 5, 0, 0), new(3, Call, 3, 4, 2),
        new(0, LoadInt, 4, 0, 0), new(4, Eq, 3, 3, 0), new(3, Jz, 3, 0, 0),
        new(0, LoadBool, 1, 0, 0), new(1, PrepCallK, 3, 0, 4), new(3, Call, 255, 4, 1),
        new(1, LoadBool, 2, 0, 0), new(2, Eq, 2, 1, 0), new(2, Jz, 2, 0, 0),
        new(2, PrepCallK, 2, 0, 3), new(2, Call, 255, 3, 1),
        new(0, Return, 255, 0, 0));

    [Fact]
    public void ADoorThatEitherFlagOpensListsEachAlone()
    {
        var opens = MechanismGate.Opens(TwoFlagDoor(), Needs([0x2b30, 0x2b32]));

        Assert.Equal([["0x2b30"], ["0x2b32"]], opens);
    }

    // Map 158's door_0016: quest 3 accepted (status 2) or quest 6 accepted opens it, else it is locked.
    [Fact]
    public void ADoorEitherAcceptedQuestOpensListsEachQuest()
    {
        var door = Fn(["Quest_GetStatus", "DNG_G_Dooropen", "DNG_G_Doorlocked"],
            new(0, PrepCallK, 1, 0, 2), new(3, LoadInt, 3, 0, 0), new(1, Call, 1, 2, 2),
            new(2, LoadInt, 2, 0, 0), new(2, Eq, 1, 1, 0), new(6, Or, 1, 1, 0),
            new(0, PrepCallK, 2, 0, 3), new(6, LoadInt, 4, 0, 0), new(2, Call, 2, 3, 2),
            new(2, LoadInt, 3, 0, 0), new(3, Eq, 2, 2, 0), new(2, Move, 1, 0, 0),
            new(3, Jz, 1, 0, 0),
            new(1, PrepCallK, 1, 0, 2), new(1, Call, 255, 2, 1), new(3, Jmp, 0, 0, 0),
            new(2, PrepCallK, 1, 0, 2), new(1, LoadBool, 3, 0, 0), new(1, Call, 255, 2, 2),
            new(0, Return, 255, 0, 0));

        Assert.Equal([["quest 3"], ["quest 6"]], MechanismGate.Opens(door, Needs(quests: [3, 6])));
    }

    // A lift whose first flag only shows a line: the second flag picks the way, both of which run it.
    [Fact]
    public void ALiftNeedsOnlyTheFlagThatStopsIt()
    {
        var lift = Fn(["BitGet", "DNG_G_callfield_areachange_eventend_gmcdetach", "DNG_G_D4elevater"],
            new(0, PrepCallK, 1, 0, 2), new(0x2b3c, LoadInt, 3, 0, 0), new(1, Call, 1, 2, 2),
            new(0, LoadInt, 2, 0, 0), new(2, Eq, 1, 1, 0), new(1, Jz, 1, 0, 0),
            new(0, Return, 255, 0, 0),
            new(0, PrepCallK, 1, 0, 2), new(0x2b3e, LoadInt, 3, 0, 0), new(1, Call, 1, 2, 2),
            new(3, Jz, 1, 0, 0),
            new(2, PrepCallK, 1, 0, 2), new(1, Call, 255, 2, 1), new(0, Return, 255, 0, 0),
            new(1, PrepCallK, 1, 0, 2), new(1, Call, 255, 2, 1),
            new(0, Return, 255, 0, 0));

        Assert.Equal([["0x2b3c"]], MechanismGate.Opens(lift, Needs([0x2b3c, 0x2b3e])));
    }

    [Fact]
    public void AnItemIsHeldWhenItsCountIsOne()
    {
        var door = Fn(["GetBagItem", "DNG_G_Dooropen"],
            new(0, PrepCallK, 1, 0, 2), new(0x500e, LoadInt, 3, 0, 0), new(1, Call, 1, 2, 2),
            new(2, Jz, 1, 0, 0), new(1, PrepCallK, 1, 0, 2), new(1, Call, 255, 2, 1),
            new(0, Return, 255, 0, 0));

        Assert.Equal([["item 0x500e"]], MechanismGate.Opens(door, Needs(items: [0x500e])));
    }

    // A question is answered with its first choice (every unknown call gives 0), so a yes-first door opens.
    [Fact]
    public void ADoorThatOpensOnAQuestionsFirstChoiceNeedsNothing()
    {
        var door = Fn(["MsgGetSelectedID", "DNG_G_Dooropen_and_runfront"],
            new(0, PrepCallK, 1, 0, 2), new(1, Call, 1, 2, 1),
            new(0, LoadInt, 2, 0, 0), new(2, Eq, 1, 1, 0), new(2, Jz, 1, 0, 0),
            new(1, PrepCallK, 1, 0, 2), new(1, Call, 255, 2, 1),
            new(0, Return, 255, 0, 0));

        Assert.Equal([[]], MechanismGate.Opens(door, Needs()));
    }

    // No mix reaching a known opener is unread, not "never": the door may open through a helper the gate doesn't know.
    [Fact]
    public void ADoorNoMixOpensIsUnread()
    {
        var door = Fn(["DNG_G_Doorlocked"], new(0, PrepCallK, 1, 0, 2), new(1, LoadBool, 3, 0, 0),
            new(1, Call, 255, 2, 2), new(0, Return, 255, 0, 0));

        Assert.Null(MechanismGate.Opens(door, Needs([0x2b30])));
    }

    // NE, NOT and AND as the raw source gives them: opens only with 0x10 off and 0x20 on.
    [Fact]
    public void NotEqualNotAndAndAreRead()
    {
        var door = Fn(["BitGet", "DNG_G_Dooropen"],
            new(0, PrepCallK, 1, 0, 2), new(0x10, LoadInt, 3, 0, 0), new(1, Call, 1, 2, 2),
            new(0, Not, 1, 1, 0),
            new(5, And, 1, 1, 0),
            new(0, PrepCallK, 2, 0, 3), new(0x20, LoadInt, 4, 0, 0), new(2, Call, 2, 3, 2),
            new(0, LoadInt, 3, 0, 0), new(3, Ne, 2, 2, 0), new(2, Move, 1, 0, 0),
            new(2, Jz, 1, 0, 0), new(1, PrepCallK, 1, 0, 2), new(1, Call, 255, 2, 1),
            new(0, Return, 255, 0, 0));

        // With 0x10 on, AND jumps past the open; with it off, 0x20 must be on.
        Assert.Equal([["0x20"]], MechanismGate.Opens(door, Needs([0x10, 0x20])));
    }

    // A JCMP, or a test of what an opcode the gate doesn't model wrote, leaves the gate unread rather than wrong.
    [Fact]
    public void AnUnmodelledTestIsUnread()
    {
        var jcmp = Fn(["DNG_G_Dooropen"], new SquirrelInstruction(2, JCmp, 1, 2, 3),
            new(0, PrepCallK, 1, 0, 2), new(1, Call, 255, 2, 1), new(0, Return, 255, 0, 0));
        var unmodelled = Fn(["DNG_G_Dooropen"], new SquirrelInstruction(0, Unmodelled, 1, 2, 0), new(2, Jz, 1, 0, 0),
            new(0, PrepCallK, 1, 0, 2), new(1, Call, 255, 2, 1), new(0, Return, 255, 0, 0));

        Assert.Null(MechanismGate.Opens(jcmp, Needs()));
        Assert.Null(MechanismGate.Opens(unmodelled, Needs()));
    }

    [Fact]
    public void ALockBySideTooManyNeedsOrALoopIsUnread()
    {
        Assert.Null(MechanismGate.Opens(TwoFlagDoor(), Needs([0x2b30, 0x2b32], side: true)));
        Assert.Null(MechanismGate.Opens(TwoFlagDoor(), Needs([.. Enumerable.Range(1, MechanismGate.MaxNeeds + 1)])));
        Assert.Null(MechanismGate.Opens(Fn([], new SquirrelInstruction(-1, Jmp, 0, 0, 0)), Needs()));
    }
}
