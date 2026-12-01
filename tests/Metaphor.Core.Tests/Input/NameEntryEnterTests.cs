using Metaphor.Core.Input;

namespace Metaphor.Core.Tests.Input;

/// <summary>A becomes Enter on name entry (#1106, ADR 0028): one Enter press, held over several reads, per press of A on
/// the screen, none for a held A, none elsewhere, none without a press.</summary>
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

    // The keyboard reads in a row that hand the game Enter, each 4 ms after the last, as in the capture.
    private int HeldReads()
    {
        var reads = 0;
        while (reads <= 10 * NameEntryEnter.HoldReads && enter.TakeEnter())
        {
            reads++;
            now += 4;
        }
        return reads;
    }

    // #1106's capture: an Enter on one read was ignored, a real one held over 22 or more worked.
    [Fact]
    public void AnAPressOnNameEntryHoldsEnterOverAsManyReadsAsARealPressThenLetsGo()
    {
        Read(A);

        Assert.Equal(NameEntryEnter.HoldReads, HeldReads());
        Assert.False(enter.TakeEnter());
        Assert.True(NameEntryEnter.HoldReads > 1);
    }

    [Fact]
    public void AHeldGivesNoSecondEnter()
    {
        Read(A);
        HeldReads();

        Read(A);
        Read(A);

        Assert.False(enter.TakeEnter());
    }

    [Fact]
    public void ALetGoAndPressedAgainGivesAnotherEnter()
    {
        Read(A);
        HeldReads();
        Read(0);

        Read(A);

        Assert.Equal(NameEntryEnter.HoldReads, HeldReads());
    }

    [Fact]
    public void APressDuringTheHoldIsDroppedNotRunOn()
    {
        Read(A);
        Assert.True(enter.TakeEnter());
        Read(0);
        Read(A);

        Assert.Equal(NameEntryEnter.HoldReads - 1, HeldReads());
        Assert.False(enter.TakeEnter());
    }

    [Fact]
    public void APressJustAfterTheHoldsLastReadGetsAReleaseReadBetween()
    {
        Read(A);
        for (var read = 0; read < NameEntryEnter.HoldReads; read++)
        {
            Assert.True(enter.TakeEnter());
        }
        Read(0);
        Read(A);

        Assert.False(enter.TakeEnter());
        Read(0);
        Read(A);
        Assert.Equal(NameEntryEnter.HoldReads, HeldReads());
    }

    [Fact]
    public void TheHoldEndsWhenTheScreenCloses()
    {
        Read(A);
        Assert.True(enter.TakeEnter());

        up = false;
        Assert.False(enter.TakeEnter());
        up = true;
        Assert.False(enter.TakeEnter());
    }

    [Fact]
    public void TheHoldEndsWhenTheSettingIsTurnedOff()
    {
        Read(A);
        Assert.True(enter.TakeEnter());

        on = false;
        Assert.False(enter.TakeEnter());
        on = true;
        Assert.False(enter.TakeEnter());
    }

    [Fact]
    public void TheHoldEndsOnAReadThatDoesNotReachTheGame()
    {
        Read(A);
        Assert.True(enter.TakeEnter());

        Assert.False(enter.TakeEnter(reach: false));
        Assert.False(enter.TakeEnter());
    }

    [Fact]
    public void APressTakenByAReadThatDoesNotReachTheGameIsDropped()
    {
        Read(A);

        Assert.False(enter.TakeEnter(reach: false));
        Assert.False(enter.TakeEnter());
    }

    [Fact]
    public void TheHoldEndsOnceItHasLastedItsLongestHowFewReadsCame()
    {
        Read(A);
        Assert.True(enter.TakeEnter());

        now += NameEntryEnter.HoldWithinMilliseconds + 1;

        Assert.False(enter.TakeEnter());
        Assert.False(enter.TakeEnter());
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

        Assert.Equal(NameEntryEnter.HoldReads, HeldReads());
        Assert.False(enter.TakeEnter());
    }
}
