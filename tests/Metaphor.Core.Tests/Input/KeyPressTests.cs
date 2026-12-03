using Metaphor.Core.Input;

namespace Metaphor.Core.Tests.Input;

/// <summary>The shared key press (#722): a binding's up-to-down edge across every pad and the keyboard, and how a binding
/// matches what is held, as a chord or alone.</summary>
[Trait("Category", "Unit")]
public sealed class KeyPressTests
{
    private const int Lb = 0x400;
    private const int Down = 0x40;
    private const int A = 0x4000;
    private const int KeyK = 0x4B;
    private const int KeyW = 0x57;

    [Fact]
    public void APressIsTheFirstSourceToHoldItAndHoldingIsNoNewPress()
    {
        var press = new KeyPress();

        Assert.True(press.Update(0, held: true));
        Assert.False(press.Update(0, held: true));
        Assert.True(press.Held);
    }

    [Fact]
    public void ASecondSourceHoldingItWhileTheFirstDoesIsNoNewPress()
    {
        var press = new KeyPress();

        press.Update(0, held: true);

        Assert.False(press.Update(KeyPress.KeyboardSource, held: true));
        Assert.False(press.Update(0, held: false));
        Assert.False(press.Update(0, held: true));
    }

    [Fact]
    public void OnceEverySourceLetsGoTheNextHoldIsAPress()
    {
        var press = new KeyPress();
        press.Update(0, held: true);
        press.Update(1, held: true);

        press.Update(0, held: false);
        press.Update(1, held: false);

        Assert.False(press.Held);
        Assert.True(press.Update(1, held: true));
    }

    [Fact]
    public void AChordMatchHoldsTheBindingWithOtherButtonsButNotPartOfIt()
    {
        var press = new KeyPress(BindingMatch.Chord);

        Assert.True(press.Holds(Lb | Down | A, Lb | Down));
        Assert.False(press.Holds(Lb, Lb | Down));
        Assert.False(press.Holds(Lb | Down, 0));
    }

    [Fact]
    public void AChordMatchHoldsAKeyAmongOthersButNeverAnUnboundKey()
    {
        var press = new KeyPress(BindingMatch.Chord);

        Assert.True(press.Holds([KeyW, KeyK], KeyK));
        Assert.False(press.Holds([KeyW], KeyK));
        Assert.False(press.Holds([0], 0));
    }

    [Fact]
    public void WithTheOptionAZeroSlotHoldsAnUnboundKey()
    {
        var press = new KeyPress { ZeroSlotHoldsUnboundKey = true };

        Assert.True(press.Holds([KeyW, 0], 0));
        Assert.False(press.Holds([KeyW], 0));
    }

    [Fact]
    public void AnAloneMatchHoldsOnlyTheExactButtonsOrTheOnlyKey()
    {
        var press = new KeyPress(BindingMatch.Alone);

        Assert.True(press.Holds(Lb | Down, Lb | Down));
        Assert.False(press.Holds(Lb | Down | A, Lb | Down));
        Assert.False(press.Holds(0, 0));
        Assert.True(press.Holds([KeyK], KeyK));
        Assert.False(press.Holds([KeyW, KeyK], KeyK));
        Assert.False(press.Holds([0], 0));
    }

    [Fact]
    public void AChordIsHeldInFullWithAnyOtherButtons()
    {
        Assert.True(KeyPress.HoldsChord(Lb | A, Lb));
        Assert.False(KeyPress.HoldsChord(A, Lb));
        Assert.False(KeyPress.HoldsChord(A, 0));
    }
}
