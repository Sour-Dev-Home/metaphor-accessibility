using Metaphor.Core.Announcements;

namespace Metaphor.Core.Tests.Announcements;

/// <summary>Stopping one source's speech, and only while it is the last thing said (#676).</summary>
[Trait("Category", "Unit")]
public sealed class StoppableAnnouncerTests
{
    private readonly RecordingAnnouncer said = new();
    private int stops;

    private StoppableAnnouncer Start() => new(said, () => stops++);

    private static Announcement Line(string text) => new(text, Interrupt: true);

    [Fact]
    public void EveryAnnouncementIsPassedOnInOrder()
    {
        var speech = Start();
        var dialogue = speech.Source().Through(speech);

        speech.Announce(Line("menu"));
        dialogue.Announce(Line("line"));

        Assert.Equal(["menu", "line"], said.Said.Select(a => a.Text));
    }

    [Fact]
    public void AShownLineStillTheLastSaidIsStopped()
    {
        var speech = Start();
        var source = speech.Source();
        source.Through(speech).Announce(Line("line"));
        source.Shown();

        source.StopSpeaking();

        Assert.Equal(1, stops);
    }

    [Fact]
    public void SpeechFromElsewhereAfterTheLineIsNotStopped()
    {
        var speech = Start();
        var source = speech.Source();
        source.Through(speech).Announce(Line("line"));
        source.Shown();
        speech.Announce(new Announcement("Main menu", Interrupt: false));

        source.StopSpeaking();

        Assert.Equal(0, stops);
    }

    [Fact]
    public void ALineSaidSinceTheLastShownIsNotStopped()
    {
        var speech = Start();
        var source = speech.Source();
        var through = source.Through(speech);
        through.Announce(Line("first"));
        source.Shown();
        through.Announce(Line("second")); // Said after the window last showed a line, so it may belong to the next.

        source.StopSpeaking();

        Assert.Equal(0, stops);
    }

    [Fact]
    public void ALineTheSourceDroppedIsNotStopped()
    {
        var speech = Start();
        var source = speech.Source();
        speech.Announce(Line("menu"));
        source.Through(new SilentAnnouncer()).Announce(Line("line")); // A reader switched off.
        source.Shown();

        source.StopSpeaking();

        Assert.Equal(0, stops);
    }

    [Fact]
    public void EachLineIsStoppedOnceAndTheNextIsSaid()
    {
        var speech = Start();
        var source = speech.Source();
        var through = source.Through(speech);
        through.Announce(Line("line"));
        source.Shown();

        source.StopSpeaking();
        source.StopSpeaking();
        speech.Announce(Line("next screen"));
        source.StopSpeaking();

        Assert.Equal(1, stops);
        Assert.Equal("next screen", said.Said[^1].Text);
    }

    [Fact]
    public void AnEqualLineFromElsewhereIsNotTheSourcesLine()
    {
        var speech = Start();
        var source = speech.Source();
        source.Through(speech).Announce(Line("Yes"));
        source.Shown();
        speech.Announce(Line("Yes"));

        source.StopSpeaking();

        Assert.Equal(0, stops);
    }

    [Fact]
    public void NothingSaidYetStopsNothing()
    {
        var speech = Start();
        var source = speech.Source();
        source.Shown();

        source.StopSpeaking();

        Assert.Equal(0, stops);
    }

    // #879: the stop key cuts whatever is being said, from any source.
    [Fact]
    public void StopAllStopsSpeechFromAnySource()
    {
        var speech = Start();
        speech.Announce(Line("Main menu"));

        speech.StopAll();

        Assert.Equal(1, stops);
    }

    [Fact]
    public void AfterStopAllASourcesLineIsNotStoppedAgain()
    {
        var speech = Start();
        var source = speech.Source();
        source.Through(speech).Announce(Line("line"));
        source.Shown();
        speech.StopAll();

        source.StopSpeaking();

        Assert.Equal(1, stops);
    }

    // #1326: the speech policy's queue drops its waiting lines on a stop, as the backend does.
    [Fact]
    public void StopAllTellsStopped()
    {
        var speech = Start();
        var told = 0;
        speech.Stopped = () => told++;

        speech.StopAll();

        Assert.Equal(1, told);
        Assert.Equal(1, stops);
    }

    // A press's line may wait in the policy's queue past the press's wait; the press's cut must not drop it.
    [Fact]
    public void APressStopDoesNotTellStopped()
    {
        var clock = new ManualClock();
        var speech = new StoppableAnnouncer(said, () => stops++, clock: clock);
        var told = 0;
        speech.Stopped = () => told++;

        speech.StopBeforeNextLine();
        clock.Advance(StoppableAnnouncer.PressWait);
        clock.Tick();

        Assert.Equal(1, stops);
        Assert.Equal(0, told);
    }

    // #1336: a press's stop landed after the line the press brought up 17-24 ms later, and cut it.
    [Fact]
    public void APressStopFollowedByALineWithinTheWaitCutsOnlyThroughThatLine()
    {
        var clock = new ManualClock();
        var speech = new StoppableAnnouncer(said, () => stops++, clock: clock);
        speech.Announce(Line("Long earlier line"));

        speech.StopBeforeNextLine();
        clock.Advance(TimeSpan.FromMilliseconds(20));
        speech.Announce(new Announcement("Buy, 1 of 2", Interrupt: false));
        clock.Tick();

        Assert.Equal(0, stops);
        Assert.Equal(new Announcement("Buy, 1 of 2", Interrupt: true), said.Said[^1]);
        Assert.False(clock.AnyRunning);
    }

    // #1485: "Autosaving" came 43 ms after a press, after the press before it had cut the dialogue line, and took the
    // press's cut: "interrupting: Autosaving". A status line never takes it, and a press with nothing left to cut
    // doesn't cut the status line either.
    [Fact]
    public void AStatusLineInAPresssWaitTakesNoCutAndIsNotCutWhenNothingElseWasSpeaking()
    {
        var clock = new ManualClock();
        var speech = new StoppableAnnouncer(said, () => stops++, clock: clock);
        speech.Announce(Line("Idle Man: You lookin' to enlist?"));
        speech.StopAll(); // The press before it cut the dialogue line.
        stops = 0;

        speech.StopBeforeNextLine();
        clock.Advance(TimeSpan.FromMilliseconds(43));
        speech.Announce(StatusLine.Of("Autosaving", StatusLine.Autosave));
        clock.Advance(StoppableAnnouncer.PressWait);
        clock.Tick();

        Assert.False(said.Said[^1].Interrupt);
        Assert.Equal(0, stops);
    }

    [Fact]
    public void APressLineAfterAStatusLineInItsWaitStillTakesTheCut()
    {
        var clock = new ManualClock();
        var speech = new StoppableAnnouncer(said, () => stops++, clock: clock);

        speech.StopBeforeNextLine();
        speech.Announce(StatusLine.Of("Autosaving", StatusLine.Autosave));
        speech.Announce(new Announcement("Choice, 2 options", Interrupt: false));

        Assert.False(said.Said[0].Interrupt);
        Assert.True(said.Said[1].Interrupt);
    }

    [Fact]
    public void APressStillCutsALineSpeakingWhenItCameThoughAStatusLineFollowed()
    {
        var clock = new ManualClock();
        var speech = new StoppableAnnouncer(said, () => stops++, clock: clock);
        speech.Announce(Line("Long earlier line"));
        clock.Advance(StoppableAnnouncer.PressWait);

        speech.StopBeforeNextLine();
        speech.Announce(StatusLine.Of("Autosaving", StatusLine.Autosave));
        clock.Advance(StoppableAnnouncer.PressWait);
        clock.Tick();

        Assert.False(said.Said[^1].Interrupt);
        Assert.Equal(1, stops);
    }

    [Fact]
    public void ASourcesLineThatTookAPressStopsCutCanStillBeStoppedByItsSource()
    {
        var speech = new StoppableAnnouncer(said, () => stops++, clock: new ManualClock());
        var source = speech.Source();

        speech.StopBeforeNextLine();
        source.Through(speech).Announce(new Announcement("line", Interrupt: false));
        source.Shown();
        source.StopSpeaking();

        Assert.Equal(1, stops);
    }

    [Fact]
    public void AnEarlierPressesTimerFiringLateDoesNotStopForTheNextPress()
    {
        var clock = new CallbackClock();
        var speech = new StoppableAnnouncer(said, () => stops++, clock: clock);

        speech.StopBeforeNextLine();
        speech.StopBeforeNextLine(); // The first press's timer was already on its way when the second came.
        clock.Callbacks[0](null);

        Assert.Equal(0, stops);
        clock.Callbacks[1](null);
        Assert.Equal(1, stops);
    }

    /// <summary>Keeps each timer's callback, to fire it whenever the test likes, even after its timer is disposed.
    /// </summary>
    private sealed class CallbackClock : TimeProvider
    {
        public List<TimerCallback> Callbacks { get; } = [];

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            Callbacks.Add(callback);
            return new ManualClock().CreateTimer(callback, state, dueTime, period);
        }
    }

    [Fact]
    public void APressStopWithNoLineAfterItStillStopsOnceTheWaitIsOver()
    {
        var clock = new ManualClock();
        var speech = new StoppableAnnouncer(said, () => stops++, clock: clock);
        speech.Announce(Line("Long earlier line"));
        clock.Advance(StoppableAnnouncer.PressWait);

        speech.StopBeforeNextLine();
        Assert.Equal(0, stops);
        clock.Advance(StoppableAnnouncer.PressWait);
        clock.Tick();
        clock.Tick();

        speech.Announce(new Announcement("Later line", Interrupt: false));

        Assert.Equal(1, stops);
        Assert.Equal(new Announcement("Later line", Interrupt: false), said.Said[^1]);
    }

    // #1413: Y opened a member's Party page, its line came, and a second press with no line of its own cut it.
    [Fact]
    public void ALaterPressWithNoLineDoesNotCutTheLineAnEarlierPressBroughtUp()
    {
        var clock = new ManualClock();
        var speech = new StoppableAnnouncer(said, () => stops++, clock: clock);

        speech.StopBeforeNextLine();
        speech.Announce(new Announcement("Status, Heismay, level 58", Interrupt: false));
        speech.StopBeforeNextLine();
        clock.Advance(StoppableAnnouncer.PressWait);
        clock.Tick();

        Assert.Equal(0, stops);
        Assert.Equal(new Announcement("Status, Heismay, level 58", Interrupt: true), said.Said[^1]);
        Assert.False(clock.AnyRunning);
    }

    // #1036: a press the wait or more after a press's line, with no line of its own, still cuts that line.
    [Fact]
    public void APressTheWaitAfterAPressesLineStillCutsIt()
    {
        var clock = new ManualClock();
        var speech = new StoppableAnnouncer(said, () => stops++, clock: clock);
        speech.StopBeforeNextLine();
        speech.Announce(Line("Long description"));

        clock.Advance(StoppableAnnouncer.PressWait);
        speech.StopBeforeNextLine();
        clock.Advance(StoppableAnnouncer.PressWait);
        clock.Tick();

        Assert.Equal(1, stops);
    }

    [Fact]
    public void ALineSaidOnItsOwnAfterAPressesLineIsStillCutByALaterPress()
    {
        var clock = new ManualClock();
        var speech = new StoppableAnnouncer(said, () => stops++, clock: clock);
        speech.StopBeforeNextLine();
        speech.Announce(Line("Press's line"));
        speech.Announce(Line("Long line on its own"));

        clock.Advance(StoppableAnnouncer.PressWait);
        speech.StopBeforeNextLine();
        clock.Advance(StoppableAnnouncer.PressWait);
        clock.Tick();

        Assert.Equal(1, stops);
    }

    // #1451: the game drew the Party page and the mod spoke 1 ms before its pad read saw the press that opened it.
    [Fact]
    public void ALineSaidJustBeforeAPressIsNotCutByIt()
    {
        var clock = new ManualClock();
        var speech = new StoppableAnnouncer(said, () => stops++, clock: clock);
        var logged = new List<string>();
        speech.Log = logged.Add;

        speech.Announce(Line("Status, Heismay, level 60"));
        clock.Advance(TimeSpan.FromMilliseconds(1));
        speech.StopBeforeNextLine();
        clock.Advance(StoppableAnnouncer.PressWait);
        clock.Tick();

        Assert.Equal(0, stops);
        Assert.Equal(["press stop skipped: the line a press brought up plays on"], logged);
    }

    [Fact]
    public void ALineSaidTheWaitBeforeAPressIsStillCutByIt()
    {
        var clock = new ManualClock();
        var speech = new StoppableAnnouncer(said, () => stops++, clock: clock);
        var logged = new List<string>();
        speech.Log = logged.Add;

        speech.Announce(Line("Long description"));
        clock.Advance(StoppableAnnouncer.PressWait);
        speech.StopBeforeNextLine();
        clock.Advance(StoppableAnnouncer.PressWait);
        clock.Tick();

        Assert.Equal(1, stops);
        Assert.Equal(["stop: press with no line in 100 ms, cut \"Long description\""], logged);
    }

    [Fact]
    public void APressCutsLogIsCappedSoALongLineIsNotLoggedWhole()
    {
        // #1462: the cut log (#1467) had no cap; a log a player shares holds a short piece of a line.
        var clock = new ManualClock();
        var speech = new StoppableAnnouncer(said, () => stops++, clock: clock);
        var logged = new List<string>();
        speech.Log = logged.Add;
        var text = string.Join(' ', Enumerable.Repeat("word", 40)) + " tail";

        speech.Announce(Line(text));
        clock.Advance(StoppableAnnouncer.PressWait);
        speech.StopBeforeNextLine();
        clock.Advance(StoppableAnnouncer.PressWait);
        clock.Tick();

        var line = Assert.Single(logged);
        Assert.DoesNotContain("tail", line, StringComparison.Ordinal);
        Assert.Equal($"stop: press with no line in 100 ms, cut \"{LogText.Cap(text)}\"", line);
    }

    [Fact]
    public void EachStopIsLoggedWithItsCause()
    {
        var clock = new ManualClock();
        var speech = new StoppableAnnouncer(said, () => stops++, clock: clock);
        var logged = new List<string>();
        speech.Log = logged.Add;
        var source = speech.Source();

        speech.StopAll();
        speech.StopBeforeNextLine();
        clock.Advance(StoppableAnnouncer.PressWait);
        clock.Tick();
        source.Through(speech).Announce(Line("Window line"));
        source.Shown();
        source.StopSpeaking();
        speech.StopBeforeNextLine();
        speech.Announce(Line("Press's line"));
        speech.StopBeforeNextLine();
        clock.Advance(StoppableAnnouncer.PressWait);
        clock.Tick();

        Assert.Equal(
            [
                "stop: stop key", "stop: press with no line in 100 ms, cut nothing", "stop: source's shown line",
                "stop: press's line interrupts", "press stop skipped: the line a press brought up plays on",
            ],
            logged);
        Assert.Equal(3, stops);
    }
}
