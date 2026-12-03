using Metaphor.Core.Announcements;

namespace Metaphor.Core.Tests.Announcements;

/// <summary>No two calls into the speech library at once (#1334): probes run on real threads here, and the screen
/// reader they look for hangs until the test lets it answer.</summary>
[Trait("Category", "Unit")]
public sealed class OneCallAtATimeTests : IDisposable
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    private readonly ManualClock clock = new();
    private readonly List<string> log = [];
    private readonly List<Thread> probes = [];
    private readonly ManualResetEventSlim answer = new();
    private readonly Overlap overlap = new();
    private readonly Tracked voice;

    public OneCallAtATimeTests() => voice = new Tracked("SAPI", overlap);

    public void Dispose()
    {
        answer.Set();
        foreach (var probe in probes)
        {
            probe.Join(Patience);
        }
        answer.Dispose();
    }

    [Fact]
    public void AProbeStuckInTheLibraryIsNotJoinedByASecond()
    {
        var speech = StartWithAStuckProbe();

        clock.Advance(SwitchingAnnouncer.ProbeTimeout);
        speech.Announce(new Announcement("still waiting", Interrupt: false));
        answer.Set();
        JoinProbes();

        Assert.Single(probes);
        Assert.Equal(1, overlap.Most);
        Assert.Contains(log, line => line.Contains("no answer for 30 s", StringComparison.Ordinal));
    }

    [Fact]
    public void ALineDuringAProbeWaitsItsTurnAndNeverOverlapsIt()
    {
        var speech = StartWithAStuckProbe();

        speech.Announce(new Announcement("during", Interrupt: false));
        _ = speech.IsSpeaking();
        answer.Set();
        JoinProbes();

        Assert.Equal(1, overlap.Most);
        Assert.Equal(["first", "during"], voice.Said); // It waited its turn rather than being lost.
    }

    [Fact]
    public void LinesWaitingTheirTurnGoOutInOrderBeforeTheNext()
    {
        var speech = StartWithAStuckProbe();
        speech.Announce(new Announcement("during", Interrupt: false));
        speech.Announce(new Announcement("also during", Interrupt: false));
        answer.Set();
        JoinProbes();
        speech.Announce(new Announcement("after", Interrupt: false));

        Assert.Equal(["first", "during", "also during", "after"], voice.Said);
        Assert.DoesNotContain(log, line => line.Contains("returned", StringComparison.Ordinal)); // Not failures.
    }

    [Fact]
    public void AStopDropsTheLinesWaitingTheirTurn()
    {
        var speech = StartWithAStuckProbe();
        speech.Announce(new Announcement("during", Interrupt: false));
        speech.StopSpeaking();
        answer.Set();
        JoinProbes();

        Assert.Equal(["first"], voice.Said);
    }

    [Fact]
    public void AProbeThatNeverStartedIsStillReplaced()
    {
        var queued = new List<Action>();
        var speech = new SwitchingAnnouncer(null, voice, Find, log.Add, clock, queued.Add);
        clock.Advance(SwitchingAnnouncer.ProbeInterval);
        speech.Announce(new Announcement("queued", Interrupt: false));
        clock.Advance(SwitchingAnnouncer.ProbeTimeout);
        speech.Announce(new Announcement("again", Interrupt: false));

        Assert.Equal(2, queued.Count); // The first never ran, so nothing is in the library.
    }

    /// <summary>Starts on the Windows voice with a probe that is inside the library and won't answer yet.</summary>
    private SwitchingAnnouncer StartWithAStuckProbe()
    {
        var speech = new SwitchingAnnouncer(null, voice, Find, log.Add, clock, InBackground);
        clock.Advance(SwitchingAnnouncer.ProbeInterval);
        speech.Announce(new Announcement("first", Interrupt: false));
        Assert.True(SpinWait.SpinUntil(() => overlap.Now == 1, Patience));
        return speech;
    }

    private ISpeechBackend? Find() => overlap.During(() =>
    {
        answer.Wait(Patience);
        return (ISpeechBackend?)null;
    });

    private void InBackground(Action probe)
    {
        var thread = new Thread(() => probe()) { IsBackground = true };
        probes.Add(thread);
        thread.Start();
    }

    private void JoinProbes()
    {
        foreach (var probe in probes)
        {
            Assert.True(probe.Join(Patience));
        }
    }

    /// <summary>Counts calls in flight, and the most there ever were at once.</summary>
    private sealed class Overlap
    {
        private int now;
        private int most;

        public int Now => Volatile.Read(ref now);

        public int Most => Volatile.Read(ref most);

        public T During<T>(Func<T> call)
        {
            var inFlight = Interlocked.Increment(ref now);
            InterlockedMax(inFlight);
            try
            {
                return call();
            }
            finally
            {
                Interlocked.Decrement(ref now);
            }
        }

        private void InterlockedMax(int value)
        {
            int seen;
            while (value > (seen = Volatile.Read(ref most)) && Interlocked.CompareExchange(ref most, value, seen) != seen)
            {
            }
        }
    }

    /// <summary>A backend whose every call counts toward <see cref="Overlap"/>.</summary>
    private sealed class Tracked(string name, Overlap overlap) : ISpeechBackend
    {
        public string Name => name;

        public List<string> Said { get; } = [];

        public int Output(string text, bool interrupt) => Speak(text, interrupt);

        public int Speak(string text, bool interrupt) => overlap.During(() =>
        {
            Said.Add(text);
            return 0;
        });

        public int StopSpeaking() => overlap.During(() => 0);

        public bool? IsSpeaking() => overlap.During(() => (bool?)false);

        public void Dispose() => overlap.During(() => 0);
    }
}
