using Metaphor.Core.Input;
using Metaphor.Core.Messages;

namespace Metaphor.Core.Tests.Input;

/// <summary>The dialogue hold probe (#1512): the first advance press on an open text box is kept from the game for the
/// hold while the mod says "Holding"; a second press or the hold ending lets the next one through; never on a choice,
/// with the menus or F2 open, or with the window closed.</summary>
[Trait("Category", "Unit")]
public sealed class DialogueAdvanceHoldTests
{
    private const int A = DialogueAdvanceHold.A;
    private const int B = 0x2000;
    private const int Enter = 0x0D;
    private const int Space = 0x20;
    private const long Box = 0x1234;

    private long now = 1000;
    private bool excluded;
    private int said;
    private readonly List<string> logged = [];
    private readonly DialogueAdvanceHold hold;

    public DialogueAdvanceHoldTests()
    {
        hold = new DialogueAdvanceHold(3, () => now, () => excluded, () => said++, logged.Add);
    }

    private int Pad(int buttons, long? window = Box, int pad = 0)
    {
        hold.WindowRead(window);
        return hold.Pad(pad, buttons, made: true);
    }

    private IReadOnlyList<int> Keys(params int[] keys)
    {
        hold.WindowRead(Box);
        return hold.Keys(keys);
    }

    [Fact]
    public void TheFirstAOnATextBoxIsKeptAndSaysHolding()
    {
        Pad(0);

        Assert.Equal(0, Pad(A | B) & A);
        Assert.Equal(B, Pad(A | B));
        Assert.Equal(1, said);
        Assert.Contains(logged, line => line.Contains("withheld", StringComparison.Ordinal) &&
            line.Contains("hold=3s", StringComparison.Ordinal) && line.Contains("window=0x1234", StringComparison.Ordinal));
    }

    [Fact]
    public void ASecondPressDuringTheHoldGoesThrough()
    {
        Pad(A);
        Pad(0);
        now += 500;

        Assert.Equal(A, Pad(A));
        Assert.Contains(logged, line => line.Contains("released by=second-press", StringComparison.Ordinal));
        Pad(0);
        Assert.Equal(A, Pad(A));
    }

    [Fact]
    public void TheHoldEndingLetsTheNextPressThroughButNotTheOneStillHeld()
    {
        Pad(A);
        now += 3000;

        Assert.Equal(0, Pad(A));
        Assert.Contains(logged, line => line.Contains("released by=timeout", StringComparison.Ordinal));
        Pad(0);
        Assert.Equal(A, Pad(A));
        Assert.Equal(1, said);
    }

    [Fact]
    public void BeforeTheHoldEndsTheLetGoReadsStayQuiet()
    {
        Pad(A);
        now += 2999;

        Assert.Equal(0, Pad(0));
        Assert.DoesNotContain(logged, line => line.Contains("released", StringComparison.Ordinal));
    }

    [Fact]
    public void AChoiceIsNeverHeld()
    {
        hold.Observe(new ChoiceRequested(0, "prompt", "choice"));

        Assert.Equal(A, Pad(A));
        Assert.Equal(0, said);
    }

    [Fact]
    public void ASelectWindowIsNeverHeld()
    {
        hold.Observe(new SelectRequested(0, "prompt", "choice"));

        Assert.Equal(A, Pad(A));
        Assert.Equal(0, said);
    }

    [Fact]
    public void ALineShownAfterAChoiceIsHeldAgain()
    {
        hold.Observe(new ChoiceRequested(0, "prompt", "choice"));
        Pad(A);
        Pad(0);
        hold.Observe(new LineShown(0, "abcd"));

        Assert.Equal(0, Pad(A));
    }

    [Fact]
    public void AChoiceOpeningDuringAHoldReleasesIt()
    {
        Pad(A);
        Pad(0);
        hold.Observe(new ChoiceRequested(0, "prompt", "choice"));

        Assert.Equal(A, Pad(A));
    }

    [Fact]
    public void NothingIsHeldWhileTheMenusOrF2AreOpen()
    {
        excluded = true;

        Assert.Equal(A, Pad(A));
        Assert.Equal(0, said);
    }

    [Fact]
    public void NothingIsHeldWithTheWindowClosedOrUnread()
    {
        Assert.Equal(A, Pad(A, window: 0));
        Pad(0, window: 0);
        Assert.Equal(A, Pad(A, window: null));
    }

    [Fact]
    public void OnlyOneHoldPerBoxUntilTheNextLine()
    {
        Pad(A);
        now += 3000;
        Pad(0);
        Pad(A);
        Pad(0);

        Assert.Equal(A, Pad(A));
        hold.Observe(new LineShown(0, "abcd"));
        Pad(0);
        Assert.Equal(0, Pad(A));
        Assert.Equal(2, said);
    }

    [Fact]
    public void AWindowThatClosesAndOpensAgainIsHeldAgain()
    {
        Pad(A);
        Pad(0);
        Pad(A);
        Pad(0, window: 0);

        Assert.Equal(0, Pad(A));
    }

    [Fact]
    public void ABoxThatClosesWithNoPressIsLogged()
    {
        Pad(0);
        Pad(0, window: 0);

        Assert.Contains(logged, line => line.Contains("closed with no press", StringComparison.Ordinal));
    }

    [Fact]
    public void ABoxClosedAfterAPressLogsNoAutoAdvance()
    {
        Pad(A);
        Pad(A);
        Pad(0, window: 0);

        Assert.DoesNotContain(logged, line => line.Contains("no press", StringComparison.Ordinal));
    }

    [Fact]
    public void AMirroredPadPressingInTheSameFrameIsOnePress()
    {
        Pad(A, pad: 0);

        Assert.Equal(0, Pad(A, pad: 1));
    }

    [Fact]
    public void EnterAndSpaceAreHeldOnTheKeyboard()
    {
        Assert.Equal([0x41], Keys(Enter, 0x41));
        Assert.Equal([0x41], Keys(Enter, Space, 0x41));
        Keys();
        Assert.Equal([Space], Keys(Space));
    }

    [Fact]
    public void AnAHeldWhenTheBoxOpensIsNotAPress()
    {
        Pad(A, window: 0);

        Assert.Equal(A, Pad(A));
    }

    [Fact]
    public void APressStillHeldWhenAChoiceOpensStaysKeptUntilLetGo()
    {
        Pad(A);
        hold.Observe(new ChoiceRequested(0, "prompt", "choice"));

        Assert.Equal(0, Pad(A));
        Pad(0);
        Assert.Equal(A, Pad(A));
    }

    [Fact]
    public void APressStillHeldWhenTheNextLineShowsStaysKeptUntilLetGo()
    {
        Pad(A);
        hold.Observe(new LineShown(0, "abcd"));

        Assert.Equal(0, Pad(A));
        Assert.Contains(logged, line => line.Contains("released by=next-line", StringComparison.Ordinal));
    }

    [Fact]
    public void TheMenusOpeningDuringAHoldReleaseIt()
    {
        Pad(A);
        Pad(0);
        excluded = true;
        Pad(0);

        Assert.Contains(logged, line => line.Contains("released by=excluded", StringComparison.Ordinal));
        excluded = false;
        Assert.Equal(A, Pad(A));
    }

    [Fact]
    public void ALineShownOnAChoiceBeforeAnyPressKeepsTheChoice()
    {
        hold.Observe(new ChoiceRequested(0, "prompt", "choice"));
        hold.Observe(new LineShown(0, "abcd"));

        Assert.Equal(A, Pad(A));
        Assert.Equal(0, said);
    }

    [Fact]
    public void ANextLineInAnOpenWindowWithNoPressIsLogged()
    {
        Pad(0);
        hold.Observe(new LineShown(0, "abcd"));
        hold.Observe(new LineShown(0, "ef01"));

        Assert.Contains(logged, line => line.Contains("next line with no press", StringComparison.Ordinal) &&
            line.Contains("line=abcd", StringComparison.Ordinal));
    }

    [Fact]
    public void TheFirstLineOfABoxIsNotLoggedAsAutoAdvance()
    {
        hold.Observe(new LineShown(0, "abcd"));
        Pad(0);
        Pad(0, window: 0);
        Pad(0);
        hold.Observe(new LineShown(0, "ef01"));

        Assert.DoesNotContain(logged, line => line.Contains("next line", StringComparison.Ordinal));
    }

    [Fact]
    public void EveryLogLineCarriesTheHoldAndTheBox()
    {
        Pad(A);
        Pad(0);
        Pad(A);

        Assert.All(logged, line => Assert.Matches("hold=3s window=0x1234 line=- choice=no", line));
        Assert.Equal(2, logged.Count);
    }

    [Fact]
    public void APadThatStopsReportingCountsAsLetGo()
    {
        Pad(A, pad: 1);
        hold.WindowRead(Box);
        hold.Pad(1, A, made: false);

        Assert.Equal(A, Pad(A, pad: 0));
    }

    [Theory]
    [InlineData(null, 3)]
    [InlineData("", 3)]
    [InlineData("  5\r\n", 5)]
    [InlineData("abc", 3)]
    [InlineData("0", 3)]
    [InlineData("-2", 3)]
    [InlineData("61", 3)]
    [InlineData("60", 60)]
    public void TheHoldIsTheFilesSecondsElseThree(string? text, int seconds) =>
        Assert.Equal(seconds, DialogueAdvanceHold.Seconds(text));
}
