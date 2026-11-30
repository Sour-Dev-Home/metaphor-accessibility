using Metaphor.Core.Input;

namespace Metaphor.Core.Tests.Input;

/// <summary>A becomes Enter on name entry (#1106, ADR 0028): one Enter per press of A on the screen, none for a held A,
/// none elsewhere, none without a press.</summary>
[Trait("Category", "Unit")]
public sealed class NameEntryEnterTests
{
    private const int A = NameEntryEnter.A;
    private const int B = 0x2000;

    private bool up = true;
    private bool on = true;
    private long now = 1000;
    private readonly NameEntryEnter enter;

    public NameEntryEnterTests()
    {
        enter = new NameEntryEnter(() => up, () => on, () => now);
    }

    private void Read(int buttons, int pad = 0, bool made = true) => enter.Pad(pad, buttons, made);

    [Fact]
    public void AnAPressOnNameEntryGivesOneEnter()
    {
        Read(A);

        Assert.True(enter.TakeEnter());
        Assert.False(enter.TakeEnter());
    }

    [Fact]
    public void AHeldGivesNoSecondEnter()
    {
        Read(A);
        Assert.True(enter.TakeEnter());

        Read(A);
        Read(A);

        Assert.False(enter.TakeEnter());
    }

    [Fact]
    public void ALetGoAndPressedAgainGivesAnotherEnter()
    {
        Read(A);
        enter.TakeEnter();
        Read(0);

        Read(A);

        Assert.True(enter.TakeEnter());
    }

    [Fact]
    public void NothingIsGivenWithoutAPress()
    {
        Assert.False(enter.TakeEnter());
        Read(B);
        Read(0);
        Assert.False(enter.TakeEnter());
    }

    [Fact]
    public void AElsewhereGivesNothing()
    {
        up = false;

        Read(A);

        Assert.False(enter.TakeEnter());
    }

    [Fact]
    public void AHeldFromAnotherScreenIntoNameEntryGivesNothing()
    {
        up = false;
        Read(A);
        up = true;

        Read(A);

        Assert.False(enter.TakeEnter());
    }

    [Fact]
    public void NothingIsGivenWithTheSettingOff()
    {
        on = false;

        Read(A);

        Assert.False(enter.TakeEnter());
    }

    [Fact]
    public void APressLeftUntakenTooLongIsDropped()
    {
        Read(A);
        now += NameEntryEnter.TakeWithinMilliseconds + 1;

        Assert.False(enter.TakeEnter());
    }

    [Fact]
    public void APressWhoseScreenClosedBeforeTheKeyboardReadIsDropped()
    {
        Read(A);
        up = false;

        Assert.False(enter.TakeEnter());
        up = true;
        Assert.False(enter.TakeEnter());
    }

    [Fact]
    public void AReadNotMadeIsNoPress()
    {
        Read(A, made: false);

        Assert.False(enter.TakeEnter());
    }

    [Fact]
    public void AOnTwoPadsAtOnceGivesOneEnter()
    {
        Read(A, pad: 0);
        Read(A, pad: 1);

        Assert.True(enter.TakeEnter());
        Assert.False(enter.TakeEnter());
    }
}
