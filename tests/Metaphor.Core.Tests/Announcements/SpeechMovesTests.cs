using Metaphor.Core.Announcements;

namespace Metaphor.Core.Tests.Announcements;

/// <summary>When <see cref="SwitchingAnnouncer"/> leaves a screen reader, how it comes back, and what it says and logs
/// about it (#1331). Probes run where the test queues them, so nothing races a thread.</summary>
[Trait("Category", "Unit")]
public sealed class SpeechMovesTests : IDisposable
{
    private const int Internal = 9; // PRISM_ERROR_INTERNAL: NVDA's RPC failing

    private readonly ManualClock clock = new();
    private readonly List<string> log = [];
    private readonly List<Action> queued = [];
    private readonly FakeSpeechBackend oneCore = new("OneCore");
    private readonly FakeSpeechBackend nvda = new("NVDA");
    private FakeSpeechBackend? running; // The screen reader findScreenReader would start, if any.
    private int probes;

    private SwitchingAnnouncer Start() => new(nvda, oneCore, Find, log.Add, clock, queued.Add);

    private FakeSpeechBackend? Find()
    {
        probes++;
        return running?.FreshCopy();
    }

    private void RunQueued()
    {
        var work = queued.ToList();
        queued.Clear();
        work.ForEach(probe => probe());
    }

    private void Say(SwitchingAnnouncer speech, string text, TimeSpan after)
    {
        clock.Advance(after);
        speech.Announce(new Announcement(text, Interrupt: false));
        RunQueued();
    }

    /// <summary>Starts on NVDA, then NVDA quits and two probes ConfirmInterval apart find nothing.</summary>
    private SwitchingAnnouncer MovedToTheFallback()
    {
        var speech = Start();
        nvda.Status = Internal;
        Say(speech, "gone", SwitchingAnnouncer.ProbeInterval);
        Say(speech, "confirmed", SwitchingAnnouncer.ConfirmInterval);
        Assert.Equal("OneCore", speech.BackendName);
        return speech;
    }

    public void Dispose()
    {
        oneCore.Dispose();
        nvda.Dispose();
        running?.Dispose();
    }

    [Fact]
    public void AFailedLineWhoseOneProbeFindsNoReaderKeepsTheReader()
    {
        var speech = Start();
        nvda.Status = Internal; // The line and the probe fail together, as at 1571832 ms on 2026-12-01d (cause not logged).
        Say(speech, "one", SwitchingAnnouncer.ProbeInterval);
        nvda.Status = 0;

        Say(speech, "two", SwitchingAnnouncer.ConfirmInterval);
        Say(speech, "three", SwitchingAnnouncer.ProbeInterval);

        Assert.Equal("NVDA", speech.BackendName);
        Assert.Equal(["one", "two", "three"], nvda.Said);
        Assert.Empty(oneCore.Said);
        Assert.False(nvda.Disposed);
        Assert.Equal(1, probes); // A line said again shows NVDA is there: no confirming probe.
    }

    [Fact]
    public void ABrailleOnlyFailureWithTheReaderStillAnsweringIsTakenAsSaid()
    {
        var speech = Start();
        running = new FakeSpeechBackend("NVDA");
        nvda.OutputStatus = Internal; // Spoken, then braille failed.

        Say(speech, "one", SwitchingAnnouncer.ProbeInterval);
        Say(speech, "two", SwitchingAnnouncer.ConfirmInterval);

        Assert.Equal("NVDA", speech.BackendName);
        Assert.Empty(oneCore.Said);
        Assert.Equal(["two"], running.Copies.Single().Said); // Not "one" again, and no notice.
        Assert.DoesNotContain(log, line => line.StartsWith("speech: ", StringComparison.Ordinal));
    }

    [Fact]
    public void AReaderGoneOnTwoProbesMovesToTheWindowsVoiceAndSaysSoOnce()
    {
        var speech = MovedToTheFallback();
        Say(speech, "after", SwitchingAnnouncer.ConfirmInterval);

        Assert.Equal(["Speech moved to the Windows voice", "confirmed", "after"], oneCore.Said);
        Assert.Equal(1, log.Count(line => line == "speech: OneCore"));
    }

    [Fact]
    public void NvdaAnsweringAgainMovesBackAndSaysItIsBack()
    {
        var speech = MovedToTheFallback();
        running = new FakeSpeechBackend("NVDA");

        Say(speech, "on OneCore", SwitchingAnnouncer.ProbeInterval); // Said, then its probe finds NVDA.
        Say(speech, "on NVDA", TimeSpan.Zero);

        Assert.Equal("NVDA", speech.BackendName);
        Assert.Equal(["Speech is back on NVDA", "on NVDA"], running.Copies.Single().Said);
        Assert.Contains("speech: NVDA", log);
    }

    // #1413: every stop is logged with its cause, so a cut line in a session can be traced.
    [Fact]
    public void TheStopOfTheFallbackOnAMoveBackIsLogged()
    {
        var speech = MovedToTheFallback();
        running = new FakeSpeechBackend("NVDA");

        Say(speech, "on OneCore", SwitchingAnnouncer.ProbeInterval);

        Assert.Equal(1, oneCore.Stops);
        Assert.Single(log, line => line == "stop: backend switch, OneCore to NVDA");
    }

    [Fact]
    public void ProbingGoesOnWhileOnTheFallbackUntilNvdaAnswers()
    {
        var speech = MovedToTheFallback();
        var before = probes;

        for (var i = 0; i < 20; i++)
        {
            Say(speech, "line", SwitchingAnnouncer.ProbeInterval);
        }
        Assert.Equal(before + 20, probes);

        running = new FakeSpeechBackend("NVDA");
        Say(speech, "line", SwitchingAnnouncer.ProbeInterval);
        Assert.Equal("NVDA", speech.BackendName);
    }

    [Fact]
    public void AProbeThatNeverAnswersIsReplacedAfterTheTimeout()
    {
        var speech = MovedToTheFallback();
        clock.Advance(SwitchingAnnouncer.ProbeInterval);
        speech.Announce(new Announcement("stuck", Interrupt: false));
        var stuck = queued.Single();
        queued.Clear(); // Its RPC call never returns.

        Say(speech, "waiting", SwitchingAnnouncer.ProbeInterval);
        Assert.Equal("OneCore", speech.BackendName); // Not yet: one probe at a time.

        running = new FakeSpeechBackend("NVDA");
        Say(speech, "again", SwitchingAnnouncer.ProbeTimeout);
        stuck(); // Answers at last, after the newer probe: its reader is released, not used.

        Assert.Equal("NVDA", speech.BackendName);
        Assert.Same(running.Copies[0], CurrentReader(speech, running));
        Assert.True(running.Copies[1].Disposed);
    }

    [Fact]
    public void WithTheNoticesOffAMoveIsSilent()
    {
        var speech = Start();
        speech.SaysMoves = () => false;
        nvda.Status = Internal;
        Say(speech, "gone", SwitchingAnnouncer.ProbeInterval);
        Say(speech, "confirmed", SwitchingAnnouncer.ConfirmInterval);

        Assert.Equal(["confirmed"], oneCore.Said);
    }

    [Fact]
    public void TheLogHasEachFailedCallsResultAndEachProbesAnswer()
    {
        var speech = Start();
        nvda.Status = Internal;

        Say(speech, "gone", SwitchingAnnouncer.ProbeInterval);
        Say(speech, "confirmed", SwitchingAnnouncer.ConfirmInterval);

        Assert.Equal(
        [
            "probe: no screen reader after 1 failed line (NVDA output returned 9); keeping NVDA until a second probe",
            "probe: no screen reader after 1 failed line (NVDA output returned 9)",
            "speech: OneCore",
        ], log);
    }

    [Fact]
    public void ARepeatedAnswerIsLoggedOnceSoALongStayDoesNotFillTheLog()
    {
        var speech = MovedToTheFallback();
        for (var i = 0; i < 20; i++)
        {
            Say(speech, "fallback", SwitchingAnnouncer.ProbeInterval);
        }
        running = new FakeSpeechBackend("NVDA") { OutputStatus = Internal }; // Braille fails on every line.
        for (var i = 0; i < 20; i++)
        {
            Say(speech, "braille", SwitchingAnnouncer.ProbeInterval);
        }

        // Two misses and the move, NVDA found, the Windows voice's stop (#1413) and the move back, its first braille
        // failure.
        Assert.Equal(7, log.Count);
    }

    /// <summary>The fresh reader the announcer speaks on: the copy whose Said grows with the next line.</summary>
    private static FakeSpeechBackend CurrentReader(SwitchingAnnouncer speech, FakeSpeechBackend reader)
    {
        speech.Announce(new Announcement("which", Interrupt: false));
        return reader.Copies.Single(copy => copy.Said.LastOrDefault() == "which");
    }
}
