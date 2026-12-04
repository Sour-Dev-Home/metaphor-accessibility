using Metaphor.Core.Input;
using Metaphor.Core.Menus;

namespace Metaphor.Core.Tests.Input;

/// <summary>Keys a control sends the game (#1502, auto-walk's movement keys with no controller): added to a made
/// keyboard read after the controls, never one already held, never past the game's six slots, and never while the block
/// keeps the keys or the game reported the read as not made.</summary>
[Trait("Category", "Unit")]
public sealed class InputFrameSentKeysTests
{
    private const int W = 0x57;
    private const int A = 0x41;
    private const int D = 0x44;

    private readonly Sender sender = new();

    private InputFrame Frame(IInputBlock? block = null) =>
        new(new Game(), new MenuScreens([]), [sender], null, null, null, block: block);

    [Fact]
    public void AMadeReadGetsTheSentKeysAfterTheHeldOnes()
    {
        sender.ToSend = [W, A];

        Assert.Equal([0x20, W, A], Frame().Keys([0x20]).Keys);
        Assert.Equal([0x20], sender.Held);
    }

    [Fact]
    public void AKeyAlreadyHeldIsNotAddedTwice()
    {
        sender.ToSend = [W, D];

        Assert.Equal([D, W], Frame().Keys([D]).Keys);
    }

    [Fact]
    public void TheSixSlotsAreNeverPassed()
    {
        sender.ToSend = [W, A];

        Assert.Equal([1, 2, 3, 4, 5, W], Frame().Keys([1, 2, 3, 4, 5]).Keys);
    }

    [Fact]
    public void AReadNotMadeGetsNone()
    {
        sender.ToSend = [W];

        Assert.Empty(Frame().Keys([], made: false).Keys);
    }

    [Fact]
    public void WhileTheBlockKeepsTheKeysNoneAreSent()
    {
        sender.ToSend = [W];

        var answer = Frame(new Block()).Keys([]);

        Assert.Empty(answer.Keys);
        Assert.True(answer.Blocked);
    }

    private sealed class Sender : IInputControls, IKeySender
    {
        public IReadOnlyList<int> ToSend { get; set; } = [];

        public IReadOnlyList<int>? Held { get; private set; }

        public int Pad(int pad, int buttons, bool made) => buttons;

        public IReadOnlyList<int> Keys(IReadOnlyList<int> keys) => keys;

        public IReadOnlyList<int> Sent(IReadOnlyList<int> held)
        {
            Held = held;
            return ToSend;
        }
    }

    private sealed class Game : IGameInputState
    {
        public long? DialogueWindow() => null;

        public bool MenusOpen() => false;
    }

    private sealed class Block : IInputBlock
    {
        public bool BlocksPad => true;

        public bool BlocksKeys => true;
    }
}
