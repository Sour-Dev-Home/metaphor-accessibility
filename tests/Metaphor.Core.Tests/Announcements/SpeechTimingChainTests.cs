using Metaphor.Core.Announcements;

namespace Metaphor.Core.Tests.Announcements;

/// <summary>The speech timing log (#1462) as the mod wires it: the speech policy and the stoppable announcer tell it
/// each line's queue, start, cut and drop, with the cause.</summary>
[Trait("Category", "Unit")]
public sealed class SpeechTimingChainTests : IDisposable
{
    private readonly ManualClock clock = new();
    private readonly RecordingAnnouncer said = new();
    private readonly Progress progress = new() { Speaking = false };
    private readonly List<string> log = [];
    private readonly SpeechTiming timing;
    private readonly StoppableAnnouncer stoppable;
    private readonly SpeechPolicy policy;

    public SpeechTimingChainTests()
    {
        timing = new SpeechTiming(log.Add, progress, clock, text => text);
        stoppable = new StoppableAnnouncer(said, () => { }, progress, clock) { Timing = timing };
        policy = new SpeechPolicy(stoppable, progress, () => true, clock) { Timing = timing };
        stoppable.Stopped = policy.Clear;
    }

    public void Dispose()
    {
        policy.Dispose();
        timing.Dispose();
    }

    private static Announcement Line(string text, SpeechKind? kind, bool interrupt = false) =>
        new(text, interrupt) { Kind = kind };

    // Each event without its stamp and text, which other tests pin.
    private List<string> Events() =>
        [.. log.Select(line => line[(line.IndexOf(' ', StringComparison.Ordinal) + 1)..])
            .Select(line => line.Contains(" text=", StringComparison.Ordinal)
                ? line[..line.IndexOf(" text=", StringComparison.Ordinal)] : line)];

    [Fact]
    public void AFocusMoveCutsTheLineBeforeItAndStartsAtOnce()
    {
        policy.Announce(Line("Attack, 1 of 5", SpeechKind.Navigation, interrupt: true));
        progress.Speaking = true;
        policy.Announce(Line("Skill, 2 of 5", SpeechKind.Navigation, interrupt: true));

        Assert.Equal(
            [
                "queued id=1 ctx=other kind=Navigation set=none held=0 ahead=0 chars=14 words=4",
                "started id=1 mode=interrupt",
                "queued id=2 ctx=other kind=Navigation set=none held=0 ahead=1 chars=13 words=4",
                "cut ids=1 by=line:2 speaking=unknown",
                "started id=2 mode=interrupt",
            ],
            Events());
    }

    [Fact]
    public void ALineThePolicyHoldsIsQueuedWithTheDepthAheadAndStartsWhenSpeechEnds()
    {
        policy.Announce(Line("Door, in reach", SpeechKind.Navigation, interrupt: true));
        progress.Speaking = true;
        policy.Announce(Line("Hit, 120", SpeechKind.BattleEvent));
        policy.Announce(Line("Hit, 80", SpeechKind.Notice));
        progress.Speaking = false;
        clock.Advance(PacedBackend.Settle);
        clock.Tick();

        var events = Events();
        Assert.Contains("queued id=2 ctx=other kind=BattleEvent set=none held=0 ahead=1 chars=8 words=2", events);
        Assert.Contains("queued id=3 ctx=other kind=Notice set=none held=1 ahead=1 chars=7 words=2", events);
        Assert.Contains("finished ids=1", events);
        Assert.Contains("started id=2 mode=queue", events);
    }

    [Fact]
    public void ALineThePolicyReplacesIsDroppedAsReplaced()
    {
        policy.Announce(Line("Menu", SpeechKind.Navigation, interrupt: true));
        progress.Speaking = true;
        policy.Announce(Line("Hit, 120", SpeechKind.BattleEvent));
        policy.Announce(Line("Hit, 80", SpeechKind.BattleEvent));

        Assert.Contains("dropped id=2 why=replaced", Events());
    }

    [Fact]
    public void AMoveHeldBehindTheResultsLineIsLoggedHeldNotAsACut()
    {
        // #1450: the results line is kept from the player's own move; the log shows the move waiting, the earlier one
        // replaced, and no cut.
        policy.Announce(new Announcement("Gained 119 experience", Interrupt: false)
        {
            Kind = SpeechKind.BattleEvent,
            Lasting = true,
            Set = new SpeechSet("results") { Kept = true },
        });
        progress.Speaking = true;
        policy.Announce(Line("Items, 2 of 6", SpeechKind.Navigation, interrupt: true));
        policy.Announce(Line("Skills, 3 of 6", SpeechKind.Navigation, interrupt: true));
        progress.Speaking = false;
        clock.Advance(PacedBackend.Settle);
        clock.Tick();

        var events = Events();
        Assert.DoesNotContain(events, line => line.StartsWith("cut ", StringComparison.Ordinal));
        Assert.Contains("dropped id=2 why=replaced", events);
        Assert.Contains("started id=3 mode=queue", events);
    }

    [Fact]
    public void ThePolicysOtherCutsAndDropsAreLoggedWithTheirCause()
    {
        // #1450 item 3: an urgent line's cut, the target rule's drop (#1448) and a focus move's drop of help lines.
        policy.Announce(Line("Sword Foe", SpeechKind.Target, interrupt: true));
        progress.Speaking = true;
        policy.Announce(Line("Select a target.", SpeechKind.Help));
        policy.Announce(Line("Spear Foe", SpeechKind.Target));
        policy.Announce(Line("Bow Foe", SpeechKind.Target, interrupt: true));
        policy.Announce(Line("Ambushed", SpeechKind.Urgent));
        policy.Announce(Line("Attack, 1 of 5", SpeechKind.Navigation, interrupt: true));

        var events = Events();
        Assert.Contains("dropped id=3 why=target", events);
        Assert.Contains("cut ids=1 by=line:4 speaking=unknown", events);
        Assert.Contains("cut ids=4 by=line:5 speaking=unknown", events);
        Assert.Contains("dropped id=2 why=focus", events);
    }

    // #1091: status lines folded into one start under the first one's id; the others are logged as folded.
    [Fact]
    public void FoldedStatusLinesStartUnderTheFirstOnesId()
    {
        policy.Announce(Line("Gallica: Let's go!", SpeechKind.Dialogue, interrupt: true));
        progress.Speaking = true;
        policy.Announce(StatusLine.Of("Old Town", StatusLine.Area, lasting: true));
        policy.Announce(StatusLine.Of("Watersday", StatusLine.Date, lasting: true));
        progress.Speaking = false;
        clock.Advance(PacedBackend.Settle);
        clock.Tick();

        var events = Events();
        Assert.Contains("started id=2 mode=queue", events);
        Assert.Contains("dropped id=3 why=folded", events);
        Assert.DoesNotContain(events, line => line.StartsWith("queued id=4", StringComparison.Ordinal));
    }

    [Fact]
    public void AnExactRepeatIsDroppedAsARepeat()
    {
        policy.Announce(Line("Person, in reach", SpeechKind.Callout));
        policy.Announce(Line("Person, in reach", SpeechKind.Callout));

        Assert.Contains("dropped id=2 why=repeat", Events());
    }

    [Fact]
    public void AWaitingLineTooOldAtItsTurnIsDroppedAsStale()
    {
        policy.Announce(Line("Menu", SpeechKind.Navigation, interrupt: true));
        progress.Speaking = true;
        policy.Announce(Line("A tip", SpeechKind.Notice));
        clock.Advance(SpeechPolicy.StaleAfter + TimeSpan.FromSeconds(1));
        progress.Speaking = false;
        clock.Tick();

        Assert.Contains("dropped id=2 why=stale", Events());
    }

    [Fact]
    public void TheStopKeyCutsWhatSpeaksAndDropsWhatWaits()
    {
        policy.Announce(Line("Menu", SpeechKind.Navigation, interrupt: true));
        progress.Speaking = true;
        policy.Announce(Line("A tip", SpeechKind.Notice));

        stoppable.StopAll();

        var events = Events();
        Assert.Contains("cut ids=1 by=stop-key speaking=unknown", events);
        Assert.Contains("dropped id=2 why=stop", events);
    }

    [Fact]
    public void APressWithNoLineCutsAsAPress()
    {
        policy.Announce(Line("Long description", SpeechKind.Key, interrupt: true));
        clock.Advance(StoppableAnnouncer.PressWait);
        stoppable.StopBeforeNextLine();
        clock.Advance(StoppableAnnouncer.PressWait);
        clock.Tick();

        Assert.Contains("cut ids=1 by=press speaking=unknown", Events());
    }

    [Fact]
    public void APresssLineCutsAsThePressAndStartsAtOnce()
    {
        policy.Announce(Line("Long description", SpeechKind.Notice));
        clock.Advance(PacedBackend.Settle); // Past the policy's settle, so the next line isn't held behind it.
        stoppable.StopBeforeNextLine();
        policy.Announce(Line("Items", SpeechKind.Notice));

        var events = Events();
        Assert.Contains("cut ids=1 by=press speaking=unknown", events);
        Assert.Contains("started id=2 mode=interrupt", events);
    }

    [Fact]
    public void ASourceStoppingItsLineCutsAsTheSource()
    {
        var source = stoppable.Source();
        source.Through(policy).Announce(Line("Gallica's line", SpeechKind.Dialogue, interrupt: true));
        source.Shown();

        source.StopSpeaking();

        Assert.Contains("cut ids=1 by=source speaking=unknown", Events());
    }

    [Fact]
    public void ALineWithNoKindIsTimedToo()
    {
        policy.Announce(new Announcement("Loaded", Interrupt: false));

        Assert.Equal(
            ["queued id=1 ctx=other kind=none set=none held=0 ahead=0 chars=6 words=1", "started id=1 mode=queue"],
            Events());
    }

    private sealed class Progress : ISpeechProgress
    {
        public bool? Speaking { get; set; }

        public long Cuts => 0;

        public bool? IsSpeaking() => Speaking;
    }
}
