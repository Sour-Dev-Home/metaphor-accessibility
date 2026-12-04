using Metaphor.Core.Announcements;

namespace Metaphor.Core.Tests.Announcements;

/// <summary>The target name's line (#253): queued behind the speech, never interrupting, and replaced by a newer line
/// while it still waits.</summary>
[Trait("Category", "Unit")]
public sealed class WaitingLineTests : IDisposable
{
    private readonly ManualClock clock = new();
    private readonly RecordingAnnouncer announcer = new();
    private readonly Progress progress = new();
    private readonly WaitingLine line;

    public WaitingLineTests() => line = new WaitingLine(announcer, progress, clock);

    public void Dispose() => line.Dispose();

    private List<string> Said() => [.. announcer.Said.Select(said => said.Text)];

    private void SpeechEnds()
    {
        progress.Speaking = false;
        clock.Advance(PacedBackend.Settle);
        clock.Tick();
    }

    [Fact]
    public void ALineWhileNothingSpeaksIsSaidQueuedNotInterrupting()
    {
        progress.Speaking = false;

        line.Replace("Sword Foe");

        Assert.Equal(["Sword Foe"], Said());
        Assert.False(announcer.Said[0].Interrupt);
        Assert.Null(announcer.Said[0].Kind);
    }

    // #1326: the target name's line is said as its kind, for the speech policy.
    [Fact]
    public void ALineIsSaidAsItsKind()
    {
        progress.Speaking = false;
        using var target = new WaitingLine(announcer, progress, clock, SpeechKind.Target);

        target.Replace("Sword Foe");

        Assert.Equal(SpeechKind.Target, Assert.Single(announcer.Said).Kind);
    }

    [Fact]
    public void ALineWhileSpeechPlaysWaitsForItToEnd()
    {
        progress.Speaking = true;

        line.Replace("Sword Foe");
        Assert.Empty(Said());
        Assert.True(line.IsWaiting);

        SpeechEnds();

        Assert.Equal(["Sword Foe"], Said());
        Assert.False(announcer.Said[0].Interrupt);
        Assert.False(line.IsWaiting);
    }

    [Fact]
    public void ANewerLineReplacesOneStillWaiting()
    {
        progress.Speaking = true;

        line.Replace("Sword Foe");
        line.Replace("Spear Foe");
        line.Replace("Bow Foe");
        SpeechEnds();

        Assert.Equal(["Bow Foe"], Said());
    }

    [Fact]
    public void ALineAlreadySpokenIsNotReplacedByTheNext()
    {
        progress.Speaking = false;
        line.Replace("Sword Foe");
        clock.Advance(PacedBackend.Settle);
        progress.Speaking = true;

        line.Replace("Spear Foe");
        SpeechEnds();

        Assert.Equal(["Sword Foe", "Spear Foe"], Said());
    }

    [Fact]
    public void AppendedLinesGoWithTheLineAndAreDroppedWithIt()
    {
        progress.Speaking = true;
        line.Replace("Sword Foe");
        line.Append("Bow Foe");
        SpeechEnds();
        Assert.Equal(["Sword Foe", "Bow Foe"], Said());

        clock.Advance(PacedBackend.Settle);
        progress.Speaking = true;
        line.Replace("A");
        line.Append("B");
        line.Replace("C");
        SpeechEnds();

        Assert.Equal(["Sword Foe", "Bow Foe", "C"], Said());
    }

    [Fact]
    public void AnAppendedLineWithNothingWaitingIsQueuedAtOnce()
    {
        progress.Speaking = false;
        line.Replace("Sword Foe");
        progress.Speaking = true;

        line.Append("Bow Foe");

        Assert.Equal(["Sword Foe", "Bow Foe"], Said());
    }

    [Fact]
    public void WhenTheSpeechCantTellTheLineIsQueuedAtOnce()
    {
        progress.Speaking = null;

        line.Replace("Sword Foe");
        line.Replace("Spear Foe");

        Assert.Equal(["Sword Foe", "Spear Foe"], Said());
        Assert.All(announcer.Said, said => Assert.False(said.Interrupt));
    }

    // #1448: while the speech policy is on, it does the waiting, so a line goes straight to it: a new line as a move
    // (interrupting, a new set) and an appended one as the next of that set.
    [Fact]
    public void WhilePassingOnEachLineGoesStraightOnAsAMoveOrTheNextOfItsSet()
    {
        progress.Speaking = true;
        using var target = new WaitingLine(announcer, progress, clock, SpeechKind.Target) { PassOn = () => true };

        target.Replace("Spear Foe");
        target.Append("Bow Foe");
        target.Replace("Sword Foe");

        Assert.Equal(["Spear Foe", "Bow Foe", "Sword Foe"], Said());
        Assert.Equal([true, false, true], announcer.Said.Select(said => said.Interrupt));
        Assert.All(announcer.Said, said => Assert.Equal(SpeechKind.Target, said.Kind));
        Assert.NotNull(announcer.Said[0].Set);
        Assert.Same(announcer.Said[0].Set, announcer.Said[1].Set);
        Assert.NotSame(announcer.Said[0].Set, announcer.Said[2].Set);
        Assert.False(target.IsWaiting);
    }

    private sealed class Progress : ISpeechProgress
    {
        public bool? Speaking { get; set; }

        public long Cuts => 0;

        public bool? IsSpeaking() => Speaking;
    }
}
