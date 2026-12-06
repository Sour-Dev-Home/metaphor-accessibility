using System.Globalization;
using Metaphor.Core.Announcements;

namespace Metaphor.Core.Tests.Announcements;

/// <summary>#1699: on NVDA a waiting line goes once the speech said so far should have ended, plus a margin, even while
/// NVDA still says it speaks. Replays the two sequences of the by-ear run of 2026-12-05 (run 3), from its speech timing
/// log: the stamps and each line's length, with NVDA reporting "speaking" past every estimate.</summary>
[Trait("Category", "Unit")]
public sealed class SpeakingEstimateTests : IDisposable
{
    private readonly ManualClock clock = new();
    private readonly RecordingAnnouncer said = new();
    private readonly Progress progress = new() { Speaking = false };
    private readonly List<string> log = [];
    private SpeechTiming? timing;
    private SpeechPolicy? policy;
    private long now;

    public void Dispose()
    {
        policy?.Dispose();
        timing?.Dispose();
    }

    // The chain as the mod wires it, its log stamped from the run's own clock at <paramref name="start"/>.
    private void Start(long start, bool estimates)
    {
        now = start;
        timing = new SpeechTiming(log.Add, progress, clock, text => text, start);
        var stoppable = new StoppableAnnouncer(said, () => { }, progress, clock) { Timing = timing };
        policy = new SpeechPolicy(stoppable, progress, () => true, clock) { Timing = timing, Estimates = () => estimates };
    }

    private static Announcement Action(int chars, int set) =>
        new(Text(chars), Interrupt: false)
        {
            Kind = SpeechKind.BattleEvent,
            Lasting = true,
            Set = new SpeechSet($"action {set}"),
        };

    private static Announcement NoKind(int chars) => new(Text(chars), Interrupt: false);

    private static Announcement Target(int chars) =>
        new(Text(chars), Interrupt: true) { Kind = SpeechKind.Target, Set = new SpeechSet("waiting line") };

    private static string Text(int chars) => new('a', chars);

    // Runs the clock to <paramref name="at"/> in polls, then says the line; NVDA speaks from then on.
    private void At(long at, Announcement? line = null)
    {
        while (now + 50 <= at)
        {
            now += 50;
            clock.Advance(TimeSpan.FromMilliseconds(50));
            clock.Tick();
        }
        clock.Advance(TimeSpan.FromMilliseconds(at - now));
        now = at;
        if (line is not null)
        {
            policy!.Announce(line);
            progress.Speaking = true;
        }
    }

    // When the line with this log id was handed to NVDA, started or sent behind others.
    private long HandedOver(int id) =>
        long.Parse(
            log.Single(line => line.EndsWith($" started id={id} mode=queue", StringComparison.Ordinal)
                || line.Contains($" sent id={id} ", StringComparison.Ordinal)).Split(' ')[0],
            CultureInfo.InvariantCulture);

    private static long Ms(TimeSpan span) => (long)span.TotalMilliseconds;

    private static readonly long Poll = Ms(SpeechPolicy.Poll);

    private static long Margin => Ms(SpeakingEstimate.Margin);

    private static long Estimate(int chars) => Ms(SpeakingEstimate.Of(Text(chars)));

    // Lines 205-215: an action line (55 chars), then a heal line (15) held behind it and a 42-character line with no
    // kind sent straight to NVDA's queue. NVDA said "speaking" until a press at 152408; the heal line started at 152443.
    [Fact]
    public void TheHealLineStartsWhenTheTwoLinesAheadShouldHaveEnded()
    {
        Start(143569, estimates: true);
        At(143569, Action(55, 6));
        At(144269, Action(15, 7));
        At(144338, NoKind(42));
        At(152408);

        var due = 143569 + Estimate(55) + Estimate(42) + Margin;
        Assert.InRange(HandedOver(2), due, due + Poll);
    }

    // Lines 326-340: an action line (56 chars), two lines held (17, 15), one with no kind sent (25) and the next turn's
    // target line (30) queued behind; NVDA said "speaking" until 328827, and the target line was dropped stale.
    [Fact]
    public void EachHeldLineStartsWithinItsEstimateAndTheTargetLineIsSaid()
    {
        Start(319672, estimates: true);
        At(319672, Action(56, 24));
        At(320352, Action(17, 25));
        At(321846, Action(15, 26));
        At(321884, NoKind(25));
        At(322180, Target(30));
        At(335000);

        var first = 319672 + Estimate(56) + Estimate(25) + Margin;
        Assert.InRange(HandedOver(2), first, first + Poll);
        Assert.InRange(HandedOver(3), HandedOver(2), HandedOver(2) + Estimate(17) + Margin + Poll);
        Assert.InRange(HandedOver(5), HandedOver(3), HandedOver(3) + Estimate(15) + Margin + Poll);
        Assert.DoesNotContain(log, line => line.Contains(" dropped ", StringComparison.Ordinal));
        Assert.Equal(5, said.Said.Count);
    }

    // OneCore, paced by PacedBackend, and every backend but NVDA keep the backend's own answer: the held line waits for
    // the end, however late.
    [Fact]
    public void WithoutTheEstimateTheHeldLineWaitsForTheEnd()
    {
        Start(143569, estimates: false);
        At(143569, Action(55, 6));
        At(144269, Action(15, 7));
        At(144338, NoKind(42));
        At(152400);
        Assert.Equal(2, said.Said.Count);

        progress.Speaking = false;
        At(152408 + Ms(PacedBackend.Settle) + Poll);

        Assert.Equal(3, said.Said.Count);
    }

    [Fact]
    public void OnlyNvdaIsEstimated()
    {
        static bool Applies(string name) => SpeakingEstimate.Applies(
            new SwitchingAnnouncer(new FakeSpeechBackend(name), null, () => null, _ => { }, new ManualClock(), _ => { }));

        Assert.True(Applies("NVDA"));
        Assert.False(Applies(PacedBackend.ReplacingBackend));
        Assert.False(Applies("SAPI"));
        Assert.False(SpeakingEstimate.Applies(SpeechProgress.CantTell));
    }

    [Fact]
    public void TheEstimateIsSixtyMillisecondsACharacter() =>
        Assert.Equal(TimeSpan.FromMilliseconds(3300), SpeakingEstimate.Of(Text(55)));

    private sealed class Progress : ISpeechProgress
    {
        public bool? Speaking { get; set; }

        public long Cuts => 0;

        public bool? IsSpeaking() => Speaking;
    }
}
