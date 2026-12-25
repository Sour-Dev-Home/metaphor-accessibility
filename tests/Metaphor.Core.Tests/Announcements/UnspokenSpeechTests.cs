using Metaphor.Core.Announcements;

namespace Metaphor.Core.Tests.Announcements;

/// <summary>The warning that lines aren't being spoken (#2502), through the speech timing's own poll: long lines the
/// backend takes and is never heard speaking warn; anything that explains a quiet line doesn't.</summary>
[Trait("Category", "Unit")]
public sealed class UnspokenSpeechTests : IDisposable
{
    private const string Long = "A line long enough that no voice could end it at once";

    private readonly ManualClock clock = new();
    private readonly Backend backend;
    private readonly SpeechTiming timing;
    private int warnings;

    public UnspokenSpeechTests()
    {
        backend = new Backend(clock);
        timing = new SpeechTiming(_ => { }, backend, clock, text => text) { Unspoken = () => warnings++ };
    }

    public void Dispose() => timing.Dispose();

    // Hands a line over that the voice takes `speaks` to say, after `delay`, then lets `wait` pass, a poll at a time.
    private void Say(string text = Long, int speaks = 0, int delay = 0, int wait = 2000, SpeechTiming? on = null)
    {
        (on ?? timing).Sent(new Announcement(text, Interrupt: true), interrupt: true);
        backend.Say(delay, speaks);
        Pass(wait);
    }

    private void Pass(int milliseconds)
    {
        for (var i = 0; i < milliseconds / (int)SpeechTiming.Poll.TotalMilliseconds; i++)
        {
            clock.Advance(SpeechTiming.Poll);
            clock.Tick();
        }
    }

    private void SayUnspoken(int lines, int wait = 2000)
    {
        for (var i = 0; i < lines; i++)
        {
            Say(wait: wait);
        }
    }

    [Fact]
    public void LongLinesRunningThatAreNeverHeardWarnOnce()
    {
        Say(speaks: 1500);
        SayUnspoken(UnspokenSpeech.LinesNeeded - 1);
        Assert.Equal(0, warnings);

        SayUnspoken(1);

        Assert.Equal(1, warnings);
        Assert.False(clock.AnyRunning);
    }

    [Theory]
    [InlineData(3000)] // A normal rate.
    [InlineData(200)] // The fastest: about 4 ms a character.
    [InlineData(100)] // Silenced in the screen reader as soon as it began, a key the mod doesn't see.
    public void LinesHeardSpeakingHoweverBrieflyNeverWarn(int speaks)
    {
        for (var i = 0; i < 20; i++)
        {
            Say(speaks: speaks, wait: 4000);
        }

        Assert.Equal(0, warnings);
    }

    [Fact]
    public void AVoiceThatStartsLateNeverWarns()
    {
        Say(speaks: 1500);
        for (var i = 0; i < 20; i++)
        {
            Say(speaks: 1500, delay: 700, wait: 3000);
        }

        Assert.Equal(0, warnings);
    }

    [Fact]
    public void LinesCutByTheNextOrStoppedNeverWarn()
    {
        Say(speaks: 1500);
        for (var i = 0; i < 20; i++)
        {
            Say(wait: 200);
            Say(wait: 200);
            timing.Cut("stop-key");
            Pass(2000);
        }

        Assert.Equal(0, warnings);
    }

    [Fact]
    public void LinesAPressCameDuringNeverWarn()
    {
        Say(speaks: 1500);
        for (var i = 0; i < 20; i++)
        {
            Say(wait: 100);
            timing.Pressed(1);
            Pass(2000);
        }

        Assert.Equal(0, warnings);
    }

    // Between the end the log gives a line and the moment it would count.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void LinesStoppedOrPressedBeforeALateVoiceCouldStartNeverWarn(bool press)
    {
        Say(speaks: 1500);
        for (var i = 0; i < 20; i++)
        {
            Say(speaks: 1500, delay: 900, wait: 600);
            if (press)
            {
                timing.Pressed(1);
            }
            else
            {
                timing.Cut("press");
            }
            backend.Say(0, 0);
            Pass(2000);
        }

        Assert.Equal(0, warnings);
    }

    [Fact]
    public void ShortLinesQueuedTogetherCountAsOneLongOne()
    {
        Say(speaks: 1500);
        var half = new string('x', (UnspokenSpeech.LongLine / 2) + 1);
        for (var i = 0; i < UnspokenSpeech.LinesNeeded; i++)
        {
            timing.Sent(new Announcement(half, Interrupt: true), interrupt: true);
            timing.Sent(new Announcement(half, Interrupt: false), interrupt: false);
            Assert.Equal(0, warnings);
            Pass(2000);
        }

        Assert.Equal(1, warnings);
    }

    [Fact]
    public void OneFailedPollDoesntForgetThatTheReaderWasHeard()
    {
        Say(speaks: 1500);
        backend.CantTell = true;
        Say();
        backend.CantTell = false;

        SayUnspoken(UnspokenSpeech.LinesNeeded);

        Assert.Equal(1, warnings);
    }

    [Fact]
    public void ShortLinesProveNothing()
    {
        Say(speaks: 1500);
        for (var i = 0; i < 20; i++)
        {
            Say(new string('x', UnspokenSpeech.LongLine - 1));
        }

        Assert.Equal(0, warnings);
    }

    [Fact]
    public void APollHeldUpByABusyPcProvesNothing()
    {
        Say(speaks: 1500);
        for (var i = 0; i < 20; i++)
        {
            timing.Sent(new Announcement(Long, Interrupt: true), interrupt: true);
            clock.Advance(TimeSpan.FromSeconds(3));
            clock.Tick();
        }

        Assert.Equal(0, warnings);
    }

    [Fact]
    public void ItRepeatsAtMostOnceAMinuteWhileLinesGoUnspoken()
    {
        Say(speaks: 1500);
        var start = clock.GetTimestamp();
        SayUnspoken(100, wait: 3000); // Five minutes.

        Assert.Equal(5, warnings);
        Assert.Equal(TimeSpan.FromMinutes(5), clock.GetElapsedTime(start));
    }

    [Fact]
    public void ItStopsOnceSpeechIsHeardAgain()
    {
        Say(speaks: 1500);
        SayUnspoken(UnspokenSpeech.LinesNeeded);
        Pass((int)UnspokenSpeech.RepeatAfter.TotalMilliseconds);
        SayUnspoken(UnspokenSpeech.LinesNeeded - 1);

        Say(speaks: 1500);
        SayUnspoken(UnspokenSpeech.LinesNeeded - 1); // The count began again.

        Assert.Equal(1, warnings);
    }

    [Fact]
    public void ALineSilencedInTheReaderDoesntCountAsOneOfThem()
    {
        Say(speaks: 100);

        SayUnspoken(UnspokenSpeech.LinesNeeded - 1);

        Assert.Equal(0, warnings);
    }

    [Fact]
    public void ABackendThatCantTellNeverWarns()
    {
        Say(speaks: 1500);
        backend.CantTell = true;
        SayUnspoken(20);

        Assert.Equal(0, warnings);
    }

    [Fact]
    public void ABackendNeverHeardSpeakingNeverWarns()
    {
        // Such as a screen reader with no voice, used for braille only.
        SayUnspoken(20);

        Assert.Equal(0, warnings);
    }

    [Fact]
    public void ABackendTheRuleIsntForNeverWarns()
    {
        timing.UnspokenApplies = () => false;
        Say(speaks: 1500);
        SayUnspoken(20);

        Assert.Equal(0, warnings);
    }

    [Fact]
    public void AWarningThatThrowsNeverReachesThePollsThread()
    {
        timing.Unspoken = () => throw new InvalidOperationException("no sound");
        Say(speaks: 1500);

        SayUnspoken(UnspokenSpeech.LinesNeeded);
    }

    [Fact]
    public void ALogThatCantBeOpenedStillWarns()
    {
        var missing = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "missing");
        using var unlogged = SpeechTiming.Open(missing, backend, text => text, 0, clock);
        unlogged.Unspoken = () => warnings++;

        Say(speaks: 1500, on: unlogged);
        for (var i = 0; i < UnspokenSpeech.LinesNeeded; i++)
        {
            Say(on: unlogged);
        }

        Assert.Equal(1, warnings);
    }

    private sealed class Backend(ManualClock clock) : ISpeechProgress
    {
        private TimeSpan from;
        private TimeSpan until;

        public bool CantTell { get; set; }

        public long Cuts => 0;

        private TimeSpan Now => clock.GetElapsedTime(0);

        public void Say(int delay, int speaks)
        {
            from = Now + TimeSpan.FromMilliseconds(delay);
            until = from + TimeSpan.FromMilliseconds(speaks);
        }

        public bool? IsSpeaking() => CantTell ? null : Now >= from && Now < until;
    }
}
