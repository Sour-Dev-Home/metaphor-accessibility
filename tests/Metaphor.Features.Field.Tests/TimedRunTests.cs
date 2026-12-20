using Metaphor.Core.Announcements;
using Metaphor.Core.Input;

namespace Metaphor.Features.Field.Tests;

/// <summary>The timed run on map 146 (#2042): when it is on, when its line is said, and what dev mode logs of a try.
/// </summary>
[Trait("Category", "Unit")]
public sealed class TimedRunTests
{
    private readonly NavField field = new() { Map = TimedRun.Map };
    private readonly Dictionary<int, bool?> flags = [];
    private readonly List<int> read = [];
    private readonly SaidList said = new();
    private readonly List<string> log = [];
    private readonly TimedRun run;
    private readonly TimedRunLine line;
    private readonly TimedRunLog runLog;
    private string? control = "the left stick";
    private long now = 1000;

    public TimedRunTests()
    {
        run = new TimedRun(field.MapId, Flag);
        line = new TimedRunLine(run.Running, said, new FreeRoamGate(field), () => control, () => now);
        runLog = new TimedRunLog(run.Running, field, Flag, log.Add, () => now);
    }

    private bool? Flag(int flag)
    {
        read.Add(flag);
        return flags.GetValueOrDefault(flag, false);
    }

    private void Set(bool? tries, bool? unfinished)
    {
        flags[TimedRun.TriesFlag] = tries;
        flags[TimedRun.UnfinishedFlag] = unfinished;
    }

    private void Pass(long milliseconds = 10)
    {
        now += milliseconds;
        line.Keys([]);
        runLog.Keys([0x41]);
    }

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    [InlineData(null, true, null)]
    [InlineData(true, null, null)]
    [InlineData(null, false, false)]
    public void TheRunIsOnWhileBothFlagsAreSet(bool? tries, bool? unfinished, bool? expected)
    {
        Set(tries, unfinished);

        Assert.Equal(expected, run.Running());
    }

    [Fact]
    public void OffTheMapTheRunIsOffWithNoFlagRead()
    {
        Set(true, true);
        field.Map = 145;
        Assert.False(run.Running());
        field.Map = null;
        Assert.Null(run.Running());

        Assert.Empty(read);
    }

    [Fact]
    public void TheLineLeavesOutAControlThatCantBeRead()
    {
        control = null;
        Set(true, true);
        Pass();

        var only = Assert.Single(said.Said);
        Assert.Equal("Timed run, about 17 seconds. You run on your own, and obstacles slow you down. " +
            "Steering only moves you sideways.", only.Text);
        Assert.False(only.Interrupt);
    }

    [Fact]
    public void TheLineCutsTheGamesOwnLinesRatherThanWaitBehindThem()
    {
        // 2026-12-17's run: the line queued behind the game's report lines, which spoke through the whole run, and was
        // dropped as stale 13.8 s later, unsaid.
        var speech = new SpeakingList();
        using var policy = new SpeechPolicy(speech, speech, () => true, TimeProvider.System);
        policy.Announce(new Announcement("Grius: Eyes forward!", Interrupt: false));
        var cutting = new TimedRunLine(run.Running, policy, new FreeRoamGate(field), () => control, () => now);
        Set(true, true);

        now += 10;
        cutting.Keys([]);

        Assert.Equal(SpeechKind.Urgent, speech.Said[^1].Kind);
        Assert.StartsWith("Timed run", speech.Said[^1].Text, StringComparison.Ordinal);
        Assert.True(speech.Said[^1].Interrupt);
    }

    // Speech that is always still speaking, as through the run's report lines.
    private sealed class SpeakingList : IAnnouncer, ISpeechProgress
    {
        public List<Announcement> Said { get; } = [];

        public long Cuts => 0;

        public void Announce(Announcement announcement) => Said.Add(announcement);

        public bool? IsSpeaking() => true;
    }

    [Fact]
    public void AnUnreadFlagDoesNotStartTheLineOver()
    {
        Set(true, true);
        Pass();
        Set(null, true);
        Pass();
        Set(true, true);
        Pass();

        Assert.Single(said.Said);
    }

    [Fact]
    public void OutsideFreeRoamTheLineWaitsOneSecondAtMost()
    {
        field.Roaming = false;
        Set(true, true);
        Pass();
        Pass(TimedRunLine.WaitMilliseconds - 1);
        Assert.Empty(said.Said);

        Pass(1);

        Assert.Single(said.Said);
    }

    [Fact]
    public void ARunThatEndsWhileTheLineWaitsIsNotSaid()
    {
        field.Roaming = false;
        Set(true, true);
        Pass();
        Set(false, true);
        field.Roaming = true;
        Pass(5000);

        Assert.Empty(said.Said);
    }

    [Fact]
    public void TheLogSamplesTheRunTenTimesASecondAndNamesEachObstacleOnce()
    {
        flags[TimedRunLog.FirstObstacleFlag + 2] = true;
        Set(true, true);
        Pass();
        Assert.Equal(["timed run: started broken=2"], log);

        field.Pose = new(-7000.5f, 0, 409, -1.57, 1.5);
        runLog.Sticks(0, 0, PadSticks.Rest.WithLeft(1, 0));
        Pass(50);
        Assert.Single(log);
        flags[TimedRunLog.FirstObstacleFlag + 18] = true;
        Pass(10);
        Assert.Equal("timed run: t=60 at=-7000.5,0,409 heading=-1.57 camera=1.5 locks=? stick=1,0 keys=41 " +
            "broke=18 fell=0", log[^1]);
        Pass(50);
        Assert.Equal(2, log.Count);
        Pass(50);

        Assert.Equal(3, log.Count);
        Assert.EndsWith("broke=none fell=0", log[^1], StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("fell")]
    [InlineData("finished")]
    [InlineData("left the map")]
    [InlineData("stopped")]
    public void TheLogSaysHowTheTryEnded(string how)
    {
        Set(true, true);
        Pass();
        flags[TimedRunLog.FellFlag] = how == "fell";
        Pass(TimedRunLog.SampleMilliseconds);
        // The game clears the fall's flag with the run's, so the log has to have seen it before.
        flags[TimedRunLog.FellFlag] = false;
        flags[TimedRunLog.FinishedFlag] = how == "finished";
        if (how == "left the map")
        {
            field.Map = 145;
        }
        Set(false, how != "finished");
        Pass(100);
        Pass(100);

        Assert.Equal($"timed run: {how} t=200", log[^1]);
        Assert.Single(log, entry => entry.EndsWith("t=200", StringComparison.Ordinal));
    }

    [Fact]
    public void TheLogHandsEveryReadOnUntouched()
    {
        var pushed = PadSticks.Rest.WithLeft(0.5, 0.5);
        int[] keys = [0x41];

        Assert.Equal(pushed, runLog.Sticks(0, 3, pushed));
        Assert.Equal(3, runLog.Pad(0, 3, true));
        Assert.Same(keys, runLog.Keys(keys));
        Assert.Equal(3, line.Pad(0, 3, true));
        Assert.Same(keys, line.Keys(keys));
    }
}
