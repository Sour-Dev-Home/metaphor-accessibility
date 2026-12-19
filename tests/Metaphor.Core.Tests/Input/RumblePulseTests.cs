using Metaphor.Core.Input;
using Metaphor.Core.Tests.Announcements;

namespace Metaphor.Core.Tests.Input;

/// <summary>The rumble pulse (#915): motors start and stop on the timer, never on the caller's thread, and a failed
/// motor call is logged, never thrown.</summary>
[Trait("Category", "Unit")]
public sealed class RumblePulseTests : IDisposable
{
    private readonly ManualClock clock = new();
    private readonly RecordingMotors motors = new();
    private readonly List<string> logged = [];
    private readonly RumblePulse pulse;

    public RumblePulseTests() => pulse = new RumblePulse(motors, clock, logged.Add);

    public void Dispose() => pulse.Dispose();

    [Fact]
    public void APulseStartsOnTheTimerAndStopsAfterItsLength()
    {
        pulse.Pulse(0x6000, 0, TimeSpan.FromMilliseconds(120));

        Assert.Empty(motors.Calls); // Not on the caller's thread.
        clock.Tick();
        Assert.Equal([(0x6000, 0)], motors.Calls);
        Assert.True(clock.AnyRunning); // The stop is set.
        clock.Advance(TimeSpan.FromMilliseconds(120));
        clock.Tick();
        Assert.Equal([(0x6000, 0), (0, 0)], motors.Calls);
        clock.Tick(); // A stray fire after the stop does nothing.
        Assert.Equal([(0x6000, 0), (0, 0)], motors.Calls);
    }

    [Fact]
    public void APulseDuringAnotherReplacesIt()
    {
        pulse.Pulse(0x6000, 0, TimeSpan.FromMilliseconds(120));
        clock.Tick();
        clock.Advance(TimeSpan.FromMilliseconds(50));
        pulse.Pulse(0, 0x4000, TimeSpan.FromMilliseconds(80));
        clock.Tick();
        clock.Advance(TimeSpan.FromMilliseconds(80));
        clock.Tick();

        Assert.Equal([(0x6000, 0), (0, 0x4000), (0, 0)], motors.Calls);
    }

    [Fact]
    public void AStaleCallbackBeforeTheStopTimeLeavesThePulseRunning()
    {
        // Each timer change can queue its own callback: one that lands early must not cut the pulse short.
        pulse.Pulse(0x6000, 0, TimeSpan.FromMilliseconds(120));
        clock.Tick();
        clock.Advance(TimeSpan.FromMilliseconds(10));
        clock.Tick();

        Assert.Equal([(0x6000, 0)], motors.Calls);
        Assert.True(clock.AnyRunning);
        clock.Advance(TimeSpan.FromMilliseconds(110));
        clock.Tick();
        Assert.Equal([(0x6000, 0), (0, 0)], motors.Calls);
    }

    [Fact]
    public void AnEmptyPulseDoesNothing()
    {
        pulse.Pulse(0x6000, 0, TimeSpan.Zero);

        Assert.False(clock.AnyRunning);
        Assert.Empty(motors.Calls);
    }

    [Fact]
    public void DisposeStopsARunningPulse()
    {
        pulse.Pulse(0x6000, 0, TimeSpan.FromMilliseconds(120));
        clock.Tick();

        pulse.Dispose();
        pulse.Pulse(0x6000, 0, TimeSpan.FromMilliseconds(120));

        Assert.Equal([(0x6000, 0), (0, 0)], motors.Calls);
        Assert.False(clock.AnyRunning);
    }

    [Fact]
    public void APatternPlaysEachStepInTurnThenStops()
    {
        // #2288: a high drop's two thumps with a gap between.
        pulse.Play(new RumblePattern(
            new RumbleStep(0x7000, 0, TimeSpan.FromMilliseconds(110)),
            new RumbleStep(0, 0, TimeSpan.FromMilliseconds(90)),
            new RumbleStep(0x7000, 0, TimeSpan.FromMilliseconds(110))));

        clock.Tick();
        clock.Advance(TimeSpan.FromMilliseconds(50));
        clock.Tick(); // Early: the first step keeps running.
        Assert.Equal([(0x7000, 0)], motors.Calls);
        clock.Advance(TimeSpan.FromMilliseconds(60));
        clock.Tick();
        clock.Advance(TimeSpan.FromMilliseconds(90));
        clock.Tick();
        clock.Advance(TimeSpan.FromMilliseconds(110));
        clock.Tick();

        Assert.Equal([(0x7000, 0), (0, 0), (0x7000, 0), (0, 0)], motors.Calls);
        clock.Tick();
        Assert.Equal(4, motors.Calls.Count);
    }

    [Fact]
    public void APatternDuringAnotherReplacesItFromItsFirstStep()
    {
        pulse.Play(new RumblePattern(
            new RumbleStep(0x7000, 0, TimeSpan.FromMilliseconds(100)),
            new RumbleStep(0x7000, 0x7000, TimeSpan.FromMilliseconds(100))));
        clock.Tick();
        clock.Advance(TimeSpan.FromMilliseconds(40));
        pulse.Pulse(0, 0x4000, TimeSpan.FromMilliseconds(80));
        clock.Tick();
        clock.Advance(TimeSpan.FromMilliseconds(80));
        clock.Tick();

        // The first pattern's second step never runs.
        Assert.Equal([(0x7000, 0), (0, 0x4000), (0, 0)], motors.Calls);
    }

    // #2296: the beacon's heartbeat yields to the drop pulses, so a drop is never cut short or blurred by it.
    [Fact]
    public void AYieldingPatternDuringOrJustAfterAnAlertIsDropped()
    {
        var beat = RumblePattern.Once(0x3000, 0, TimeSpan.FromMilliseconds(100)).Yielding();
        pulse.Pulse(0x5000, 0, TimeSpan.FromMilliseconds(140));
        clock.Tick();
        clock.Advance(TimeSpan.FromMilliseconds(50));
        pulse.Play(beat); // During the alert.
        clock.Tick();
        clock.Advance(TimeSpan.FromMilliseconds(90));
        clock.Tick();
        clock.Advance(RumblePulse.QuietAfterAlert - TimeSpan.FromMilliseconds(1));
        pulse.Play(beat); // In the quiet after it.
        clock.Tick();

        Assert.Equal([(0x5000, 0), (0, 0)], motors.Calls);
        clock.Advance(TimeSpan.FromMilliseconds(1));
        pulse.Play(beat); // Past the quiet: it plays.
        clock.Tick();
        Assert.Equal([(0x5000, 0), (0, 0), (0x3000, 0)], motors.Calls);
    }

    [Fact]
    public void AnAlertDuringAYieldingPatternReplacesIt()
    {
        pulse.Play(RumblePattern.Once(0x3000, 0, TimeSpan.FromMilliseconds(100)).Yielding());
        clock.Tick();
        clock.Advance(TimeSpan.FromMilliseconds(40));
        pulse.Pulse(0, 0x5000, TimeSpan.FromMilliseconds(100));
        clock.Tick();
        clock.Advance(TimeSpan.FromMilliseconds(100));
        clock.Tick();

        Assert.Equal([(0x3000, 0), (0, 0x5000), (0, 0)], motors.Calls);
    }

    [Fact]
    public void AYieldingPatternReplacesAnotherYieldingOne()
    {
        var beat = RumblePattern.Once(0x3000, 0, TimeSpan.FromMilliseconds(100)).Yielding();
        pulse.Play(beat);
        clock.Tick();
        clock.Advance(TimeSpan.FromMilliseconds(40));
        pulse.Play(RumblePattern.Once(0, 0x3000, TimeSpan.FromMilliseconds(100)).Yielding());
        clock.Tick();

        Assert.Equal([(0x3000, 0), (0, 0x3000)], motors.Calls);
    }

    [Fact]
    public void AFailedMotorCallIsLoggedNotThrown()
    {
        motors.Fail = true;
        pulse.Pulse(0x6000, 0, TimeSpan.FromMilliseconds(120));

        clock.Tick();

        Assert.Equal(["rumble failed: DllNotFoundException"], logged);
    }

    private sealed class RecordingMotors : IPadMotors
    {
        public List<(int Low, int High)> Calls { get; } = [];

        public bool Fail { get; set; }

        public void Drive(ushort low, ushort high)
        {
            if (Fail)
            {
                throw new DllNotFoundException("no xinput in a test");
            }
            Calls.Add((low, high));
        }
    }
}
