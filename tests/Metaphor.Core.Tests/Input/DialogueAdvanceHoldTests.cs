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
    private bool voice;
    private int said;
    private readonly List<string> logged = [];
    private readonly DialogueAdvanceHold hold;

    public DialogueAdvanceHoldTests()
    {
        hold = new DialogueAdvanceHold(3, () => now, () => excluded, () => voice, () => said++, logged.Add);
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
        Assert.Equal(3, logged.Count);
    }

    [Fact]
    public void TheSecondPressReachesTheGameAsTwoPressesWhileItIsHeld()
    {
        // 2026-12-04b: a second press 125-156 ms in was handed on but only finished the box's text, so a third was needed.
        Pad(A);
        Pad(0);
        now += 150;

        Assert.Equal(A, Pad(A));
        Assert.Contains(logged, line => line.Contains("released by=second-press after=150ms passed=1",
            StringComparison.Ordinal));
        Assert.Equal(0, Pad(A));
        Assert.Equal(A, Pad(A));
        Assert.Contains(logged, line => line.Contains("second edge sent", StringComparison.Ordinal));
        Assert.Equal(A, Pad(A));
    }

    [Fact]
    public void NoSecondEdgeOnceTheBoxMovedOn()
    {
        Pad(A);
        Pad(0);
        Pad(A);
        hold.Observe(new LineShown(0, "abcd"));

        Assert.Equal(A, Pad(A));
        Assert.Equal(A, Pad(A));
        Assert.DoesNotContain(logged, line => line.Contains("second edge sent", StringComparison.Ordinal));
    }

    [Fact]
    public void ABoxMovedOnInTheSecondEdgesGapKeepsThePressUntilLetGo()
    {
        Pad(A);
        Pad(0);
        Pad(A);
        Pad(A);
        hold.Observe(new LineShown(0, "abcd"));

        Assert.Equal(0, Pad(A));
        Assert.Equal(0, Pad(A));
        Assert.Contains(logged, line => line.Contains("second edge skipped", StringComparison.Ordinal));
        Pad(0);
        Assert.Equal(0, Pad(A));
        Assert.Contains(logged, line => line.Contains("withheld", StringComparison.Ordinal) &&
            line.Contains("line=abcd", StringComparison.Ordinal));
    }

    [Fact]
    public void AMirroredPadIsKeptThroughTheSecondEdgesGap()
    {
        Pad(A);
        Pad(0);
        Pad(0, pad: 1);
        Assert.Equal(A, Pad(A));
        Assert.Equal(A, Pad(A, pad: 1));

        Assert.Equal(0, Pad(A));
        Assert.Equal(0, Pad(A, pad: 1));
        Assert.Equal(A, Pad(A));
        Assert.Equal(A, Pad(A, pad: 1));
    }

    [Fact]
    public void AWindowClosedAndOpenedBetweenReadsSendsNoSecondEdge()
    {
        Pad(A);
        Pad(0);
        Pad(A);
        Pad(A);
        hold.WindowRead(0);

        Assert.Equal(0, Pad(A));
        Assert.Contains(logged, line => line.Contains("second edge skipped", StringComparison.Ordinal));
    }

    [Fact]
    public void ASecondPressLetGoBeforeTheGapSendsNoSecondEdge()
    {
        Pad(A);
        Pad(0);
        Pad(A);
        Pad(0);

        Assert.Equal(A, Pad(A));
        Assert.Equal(A, Pad(A));
    }

    [Fact]
    public void AnUnvoicedBoxSaysTheTestLineAtThePress()
    {
        Pad(A);

        Assert.Equal(1, said);
        Assert.Contains(logged, line => line.Contains("said by=no-voice wait=0ms", StringComparison.Ordinal));
    }

    [Fact]
    public void TheTestLineWaitsForTheVoiceAndTheHoldRunsFromIt()
    {
        voice = true;
        Assert.Equal(0, Pad(A));
        now += 2000;
        Pad(0);
        Assert.Equal(0, said);

        voice = false;
        Pad(0);
        Assert.Equal(1, said);
        Assert.Contains(logged, line => line.Contains("said by=voice-end wait=2000ms", StringComparison.Ordinal));
        now += 2999;
        Pad(0);
        Assert.DoesNotContain(logged, line => line.Contains("released", StringComparison.Ordinal));
        now += 1;
        Pad(0);
        Assert.Contains(logged, line => line.Contains("released by=timeout after=5000ms", StringComparison.Ordinal));
    }

    [Fact]
    public void TheVoiceWaitIsCapped()
    {
        voice = true;
        Pad(A);
        now += DialogueAdvanceHold.VoiceWaitCapMilliseconds - 1;
        Pad(0);
        Assert.Equal(0, said);

        now += 1;
        Pad(0);
        Assert.Equal(1, said);
        Assert.Contains(logged, line => line.Contains("said by=cap", StringComparison.Ordinal));
    }

    [Fact]
    public void ASecondPressDuringTheVoiceReleasesWithNoTestLine()
    {
        voice = true;
        Pad(A);
        Pad(0);

        Assert.Equal(A, Pad(A));
        Assert.Equal(0, said);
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
