using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Menus;

namespace Metaphor.Features.Field.Tests;

/// <summary>Slow walk (#957): while LB and A are held in free roam, the player's own left stick is handed on scaled
/// down; the right stick, a stick at rest and every read without the chord, out of free roam or with the setting off
/// pass as read. The settings menu's block (#754) is the frame's, tested in InputFrameTests.</summary>
[Trait("Category", "Unit")]
public sealed class SlowWalkTests
{
    private const int LB = 0x0400;
    private const int A = 0x4000;
    private const int Y = 0x1000;

    private readonly RoamField field = new();
    private bool enabled = true;
    private int percent = 50;
    private readonly SlowWalk walk;

    public SlowWalkTests()
    {
        walk = new SlowWalk(field, () => enabled, () => new SlowWalkBindings(LB, A), () => percent);
    }

    private static PadSticks Pushed(int x, int y) => PadSticks.Rest with { LeftX = x, LeftY = y };

    [Theory]
    [InlineData(255, 128, 50, 192, 128)]
    [InlineData(0, 128, 50, 64, 128)]
    [InlineData(128, 1, 50, 128, 64)]
    [InlineData(255, 0, 40, 179, 77)]
    [InlineData(200, 100, 100, 200, 100)]
    public void WhileTheChordIsHeldTheLeftStickIsScaledTowardTheCentre(int x, int y, int scale, int toX, int toY)
    {
        percent = scale;

        Assert.Equal(Pushed(toX, toY), walk.Sticks(0, LB | A, Pushed(x, y)));
    }

    [Fact]
    public void TheRightStickPassesAsRead()
    {
        var read = new PadSticks(255, 0, 255, 128);

        Assert.Equal(read with { LeftX = 192 }, walk.Sticks(0, LB | A, read));
    }

    [Theory]
    [InlineData(-50, 128)]
    [InlineData(0, 128)]
    [InlineData(500, 255)]
    public void TheScaleIsKeptWithinTheStick(int scale, int toX)
    {
        percent = scale;

        var handed = walk.Sticks(0, LB | A, Pushed(255, 128));

        Assert.Equal(Pushed(toX, 128), handed);
        Assert.InRange(handed.LeftX, 0, 255);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(LB)]
    [InlineData(A)]
    [InlineData(LB | Y)]
    public void WithoutTheWholeChordTheStickPassesAsRead(int buttons)
    {
        Assert.Equal(Pushed(255, 0), walk.Sticks(0, buttons, Pushed(255, 0)));
    }

    [Fact]
    public void LettingGoStopsItAtOnce()
    {
        Assert.Equal(Pushed(192, 128), walk.Sticks(0, LB | A, Pushed(255, 128)));

        Assert.Equal(Pushed(255, 128), walk.Sticks(0, LB, Pushed(255, 128)));
    }

    [Fact]
    public void OutOfFreeRoamOrSwitchedOffItDoesNothing()
    {
        field.Roaming = false;
        Assert.Equal(Pushed(255, 128), walk.Sticks(0, LB | A, Pushed(255, 128)));
        Assert.Equal(LB | A, walk.Pad(0, LB | A, made: true));

        field.Roaming = true;
        enabled = false;
        Assert.Equal(Pushed(255, 128), walk.Sticks(0, LB | A, Pushed(255, 128)));
        Assert.Equal(LB | A, walk.Pad(0, LB | A, made: true));
    }

    [Fact]
    public void TheChordsAIsKeptFromTheGameUntilLetGo()
    {
        Assert.Equal(LB, walk.Pad(0, LB | A, made: true));
        // LB let go first: A, still held, must not reach the game as a press.
        Assert.Equal(0, walk.Pad(0, A, made: true));
        Assert.Equal(0, walk.Pad(0, 0, made: true));
        // A pressed on its own afterwards is the game's.
        Assert.Equal(A, walk.Pad(0, A, made: true));
    }

    [Fact]
    public void AReadNotMadeIsHandedOnAsRead()
    {
        Assert.Equal(LB | A, walk.Pad(0, LB | A, made: false));
    }

    [Fact]
    public void ItTakesNoKeys()
    {
        int[] keys = [0x41, 0x57];

        Assert.Same(keys, walk.Keys(keys));
    }

    [Fact]
    public void WhileTheSettingsMenuBlocksThePadTheGameGetsTheStickAsRead()
    {
        var block = new Block { BlocksPad = true };
        var frame = new InputFrame(new NoState(), new MenuScreens([]), [walk], null, null, null, block: block);

        Assert.Equal(0, frame.Pad(0, LB | A, made: true).Buttons);
        Assert.Equal(Pushed(255, 128), frame.Sticks(0, LB | A, Pushed(255, 128), made: true));

        block.BlocksPad = false;
        Assert.Equal(Pushed(192, 128), frame.Sticks(0, LB | A, Pushed(255, 128), made: true));
    }

    [Fact]
    public void AutoWalkStopsOnTheChordSoOnlyThePlayersStickIsShrunk()
    {
        var auto = new AutoWalk(
            field, () => 0, new RecordingAnnouncer(), () => true, () => new WalkBindings(0x48, LB, Y));
        var frame = new InputFrame(new NoState(), new MenuScreens([]), [auto, walk], null, null, null);
        frame.Keys([0x48]);
        frame.Keys([]);
        Assert.True(auto.Walking);

        frame.Pad(0, LB | A, made: true);

        Assert.False(auto.Walking);
        Assert.Equal(PadSticks.Rest, frame.Sticks(0, LB | A, PadSticks.Rest, made: true));
    }

    [Fact]
    public void ASlowButtonThatIsAlsoTheHoldButtonMakesNoChord()
    {
        var same = new SlowWalk(field, () => true, () => new SlowWalkBindings(LB, LB), () => 50);

        Assert.Equal(Pushed(255, 128), same.Sticks(0, LB, Pushed(255, 128)));
        Assert.Equal(LB, same.Pad(0, LB, made: true));
    }

    private sealed class Block : IInputBlock
    {
        public bool BlocksPad { get; set; }

        public bool BlocksKeys => false;
    }

    private sealed class NoState : IGameInputState
    {
        public long? DialogueWindow() => null;

        public bool MenusOpen() => false;
    }

    private sealed class RoamField : IFieldReads
    {
        public bool Roaming { get; set; } = true;

        public bool InFreeRoam() => Roaming;

        public FieldView? Read() => null;

        public int? MapId() => 1;

        public FieldPose? ReadPose() => null;
    }
}
