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
