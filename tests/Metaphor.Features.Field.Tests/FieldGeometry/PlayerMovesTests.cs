using Metaphor.FieldGeometry;

namespace Metaphor.Features.Field.Tests.FieldGeometry;

/// <summary>The volumes whose script moves the player to an arrival of their own map (#2229), also through a helper of
/// the script that passes its parameter on to the move (#2438: the side dungeons' stairs and warps call
/// <c>stair_QuestDungeon(position, ...)</c> or a warp helper of their own). Made-up functions only, never the game's.
/// </summary>
[Trait("Category", "Unit")]
public sealed class PlayerMovesTests
{
    private const byte LoadInt = 2, Call = 6, PrepCallK = 8, Move = 10;

    // A helper with parameters (this, position, way) whose move call takes the position, moved in unchanged:
    // the closure in register 3, this in 4, the argument in 5.
    private static SquirrelFunction Helper(string name, string move, byte from = 1, bool overwritten = false) =>
        new(name, [move], [
            .. overwritten ? new SquirrelInstruction[] { new(7, LoadInt, 1, 0, 0) } : [],
            new(0, PrepCallK, 3, 0, 4),
            new(from, Move, 5, 0, 0),
            new(3, Call, 6, 4, 2),
        ], Parameters: 3);

    // A volume's function that calls callee with integer constants (null for a register load).
    private static SquirrelFunction Caller(string name, string callee, params long?[] args) =>
        new(name, [callee], [
            new(0, PrepCallK, 2, 0, 3),
            .. args.Select((arg, i) => arg is { } n
                ? new SquirrelInstruction((int)n, LoadInt, (byte)(4 + i), 0, 0)
                : new SquirrelInstruction(1, Move, (byte)(4 + i), 0, 0)),
            new(2, Call, 0, 3, (byte)(args.Length + 1)),
        ]);

    [Fact]
    public void AStairThatCallsAHelperPassingItsPositionOnMovesThePlayerThere()
    {
        var moves = FieldGeometryBuilder.PlayerMoves([
            Helper("stair_Helper", "FldSetPlayerPos"),
            Helper("warp_Helper", "FldPlayerSetPos"),
            Caller("c000_stair", "stair_Helper", 3, 0),
            Caller("c001_warp", "warp_Helper", 2),
            Caller("c002_stair", "stair_Helper", null, 0),
        ]);

        Assert.Equal(3, moves["c000_stair"]);
        Assert.Equal(2, moves["c001_warp"]);
        // The position is a variable: no move is read.
        Assert.False(moves.ContainsKey("c002_stair"));
        // A helper itself moves to no constant arrival.
        Assert.False(moves.ContainsKey("stair_Helper"));
    }

    [Fact]
    public void AHelperWhoseMoveTakesNoUnchangedParameterIsNone()
    {
        var moves = FieldGeometryBuilder.PlayerMoves([
            Helper("way_Helper", "FldSetPlayerPos", from: 2),
            Helper("changed_Helper", "FldSetPlayerPos", overwritten: true),
            Helper("other_Helper", "FldPlayerSetDir"),
            Caller("c000_stair", "way_Helper", 3, 0),
            Caller("c001_stair", "changed_Helper", 3, 0),
            Caller("c002_stair", "other_Helper", 3, 0),
        ]);

        // way_Helper moves to its second parameter, which c000 passes as 0.
        Assert.Equal(0, moves["c000_stair"]);
        Assert.False(moves.ContainsKey("c001_stair"));
        Assert.False(moves.ContainsKey("c002_stair"));
    }

    [Fact]
    public void ADirectMoveStillCountsAndAFunctionCallingTwoHelpersIsNone()
    {
        var both = new SquirrelFunction("c003_both", ["stair_Helper"], [
            new(0, PrepCallK, 2, 0, 3), new(3, LoadInt, 4, 0, 0), new(2, Call, 0, 3, 2),
            new(0, PrepCallK, 2, 0, 3), new(5, LoadInt, 4, 0, 0), new(2, Call, 0, 3, 2),
        ]);
        var moves = FieldGeometryBuilder.PlayerMoves([
            Helper("stair_Helper", "FldSetPlayerPos"),
            Caller("Col_CorridorToEngine", "FldPlayerSetPos", 6),
            both,
        ]);

        Assert.Equal(6, moves["Col_CorridorToEngine"]);
        Assert.False(moves.ContainsKey("c003_both"));
    }
}
