using Metaphor.Core.Announcements;

namespace Metaphor.Core.Tests.Announcements;

/// <summary>Moving to a screen reader started after the game, and back when it quits (#527). Probes run where the test
/// queues them, so nothing races a thread.</summary>
[Trait("Category", "Unit")]
public sealed class SwitchingAnnouncerTests : IDisposable
{
    private const int Internal = 9; // PRISM_ERROR_INTERNAL: NVDA's RPC failing

    private readonly ManualClock clock = new();
    private readonly List<string> log = [];
    private readonly List<Action> queued = [];
    private readonly FakeSpeechBackend oneCore = new("OneCore");
    private FakeSpeechBackend? running; // The screen reader findScreenReader would start, if any.
    private int probes;

    private SwitchingAnnouncer Start(ISpeechBackend? screenReader, ISpeechBackend? fallback) =>
        new(screenReader, fallback, Find, log.Add, clock, queued.Add);

    /// <summary>The log's changes of backend, without the probe diagnostics (#1331).</summary>
    private List<string> Moves() =>
        log.Where(line => line.StartsWith("speech: ", StringComparison.Ordinal) || line == SwitchingAnnouncer.NoBackend)
            .ToList();

    /// <summary>A reader that has quit is confirmed gone by a second probe (#1331): the line after a confirming wait.
    /// </summary>
    private void ConfirmGone(SwitchingAnnouncer speech, string line)
    {
        clock.Advance(SwitchingAnnouncer.ConfirmInterval);
        speech.Announce(Line(line));
        RunQueued();
    }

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

    private static Announcement Line(string text) => new(text, Interrupt: false);

    public void Dispose()
    {
        oneCore.Dispose();
        running?.Dispose();
    }

    [Fact]
    public void IsSpeakingIsTheCurrentBackendsAnswerAndNullWhereItCannotTell()
    {
        var speech = Start(null, oneCore);
        Assert.Null(speech.IsSpeaking()); // OneCore's fake can't tell by default

        oneCore.Speaking = true;
        Assert.True(speech.IsSpeaking());
        oneCore.Speaking = false;
        Assert.False(speech.IsSpeaking());
        oneCore.Throws = true;
        Assert.Null(speech.IsSpeaking());
        Assert.Null(Start(null, null).IsSpeaking());
    }

    [Fact]
    public void OnOneCoreABurstOfQueuedLinesIsSaidInOrderEachAfterTheLineBefore()
    {
        var speech = Start(null, oneCore);
        oneCore.Speaking = false;
        string[] burst = ["results", "Strohl", "Heismay", "Eupha", "Basilio"];
        foreach (var line in burst)
        {
            speech.Announce(Line(line));
            oneCore.Speaking = true;
        }
        Assert.Equal(["results"], oneCore.Said);

        for (var i = 1; i < burst.Length; i++)
        {
            clock.Advance(PacedBackend.Settle);
            oneCore.Speaking = false;
            clock.Tick();
            oneCore.Speaking = true;
        }

        Assert.Equal(burst, oneCore.Said);
    }

    [Fact]
    public void MovingFromOneCoreToAScreenReaderDropsTheLinesOneCoreHeld()
    {
        var speech = Start(null, oneCore);
        oneCore.Speaking = false;
        speech.Announce(Line("first"));
        oneCore.Speaking = true;
        speech.Announce(Line("held"));

        running = new FakeSpeechBackend("NVDA");
        clock.Advance(SwitchingAnnouncer.ProbeInterval);
        speech.Announce(Line("probe"));
        RunQueued();
        oneCore.Speaking = false;
        clock.Tick();

        Assert.Equal("NVDA", speech.BackendName);
        Assert.Equal(["first"], oneCore.Said);
    }

    [Fact]
    public void AnInterruptingLineAStopAndASwitchEachCountACutAndAQueuedLineDoesNot()
    {
        var speech = Start(null, oneCore);
        speech.Announce(Line("queued"));
        Assert.Equal(0, speech.Cuts);

        speech.Announce(new Announcement("now", Interrupt: true));
        speech.StopSpeaking();
        Assert.Equal(2, speech.Cuts);

        running = new FakeSpeechBackend("NVDA");
        clock.Advance(SwitchingAnnouncer.ProbeInterval);
        speech.Announce(Line("probe"));
        RunQueued();
        Assert.Equal("NVDA", speech.BackendName);
        Assert.Equal(3, speech.Cuts);
    }

    [Fact]
    public void ScreenReaderStartedLaterGetsTheNextLineAndTheSwitchIsLoggedOnce()
    {
        var speech = Start(null, oneCore);
        speech.Announce(Line("one"));
        running = new FakeSpeechBackend("NVDA");
        clock.Advance(SwitchingAnnouncer.ProbeInterval);

        speech.Announce(Line("two")); // Said on OneCore, then a probe is queued.
        RunQueued();
        speech.Announce(Line("three"));
        clock.Advance(SwitchingAnnouncer.ProbeInterval);
        speech.Announce(Line("four"));

        Assert.Equal(["one", "two"], oneCore.Said);
        Assert.Equal(["Speech moved to NVDA", "three", "four"], running.Copies.Single().Said);
        Assert.Equal(["speech: NVDA"], Moves());
        Assert.Equal("NVDA", speech.BackendName);
        Assert.Empty(queued); // Healthy on a screen reader: no more probes.
    }

    [Fact]
    public void ScreenReaderQuittingMovesBackToTheFallbackAndSaysTheFailedLineThere()
    {
        var nvda = new FakeSpeechBackend("NVDA");
        var speech = Start(nvda, oneCore);
        speech.Announce(Line("one"));
        nvda.Status = Internal; // NVDA quit.
        clock.Advance(SwitchingAnnouncer.ProbeInterval);

        speech.Announce(Line("two"));
        RunQueued(); // One probe finds nothing: not yet gone.
        ConfirmGone(speech, "three");
        speech.Announce(Line("four"));

        Assert.Equal(["one", "two", "three"], nvda.Said);
        Assert.Equal(["Speech moved to the Windows voice", "three", "four"], oneCore.Said);
        Assert.Equal(["speech: OneCore"], Moves());
        Assert.True(nvda.Disposed);
        Assert.False(oneCore.Disposed);
    }

    // #1331, 2026-12-01e: the notice was neither heard nor in the transcript.
    [Fact]
    public void TheMoveToTheWindowsVoiceIsNoticedAndHeardWholeBeforeTheFailedLineAndAPress()
    {
        var nvda = new FakeSpeechBackend("NVDA");
        var speech = Start(nvda, oneCore);
        var noticed = new List<string>();
        speech.Noticed = notice => noticed.Add(notice.Text);
        oneCore.Speaking = false;
        nvda.Status = Internal; // NVDA quit.
        clock.Advance(SwitchingAnnouncer.ProbeInterval);
        speech.Announce(Line("two"));
        RunQueued();
        clock.Advance(SwitchingAnnouncer.ConfirmInterval);
        speech.Announce(new Announcement("Menu, Equipment, 3 of 9", Interrupt: true));
        oneCore.Speaking = true; // From here on, OneCore is saying the notice.

        RunQueued();
        speech.StopSpeaking();
        speech.Announce(new Announcement("Party, 4 of 9", Interrupt: true));

        Assert.Equal(["Speech moved to the Windows voice"], noticed);
        Assert.Equal(["Speech moved to the Windows voice"], oneCore.Said);
        Assert.Equal(0, oneCore.Stops);
        clock.Advance(PacedBackend.Settle);
        oneCore.Speaking = false;
        clock.Tick();
        Assert.Equal(["Speech moved to the Windows voice", "Party, 4 of 9"], oneCore.Said);
    }

    // #1331, 2026-12-01e: the Windows voice and NVDA talked over each other on the move back.
    [Fact]
    public void MovingFromTheWindowsVoiceToAScreenReaderStopsTheWindowsVoice()
    {
        var speech = Start(null, oneCore);
        speech.Announce(Line("first"));

        running = new FakeSpeechBackend("NVDA");
        clock.Advance(SwitchingAnnouncer.ProbeInterval);
        speech.Announce(Line("probe"));
        RunQueued();

        Assert.Equal("NVDA", speech.BackendName);
        Assert.Equal(1, oneCore.Stops);
    }

    [Fact]
    public void TheWindowsVoiceThrowingOnItsStopStillMovesToTheScreenReader()
    {
        var speech = Start(null, oneCore);
        running = new FakeSpeechBackend("NVDA");
        clock.Advance(SwitchingAnnouncer.ProbeInterval);
        speech.Announce(Line("probe"));
        oneCore.Throws = true;

        RunQueued();

        Assert.Equal("NVDA", speech.BackendName);
        Assert.False(running.Copies[0].Disposed);
    }

    [Fact]
    public void FailedLineOnAReaderStillRunningIsNotSaidTwice()
    {
        var nvda = new FakeSpeechBackend("NVDA") { Status = Internal }; // Spoken, then braille failed.
        running = new FakeSpeechBackend("NVDA");
        var speech = Start(nvda, oneCore);
        clock.Advance(SwitchingAnnouncer.ProbeInterval);

        speech.Announce(Line("one"));
        RunQueued();
        speech.Announce(Line("two"));

        Assert.Empty(oneCore.Said);
        Assert.Equal(["two"], running.Copies.Single().Said); // A fresh connection, without "one" again or a notice.
        Assert.Empty(Moves());
        Assert.True(nvda.Disposed);
    }

    [Fact]
    public void ProbesAtMostOncePerIntervalWhileOnTheFallback()
    {
        var speech = Start(null, oneCore);

        for (var i = 0; i < 10; i++)
        {
            speech.Announce(Line("line"));
            RunQueued();
        }
        Assert.Equal(0, probes); // The caller probed at start.

        clock.Advance(SwitchingAnnouncer.ProbeInterval);
        for (var i = 0; i < 10; i++)
        {
            speech.Announce(Line("line"));
            RunQueued();
        }
        Assert.Equal(1, probes);
        Assert.Equal(20, oneCore.Said.Count);
    }

    [Fact]
    public void NeverProbesTwiceAtOnce()
    {
        var speech = Start(null, oneCore);
        clock.Advance(SwitchingAnnouncer.ProbeInterval);

        speech.Announce(Line("one"));
        clock.Advance(SwitchingAnnouncer.ProbeInterval);
        speech.Announce(Line("two"));

        Assert.Single(queued);
    }

    [Fact]
    public void ProbesNeverRunOnTheSpeakingThread()
    {
        var speech = Start(null, oneCore);
        running = new FakeSpeechBackend("NVDA");
        clock.Advance(SwitchingAnnouncer.ProbeInterval);

        speech.Announce(Line("one"));

        Assert.Equal(0, probes);
        Assert.Single(queued);
    }

    [Fact]
    public void WithNothingAtLoadAScreenReaderStartedLaterIsUsed()
    {
        var speech = Start(null, null);
        Assert.Null(speech.BackendName);
        running = new FakeSpeechBackend("NVDA");
        clock.Advance(SwitchingAnnouncer.ProbeInterval);

        speech.Announce(Line("one")); // Nothing to say it on, so it waits for the switch.
        RunQueued();
        speech.Announce(Line("two"));

        Assert.Equal(["Speech moved to NVDA", "one", "two"], running.Copies.Single().Said);
        Assert.Equal(["speech: NVDA"], Moves());
    }

    [Fact]
    public void ScreenReaderQuittingWithNoFallbackLogsThatNothingSpeaks()
    {
        var nvda = new FakeSpeechBackend("NVDA") { Status = Internal };
        var speech = Start(nvda, null);
        clock.Advance(SwitchingAnnouncer.ProbeInterval);

        speech.Announce(Line("one"));
        RunQueued();
        ConfirmGone(speech, "two");

        Assert.Null(speech.BackendName);
        Assert.Equal([SwitchingAnnouncer.NoBackend], Moves());
    }

    [Fact]
    public void NoExceptionEscapes()
    {
        var broken = new FakeSpeechBackend("NVDA") { Throws = true };
        var speech = new SwitchingAnnouncer(
            broken, oneCore, () => throw new InvalidOperationException(), _ => throw new InvalidOperationException(),
            clock, probe => probe());
        clock.Advance(SwitchingAnnouncer.ProbeInterval);

        speech.Announce(Line("one"));
        broken.Throws = false;
        broken.Status = Internal;
        speech.Announce(Line("two")); // Fails, and its probe finds nothing, as the finder throws.
        clock.Advance(SwitchingAnnouncer.ConfirmInterval);
        speech.Announce(Line("three")); // Fails, and its probe confirms it.
        speech.Announce(Line("four"));

        Assert.Equal(["Speech moved to the Windows voice", "three", "four"], oneCore.Said);
    }

    [Fact]
    public void ANewReaderThrowingMidSwitchReleasesBothReadersAndSettlesOnTheFallback()
    {
        var nvda = new FakeSpeechBackend("NVDA");
        var jaws = new FakeSpeechBackend("JAWS") { Throws = true }; // Throws saying the failed line during the switch.
        var speech = new SwitchingAnnouncer(nvda, oneCore, () => jaws, log.Add, clock, queued.Add);
        nvda.Status = Internal;
        clock.Advance(SwitchingAnnouncer.ProbeInterval);

        speech.Announce(Line("one"));
        RunQueued();

        Assert.True(nvda.Disposed);
        Assert.True(jaws.Disposed);
        Assert.False(oneCore.Disposed);
        Assert.Equal("OneCore", speech.BackendName);
    }

    [Fact]
    public void AnOldReaderThrowingOnReleaseStillSwitchesToTheNewOne()
    {
        var nvda = new FakeSpeechBackend("NVDA") { DisposeThrows = true };
        var jaws = new FakeSpeechBackend("JAWS");
        var speech = new SwitchingAnnouncer(nvda, oneCore, () => jaws, log.Add, clock, queued.Add);
        nvda.Status = Internal;
        clock.Advance(SwitchingAnnouncer.ProbeInterval);

        speech.Announce(Line("one"));
        RunQueued();

        Assert.False(jaws.Disposed);
        Assert.Equal("JAWS", speech.BackendName);
        Assert.Equal(["Speech moved to JAWS", "one"], jaws.Said);
    }

    [Fact]
    public void AQueueThatThrowsDoesNotStopLaterProbes()
    {
        var throwing = true;
        var speech = new SwitchingAnnouncer(null, oneCore, Find, log.Add, clock, probe =>
        {
            if (throwing)
            {
                throw new InvalidOperationException();
            }
            probe();
        });
        clock.Advance(SwitchingAnnouncer.ProbeInterval);
        speech.Announce(Line("one"));
        throwing = false;
        running = new FakeSpeechBackend("NVDA");
        clock.Advance(SwitchingAnnouncer.ProbeInterval);

        speech.Announce(Line("two"));

        Assert.Equal("NVDA", speech.BackendName);
    }

    [Fact]
    public void NotImplementedOutputFallsBackToSpeak()
    {
        var sapi = new FakeSpeechBackend("SAPI") { OutputStatus = OutputRoute.NotImplemented };
        var speech = Start(null, sapi);

        speech.Announce(Line("one"));
        speech.Announce(Line("two"));

        Assert.Equal(["one", "two"], sapi.Said);
        Assert.Equal(1, sapi.OutputCalls);
    }

    [Fact]
    public void StopStopsTheBackendSpeaking()
    {
        var nvda = new FakeSpeechBackend("NVDA");
        var speech = Start(nvda, oneCore);
        speech.Announce(Line("one"));

        speech.StopSpeaking();

        Assert.Equal(1, nvda.Stops);
        Assert.Equal(0, oneCore.Stops);
    }

    [Fact]
    public void AStoppedLineThatFailedIsNotSaidOnTheNextBackend()
    {
        var nvda = new FakeSpeechBackend("NVDA") { Status = Internal };
        var speech = Start(nvda, oneCore);
        clock.Advance(SwitchingAnnouncer.ProbeInterval);
        speech.Announce(Line("one")); // Fails on a reader that has quit, and queues a probe.
        RunQueued(); // Finds no reader: not yet gone.
        clock.Advance(SwitchingAnnouncer.ConfirmInterval);
        speech.Announce(Line("two")); // Fails again, and queues the confirming probe.

        speech.StopSpeaking();
        RunQueued(); // Confirms no reader, so moves to OneCore.

        Assert.Equal("OneCore", speech.BackendName);
        Assert.Equal(["Speech moved to the Windows voice"], oneCore.Said);
    }

    [Fact]
    public void StopWithNothingToSpeakOnOrABackendThatThrowsDoesNothing()
    {
        Start(null, null).StopSpeaking();
        var broken = new FakeSpeechBackend("NVDA") { Throws = true };
        var speech = Start(broken, oneCore);

        speech.StopSpeaking();
        broken.Throws = false;
        speech.Announce(Line("one"));

        Assert.Equal(["one"], broken.Said);
    }

    [Fact]
    public void StartingTheFallbackThrowingReleasesTheScreenReaderAlreadyStarted()
    {
        var nvda = new FakeSpeechBackend("NVDA");

        Assert.Throws<InvalidOperationException>(() => SwitchingAnnouncer.StartWith(
            () => nvda, () => throw new InvalidOperationException(), Find, log.Add, clock, queued.Add));

        Assert.True(nvda.Disposed);
    }

    [Fact]
    public void ReleasingAfterAFailedStartKeepsTheStartsOwnException()
    {
        var nvda = new FakeSpeechBackend("NVDA") { DisposeThrows = true };

        var thrown = Assert.Throws<InvalidOperationException>(() => SwitchingAnnouncer.StartWith(
            () => nvda, () => throw new InvalidOperationException("fallback"), Find, log.Add, clock, queued.Add));

        Assert.Equal("fallback", thrown.Message);
        Assert.True(nvda.Disposed);
    }

    [Fact]
    public void StartWithStartsTheScreenReaderFirstAndSpeaksOnIt()
    {
        var nvda = new FakeSpeechBackend("NVDA");
        var started = new List<string>();

        var speech = SwitchingAnnouncer.StartWith(
            () => { started.Add("NVDA"); return nvda; },
            () => { started.Add("OneCore"); return oneCore; },
            Find, log.Add, clock, queued.Add);
        speech.Announce(Line("one"));

        Assert.Equal(["NVDA", "OneCore"], started);
        Assert.Equal(["one"], nvda.Said);
        Assert.False(nvda.Disposed);
        Assert.False(oneCore.Disposed);
    }
}
