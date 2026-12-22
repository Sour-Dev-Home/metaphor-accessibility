using Metaphor.Core.Announcements;
using Metaphor.Core.Settings;

namespace Metaphor.Core.Tests.Settings;

/// <summary>The first-time tips' store (#1109): <c>"tipsHeard"</c> in the settings file, beside <c>welcomed</c>.</summary>
[Trait("Category", "Unit")]
public sealed class TipStoreTests
{
    private readonly RecordingAnnouncer said = new();
    private readonly List<string> logged = [];
    private string? file = """{ "welcomed": true } // mine""";

    private ModSettings Current => ModSettings.Parse(file, SampleSettings.Catalogue, logged.Add);

    private bool Set(IReadOnlyList<string> path, string value)
    {
        if (SettingsText.Set(file, path, value) is not { } after)
        {
            return false;
        }
        file = after;
        return true;
    }

    private TipStore Launch() => new(() => Current, Set);

    [Fact]
    public void ATipIsQueuedNeverInterruptingAndKeptBesideWhatThePlayerWrote()
    {
        Assert.True(Launch().Say("a", "Press F.", said));

        var line = Assert.Single(said.Said);
        Assert.False(line.Interrupt);
        Assert.True(Current.HasHeardTip("a"));
        Assert.Contains("// mine", file, StringComparison.Ordinal);
        Assert.True(Current.Welcomed);
    }

    [Fact]
    public void ATipIsSaidOnceAcrossLaunchesAndEachIdOnItsOwn()
    {
        Launch().Say("a", "One.", said);
        Launch().Say("a", "One.", said);
        Launch().Say("b", "Two.", said);

        Assert.Equal(["One.", "Two."], said.Said.Select(line => line.Text));
        Assert.Equal(["a", "b"], Current.HeardTips);
    }

    [Fact]
    public void AnEmptyTipSaysAndMarksNothing()
    {
        Assert.False(Launch().Say("a", " ", said));

        Assert.Empty(said.Said);
        Assert.False(Current.HasHeardTip("a"));
    }

    [Fact]
    public void AFailedWriteDoesNotRepeatTheTipInThisRunButSaysItNextLaunch()
    {
        var failing = new TipStore(() => Current, (_, _) => false);
        failing.Say("a", "One.", said);
        failing.Say("a", "One.", said);
        Launch().Say("a", "One.", said);

        Assert.Equal(2, said.Said.Count);
    }

    [Fact]
    public void ReplayForgetsEveryTipAndAFileThatIsNotAListCountsAsNone()
    {
        var tips = Launch();
        tips.Say("a", "One.", said);
        Assert.True(tips.Replay());
        tips.Say("a", "One.", said);

        Assert.Equal(2, said.Said.Count);

        file = """{ "tipsHeard": "yes" }""";
        Assert.Empty(Current.HeardTips);
        Assert.Contains(logged, line => line.Contains("tipsHeard", StringComparison.Ordinal));
    }

    private readonly FakeProgress progress = new();
    private readonly FakeClock clock = new();

    private TipStore Listening() => new(() => Current, Set, progress, clock);

    /// <summary>One input read, a poll's interval after the last.</summary>
    private void Frame(TipStore tips, bool? speaking)
    {
        progress.Speaking = speaking;
        clock.Advance(TipStore.PollInterval);
        tips.Tick();
    }

    [Fact]
    public void ATipSpokenToTheEndIsHeardOnlyOnceTheBackendHasBeenQuietAWhile()
    {
        var tips = Listening();
        progress.Speaking = true; // the screen's own line, before the tip
        tips.Say("a", "One.", said);
        Assert.False(Current.HasHeardTip("a"));

        Frame(tips, true);
        Frame(tips, false); // a gap between the screen's line and the tip: not yet heard
        Frame(tips, true);
        Assert.False(Current.HasHeardTip("a"));

        for (var quiet = TimeSpan.Zero; quiet <= TipStore.QuietTime; quiet += TipStore.PollInterval)
        {
            Frame(tips, false);
        }

        Assert.True(Current.HasHeardTip("a"));
    }

    [Fact]
    public void ATipDroppedByAFocusMoveIsNotHeardAndIsSaidOnTheNextTrigger()
    {
        // #1385: through the speech policy a tip waits as a Help line, which a focus move drops unsaid.
        var time = new Announcements.ManualClock();
        progress.Speaking = true;
        using var policy = new SpeechPolicy(said, progress, () => true, time);
        var tips = new TipStore(() => Current, Set, progress, time);
        Assert.True(tips.Say("a", "One.", policy));
        Assert.Equal(1, policy.Waiting);

        policy.Announce(new Announcement("Items, Potion, 1 of 3", Interrupt: true) { Kind = SpeechKind.Navigation });
        progress.Speaking = false;
        for (var quiet = TimeSpan.Zero; quiet <= TipStore.QuietTime + TipStore.PollInterval; quiet += TipStore.PollInterval)
        {
            time.Advance(TipStore.PollInterval);
            tips.Tick();
        }

        Assert.Equal(["Items, Potion, 1 of 3"], said.Said.Select(line => line.Text));
        Assert.False(Current.HasHeardTip("a"));
        Assert.True(tips.Say("a", "One.", policy)); // the next trigger, with no wait
        Assert.Equal("One.", said.Said[^1].Text);
    }

    [Fact]
    public void TwoTipsWaitingAreSaidInTurnNeitherReplacingTheOther()
    {
        // #2490: four tips held together replaced each other in the policy, and were never said.
        var time = new Announcements.ManualClock();
        progress.Speaking = true;
        using var policy = new SpeechPolicy(said, progress, () => true, time);
        var tips = new TipStore(() => Current, Set, progress, time);
        tips.Say("a", "One.", policy);
        tips.Say("b", "Two.", policy);

        progress.Speaking = false;
        time.Advance(PacedBackend.Settle);
        time.Tick();
        time.Advance(PacedBackend.Settle);
        time.Tick();

        Assert.Equal(["One.", "Two."], said.Said.Select(line => line.Text));
    }

    // #2490: the tips behind the voice hold and the speech policy, as the composition chains them.
    private sealed class Chain : IDisposable
    {
        public Chain(TipStoreTests test)
        {
            Policy = new SpeechPolicy(test.said, test.progress, () => true, Time);
            Hold = new VoiceHold(Policy, () => Voice, () => true, Time);
            Tips = new TipStore(() => test.Current, test.Set, test.progress, Time);
            progress = test.progress;
        }

        private readonly FakeProgress progress;

        public Announcements.ManualClock Time { get; } = new();

        public bool Voice { get; set; } = true;

        public SpeechPolicy Policy { get; }

        public VoiceHold Hold { get; }

        public TipStore Tips { get; }

        /// <summary>Lets <paramref name="time"/> pass, with the backend <paramref name="speaking"/>.</summary>
        public void Pass(TimeSpan time, bool? speaking)
        {
            progress.Speaking = speaking;
            for (var passed = TimeSpan.Zero; passed < time; passed += TipStore.PollInterval)
            {
                Time.Advance(TipStore.PollInterval);
                Time.Tick();
                Tips.Tick();
            }
        }

        public void Dispose()
        {
            Hold.Dispose();
            Policy.Dispose();
        }
    }

    private static readonly TimeSpan Second = TimeSpan.FromSeconds(1);

    [Theory]
    [InlineData(false)]
    [InlineData(null)] // A backend that can't tell marks a tip heard as it is queued, but not one held back.
    public void AHeldTipWhoseScreenClosedIsNotHeardAndIsSaidWhenItOpensAgain(bool? quiet)
    {
        using var chain = new Chain(this);
        var up = true;
        progress.Speaking = quiet;
        chain.Tips.Say("a", "One.", chain.Hold, fits: () => up);
        chain.Pass(Second, quiet);
        Assert.False(Current.HasHeardTip("a"));

        up = false;
        chain.Voice = false;
        chain.Pass(2 * Second, quiet);
        Assert.Empty(said.Said);
        Assert.False(Current.HasHeardTip("a"));

        up = true;
        Assert.True(chain.Tips.Say("a", "One.", chain.Hold, fits: () => up));
        Assert.Equal("One.", Assert.Single(said.Said).Text);
    }

    [Fact]
    public void SpeechAndCutsWhileATipIsHeldDoNotCountAsIts()
    {
        using var chain = new Chain(this);
        progress.Speaking = false;
        chain.Tips.Say("a", "One.", chain.Hold);
        chain.Pass(Second, true); // Another line is said to its end,
        chain.Pass(Second, false);
        Assert.False(Current.HasHeardTip("a"));
        progress.Cuts++; // and a press cuts the next.
        chain.Pass(Second, false);

        chain.Voice = false;
        chain.Pass(2 * Second, false);
        Assert.Single(said.Said);
        Assert.False(Current.HasHeardTip("a")); // Handed on, not yet seen speaking.
        chain.Pass(Second, true);
        chain.Pass(Second, false);

        Assert.True(Current.HasHeardTip("a"));
    }

    [Fact]
    public void TipsHeldTogetherMarkOnlyTheOnesSaidAsHeard()
    {
        using var chain = new Chain(this);
        progress.Speaking = false;
        chain.Tips.Say("a", "One.", chain.Hold);
        chain.Tips.Say("b", "Two.", chain.Hold);
        chain.Tips.Say("c", "Three.", chain.Hold);
        chain.Voice = false;
        chain.Pass(TimeSpan.FromSeconds(1.2), false);
        chain.Pass(TimeSpan.FromSeconds(6), true); // The first takes so long that the rest go stale.
        chain.Pass(2 * Second, false);

        Assert.Equal(["One."], said.Said.Select(line => line.Text));
        Assert.Equal(["a"], Current.HeardTips);
        Assert.True(chain.Tips.Say("b", "Two.", chain.Hold));
    }

    [Fact]
    public void ATipMarkedHeardWhileWaitingIsUnmarkedWhenDropped()
    {
        // A stuck "speaking" marks the tip heard after the cap, while the policy still holds it.
        var time = new Announcements.ManualClock();
        progress.Speaking = true;
        using var policy = new SpeechPolicy(said, progress, () => true, time);
        var tips = new TipStore(() => Current, Set, progress, time);
        tips.Say("a", "One.", policy);
        time.Advance(TipStore.MaxWait);
        tips.Tick();
        Assert.True(Current.HasHeardTip("a"));

        policy.Announce(new Announcement("Items, Potion, 1 of 3", Interrupt: true) { Kind = SpeechKind.Navigation });

        Assert.False(Current.HasHeardTip("a"));
        Assert.True(tips.Say("a", "One.", policy));
    }

    [Fact]
    public void ADropOfATipQueuedBeforeAReplayLeavesTheNewOneAlone()
    {
        var time = new Announcements.ManualClock();
        progress.Speaking = true;
        using var policy = new SpeechPolicy(said, progress, () => true, time);
        var tips = new TipStore(() => Current, Set, progress, time);
        tips.Say("a", "One.", policy);
        tips.Replay();
        Assert.True(tips.Say("a", "One.", policy)); // replaces the old line, which is dropped

        Assert.False(tips.Say("a", "One.", policy)); // the new one is still pending: not said a third time
    }

    [Fact]
    public void ATipIsAHelpLine() =>
        Assert.True(Launch().Say("a", "One.", said) && said.Said[0].Kind == SpeechKind.Help); // #1385

    [Fact]
    public void ATipCutOffIsNotHeardAndIsSaidAgainOnTheNextTrigger()
    {
        var tips = Listening();
        progress.Speaking = true;
        tips.Say("a", "One.", said);
        Assert.False(tips.Say("a", "One.", said)); // pending: not said twice at once
        Frame(tips, true);
        progress.Cuts++; // the player moved on: an interrupting line
        Frame(tips, true);
        for (var quiet = TimeSpan.Zero; quiet <= TipStore.QuietTime; quiet += TipStore.PollInterval)
        {
            Frame(tips, false);
        }

        Assert.False(Current.HasHeardTip("a"));
        Assert.False(tips.Say("a", "One.", said)); // too soon after it was queued
        clock.Advance(TipStore.RetryAfter);
        Assert.True(tips.Say("a", "One.", said));
        Assert.Equal(2, said.Said.Count);
    }

    // #1567: a tip spoken for a while then cut was said in part: it counts as heard, so a trigger a minute later
    // (past RetryAfter) doesn't say it again.
    [Fact]
    public void ATipCutAfterSpeakingForAWhileIsHeardAndNotSaidAgain()
    {
        var tips = Listening();
        progress.Speaking = true;
        tips.Say("a", "One.", said);
        for (var spoken = TimeSpan.Zero; spoken <= TipStore.EarlyCut; spoken += TipStore.PollInterval)
        {
            Frame(tips, true);
        }
        progress.Cuts++; // the player moved on mid-tip
        Frame(tips, true);

        Assert.True(Current.HasHeardTip("a"));
        clock.Advance(TimeSpan.FromSeconds(65));
        Assert.False(tips.Say("a", "One.", said));
        Assert.Single(said.Said);
    }

    [Fact]
    public void ATipThatMustBeHeardInFullIsUnheardHoweverLateItIsCut()
    {
        var tips = Listening();
        progress.Speaking = true;
        tips.Say("a", "One.", said, inFull: true);
        for (var spoken = TimeSpan.Zero; spoken <= TipStore.EarlyCut + TipStore.EarlyCut; spoken += TipStore.PollInterval)
        {
            Frame(tips, true);
        }
        progress.Cuts++;
        Frame(tips, true);

        Assert.False(Current.HasHeardTip("a"));
    }

    [Fact]
    public void ReplayKeepsAMarkerAndForgetsTheTips()
    {
        var tips = Launch();
        tips.Say("a", "One.", said);
        tips.Remember("a" + TipStore.MarkerSuffix);

        Assert.True(tips.Replay());

        Assert.Equal(["a" + TipStore.MarkerSuffix], Current.HeardTips);
    }

    [Fact]
    public void ATipCutOnEveryTriggerIsQueuedAtMostTwiceInARun()
    {
        var tips = Listening();
        progress.Speaking = true;
        for (var elapsed = TimeSpan.Zero; elapsed < TimeSpan.FromMinutes(2); elapsed += TimeSpan.FromMilliseconds(500))
        {
            tips.Say("a", "One.", said);
            progress.Cuts++; // every trigger's line is cut by the next speech
            Frame(tips, true);
            clock.Advance(TimeSpan.FromMilliseconds(350));
        }

        Assert.Equal(2, said.Said.Count);
        Assert.False(Current.HasHeardTip("a")); // left for the next run
    }

    [Fact]
    public void ACutAfterTheTipHasFallenQuietAWhileFindsItHeardButOneInAShortGapDoesNot()
    {
        var finished = Listening();
        progress.Speaking = true;
        finished.Say("a", "One.", said);
        Frame(finished, true);
        for (var quiet = TipStore.PollInterval; quiet <= TipStore.CutGrace; quiet += TipStore.PollInterval)
        {
            Frame(finished, false);
        }
        progress.Cuts++; // the player moved on just after the tip ended
        Frame(finished, true);
        Assert.True(Current.HasHeardTip("a"));

        var gap = Listening();
        gap.Say("b", "Two.", said);
        Frame(gap, true);
        Frame(gap, false); // one poll of quiet: maybe only the gap before the tip
        progress.Cuts++;
        Frame(gap, true);
        Assert.False(Current.HasHeardTip("b"));
    }

    [Fact]
    public void ABackendThatCannotTellMarksTheTipHeardWhenQueued()
    {
        var tips = Listening();
        progress.Speaking = null;
        tips.Say("a", "One.", said);

        Assert.True(Current.HasHeardTip("a"));
    }

    [Fact]
    public void AStuckSpeakingMarksTheTipHeardAfterTheCap()
    {
        var tips = Listening();
        progress.Speaking = true;
        tips.Say("a", "One.", said);
        for (var waited = TimeSpan.Zero; waited < TipStore.MaxWait; waited += TipStore.PollInterval)
        {
            Assert.False(Current.HasHeardTip("a"));
            Frame(tips, true);
        }
        Frame(tips, true);

        Assert.True(Current.HasHeardTip("a"));
    }

    [Fact]
    public void TheBackendIsAskedAtMostOncePerPollInterval()
    {
        var tips = Listening();
        progress.Speaking = true;
        tips.Say("a", "One.", said);
        var asked = progress.Asked;
        tips.Tick();
        tips.Tick();
        Assert.Equal(asked, progress.Asked);

        clock.Advance(TipStore.PollInterval);
        tips.Tick();
        Assert.Equal(asked + 1, progress.Asked);
    }

    [Fact]
    public void ReplayDropsAPendingTip()
    {
        var tips = Listening();
        progress.Speaking = true;
        tips.Say("a", "One.", said);
        tips.Replay();
        for (var quiet = TimeSpan.Zero; quiet <= TipStore.QuietTime + TipStore.PollInterval; quiet += TipStore.PollInterval)
        {
            Frame(tips, quiet == TimeSpan.Zero);
        }

        Assert.False(Current.HasHeardTip("a"));
    }

    private sealed class FakeProgress : ISpeechProgress
    {
        public bool? Speaking { get; set; }
        public long Cuts { get; set; }
        public int Asked { get; private set; }

        public bool? IsSpeaking()
        {
            Asked++;
            return Speaking;
        }
    }

    private sealed class FakeClock : TimeProvider
    {
        private long ticks;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => ticks;

        public void Advance(TimeSpan by) => ticks += by.Ticks;
    }
}
