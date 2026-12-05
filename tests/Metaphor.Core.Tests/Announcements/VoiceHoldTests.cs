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
