using Metaphor.Core.Announcements;

namespace Metaphor.Core.Tests.Announcements;

/// <summary>The voice hold (#1091, #1424): the mod's own notices wait while a voiced line plays, up to
/// <see cref="VoiceHold.Cap"/>; everything else, urgent lines among them, passes at once.</summary>
[Trait("Category", "Unit")]
public sealed class VoiceHoldTests : IDisposable
{
    private readonly ManualClock clock = new();
    private readonly RecordingAnnouncer speech = new();
    private readonly List<string> log = [];
    private readonly VoiceHold hold;
    private bool? voice = true;
    private bool on = true;

    public VoiceHoldTests() => hold = new VoiceHold(speech, () => voice, () => on, clock) { Log = log.Add };

    public void Dispose() => hold.Dispose();

    private static Announcement Line(string text, SpeechKind? kind) => new(text, Interrupt: false) { Kind = kind };

    private List<string> Said() => [.. speech.Said.Select(said => said.Text)];

    [Theory]
    [InlineData(SpeechKind.Status)]
    [InlineData(SpeechKind.Notice)]
    [InlineData(SpeechKind.Help)]
    public void ANoticeWaitsWhileAVoicePlays(SpeechKind kind)
    {
        hold.Announce(Line("Grand Trad", kind));

        Assert.Empty(Said());
        Assert.Equal(1, hold.Held);
    }

    [Fact]
    public void HeldNoticesAreSaidInOrderWhenTheVoiceEnds()
    {
        hold.Announce(Line("Grand Trad", SpeechKind.Status));
        clock.Advance(TimeSpan.FromSeconds(1));
        hold.Announce(Line("Autosaving", SpeechKind.Status));
        clock.Advance(VoiceHold.Poll);
        clock.Tick();
        Assert.Empty(Said());

        voice = false;
        clock.Tick();

        Assert.Equal(["Grand Trad", "Autosaving"], Said());
        Assert.Equal(0, hold.Held);
        Assert.False(clock.AnyRunning);
        Assert.Contains(log, line => line.Contains("voice ended", StringComparison.Ordinal));
    }

    [Fact]
    public void ANoticeHeldPastTheCapIsSaidEvenWhileTheVoicePlays()
    {
        hold.Announce(Line("Grand Trad", SpeechKind.Status));
        clock.Advance(TimeSpan.FromSeconds(4));
        hold.Announce(Line("Autosaving", SpeechKind.Status));

        clock.Advance(VoiceHold.Cap - TimeSpan.FromSeconds(4));
        clock.Tick();
        Assert.Empty(Said());

        clock.Advance(VoiceHold.Poll);
        clock.Tick();
        Assert.Equal(["Grand Trad"], Said());

        clock.Advance(TimeSpan.FromSeconds(4));
        clock.Tick();
        Assert.Equal(["Grand Trad", "Autosaving"], Said());
        Assert.Contains(log, line => line.Contains("cap", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(SpeechKind.Urgent)]
    [InlineData(SpeechKind.Dialogue)]
    [InlineData(SpeechKind.Navigation)]
    [InlineData(SpeechKind.Key)]
    [InlineData(SpeechKind.BattleEvent)]
    [InlineData(null)]
    public void OtherLinesPassAtOnceWhileAVoicePlays(SpeechKind? kind)
    {
        hold.Announce(Line("Grand Trad", SpeechKind.Status));

        hold.Announce(Line("Enemy noticed you", kind));

        Assert.Equal(["Enemy noticed you"], Said());
        Assert.Equal(1, hold.Held);
    }

    [Fact]
    public void NoVoiceNoHold()
    {
        voice = false;

        hold.Announce(Line("Grand Trad", SpeechKind.Status));

        Assert.Equal(["Grand Trad"], Said());
        Assert.False(clock.AnyRunning);
    }

    [Fact]
    public void AnUnavailableSignalHoldsNothing()
    {
        voice = null;

        hold.Announce(Line("Grand Trad", SpeechKind.Status));

        Assert.Equal(["Grand Trad"], Said());
    }

    [Fact]
    public void OffHoldsNothing()
    {
        on = false;

        hold.Announce(Line("Grand Trad", SpeechKind.Status));

        Assert.Equal(["Grand Trad"], Said());
    }

    [Fact]
    public void TurnedOffWhileHoldingSaysWhatWaits()
    {
        hold.Announce(Line("Grand Trad", SpeechKind.Status));

        on = false;
        clock.Tick();

        Assert.Equal(["Grand Trad"], Said());
    }

    [Fact]
    public void ANoticeAfterAHeldOneWaitsBehindItEvenOnceTheVoiceEnds()
    {
        hold.Announce(Line("Grand Trad", SpeechKind.Status));
        voice = false;

        hold.Announce(Line("Autosaving", SpeechKind.Status));

        Assert.Equal(["Grand Trad", "Autosaving"], Said());
    }

    [Fact]
    public void ALineAnnouncedWhileHandingOnWaitsForTheReleasedOnes()
    {
        var reentrant = new ReentrantAnnouncer();
        using var chained = new VoiceHold(reentrant, () => voice, () => on, clock);
        reentrant.Hold = chained;
        chained.Announce(Line("Grand Trad", SpeechKind.Status));
        chained.Announce(Line("Autosaving", SpeechKind.Status));

        voice = false;
        clock.Tick();

        Assert.Equal(["Grand Trad", "Autosaving", "Tip after Grand Trad"], reentrant.Said);
    }

    [Fact]
    public void AFailingPollDoesNotThrowOnTheTimer()
    {
        var reads = 0;
        using var failing = new VoiceHold(
            speech, () => reads++ < 2 ? true : throw new InvalidOperationException("read"), () => on, clock);
        failing.Announce(Line("Grand Trad", SpeechKind.Status));

        var thrown = Record.Exception(clock.Tick);

        Assert.Null(thrown);
    }

    [Theory]
    [InlineData(false, null)]
    [InlineData(true, true)]
    public void TheSignalIsUnknownWithoutARead(bool read, bool? expected)
    {
        var signal = VoiceHold.Signal(() => read ? new Metaphor.Core.Input.VoiceSample(false, 4f) : null, () => true);

        Assert.Equal(expected, signal());
    }

    // Says a tip from inside the speech the first time it is handed a line, as TipStore's dropped handler may.
    private sealed class ReentrantAnnouncer : IAnnouncer
    {
        public VoiceHold? Hold { get; set; }

        public List<string> Said { get; } = [];

        public void Announce(Announcement announcement)
        {
            Said.Add(announcement.Text);
            if (Said.Count == 1)
            {
                Hold!.Announce(new Announcement($"Tip after {announcement.Text}", Interrupt: false));
            }
        }
    }

    private static Announcement Tip(string text, Func<bool>? fits = null, Action? dropped = null) =>
        Line(text, SpeechKind.Help) with { Tip = new TipLine { Fits = fits ?? (() => true) }, OnDropped = dropped };

    private void Settle()
    {
        clock.Tick(); // The poll that finds the voice over.
        clock.Advance(VoiceHold.TipSettle);
        clock.Tick();
    }

    // #2490: the name entry's keys were said at the first choice, after its screen had closed.
    [Fact]
    public void AHeldTipWhoseScreenClosedIsDroppedAndTold()
    {
        var up = true;
        var told = 0;
        hold.Announce(Tip("Keys on the name entry", () => up, () => told++));

        up = false;
        voice = false;
        Settle();

        Assert.Empty(Said());
        Assert.Equal(1, told);
        Assert.Equal(0, hold.Held);
        Assert.False(clock.AnyRunning);
    }

    [Fact]
    public void AHeldTipThatStillFitsIsSaidOnceTheVoiceHasStayedQuiet()
    {
        hold.Announce(Tip("Keys here", () => true));

        voice = false;
        clock.Tick();
        clock.Advance(VoiceHold.TipSettle - VoiceHold.Poll);
        clock.Tick();
        Assert.Empty(Said());

        clock.Advance(VoiceHold.Poll);
        clock.Tick();
        Assert.Equal(["Keys here"], Said());
        Assert.False(clock.AnyRunning);
    }

    // #2490: the choice's line came 335 ms after the hold ended, behind the tip (measured at VoiceHold.TipSettle).
    [Fact]
    public void AChoiceOpeningAsTheHoldEndsIsSaidBeforeTheHeldTips()
    {
        hold.Announce(Tip("One"));
        hold.Announce(Tip("Two"));

        voice = false;
        clock.Tick();
        clock.Advance(TimeSpan.FromMilliseconds(335));
        clock.Tick();
        hold.Announce(Line("Choice, 2 options", SpeechKind.Dialogue));
        Settle();

        Assert.Equal(["Choice, 2 options", "One", "Two"], Said());
    }

    [Fact]
    public void AHeldNoticeStillGoesAsTheVoiceEndsAheadOfAHeldTip()
    {
        hold.Announce(Tip("Keys here"));
        hold.Announce(Line("Grand Trad", SpeechKind.Status));

        voice = false;
        clock.Tick();
        hold.Announce(Line("Autosaving", SpeechKind.Status));
        Assert.Equal(["Grand Trad", "Autosaving"], Said());

        Settle();
        Assert.Equal(["Grand Trad", "Autosaving", "Keys here"], Said());
    }

    [Fact]
    public void AVoiceStartingAgainStartsTheTipsQuietTimeAfresh()
    {
        hold.Announce(Tip("Keys here"));
        voice = false;
        clock.Tick();
        voice = true;
        clock.Advance(VoiceHold.TipSettle);
        clock.Tick();
        voice = false;
        clock.Tick();
        Assert.Empty(Said());

        Settle();
        Assert.Equal(["Keys here"], Said());
    }

    [Fact]
    public void ATipHeldPastTheCapIsSaidOverTheVoiceOnlyIfItFits()
    {
        hold.Announce(Tip("Closed", () => false));
        hold.Announce(Tip("Open"));

        clock.Advance(VoiceHold.Cap + VoiceHold.Poll);
        clock.Tick();

        Assert.Equal(["Open"], Said());
    }

    [Fact]
    public void ATipNotHeldIsSaidAtOnceUnasked()
    {
        voice = false;

        hold.Announce(Tip("Keys here", () => false));

        Assert.Equal(["Keys here"], Said());
    }

    [Fact]
    public void ClearDropsWhatWaitsAndTellsIt()
    {
        var told = 0;
        hold.Announce(Line("Tip", SpeechKind.Help) with { OnDropped = () => told++ });

        hold.Clear();
        voice = false;
        clock.Tick();

        Assert.Empty(Said());
        Assert.Equal(1, told);
    }
}
