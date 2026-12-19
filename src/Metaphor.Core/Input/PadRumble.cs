using System.Diagnostics.CodeAnalysis;

namespace Metaphor.Core.Input;

/// <summary>The pads' two motors, as the hook layer drives them (#915): XInput's left, low-frequency motor and its
/// right, high-frequency one, each 0 (off) to 65,535 (full), on every connected pad
/// (<c>docs/raw-sources/xinput-set-state-2026-12-09.md</c>). The mod calls XInput itself and patches no game code
/// (<c>docs/findings/pad-rumble-pipeline-static.md</c>).</summary>
public interface IPadMotors
{
    /// <summary>Sets both motors on every connected pad until the next call.</summary>
    void Drive(ushort low, ushort high);
}

/// <summary>A short controller vibration for a feature's cue (#915, #2288).</summary>
public interface IPadRumble
{
    /// <summary>Runs the motors through <paramref name="pattern"/>'s steps, then stops them. A pattern during another
    /// replaces it, except that one that yields (<see cref="RumblePattern.Yields"/>) is dropped during or just after one
    /// that doesn't (#2296).</summary>
    void Play(RumblePattern pattern);
}

/// <summary>One-step rumbles (#915).</summary>
public static class PadRumbleExtensions
{
    /// <summary>Runs <paramref name="rumble"/>'s motors at <paramref name="low"/> and <paramref name="high"/> for
    /// <paramref name="length"/>, then stops them: a one-step <see cref="IPadRumble.Play"/>. A length of zero or less
    /// does nothing.</summary>
    public static void Pulse(this IPadRumble rumble, ushort low, ushort high, TimeSpan length)
    {
        ArgumentNullException.ThrowIfNull(rumble);
        if (length > TimeSpan.Zero)
        {
            rumble.Play(RumblePattern.Once(low, high, length));
        }
    }
}

/// <summary>No rumble: where the hook layer gave no motors, and in tests.</summary>
public sealed class NoPadRumble : IPadRumble
{
    public static readonly NoPadRumble Instance = new();

    private NoPadRumble()
    {
    }

    public void Play(RumblePattern pattern)
    {
    }
}

/// <summary>Plays patterns over <see cref="IPadMotors"/> (#915, #2288). Every motor call runs on a timer of
/// <see cref="TimeProvider"/>, never on the caller's thread, so a feature calling from the game's input read never
/// waits on the driver; the calls are made one at a time, in order.</summary>
public sealed class RumblePulse : IPadRumble, IDisposable
{
    private readonly Lock gate = new();
    private readonly Lock motorGate = new();
    private readonly IPadMotors motors;
    private readonly Action<string>? log;
    private readonly TimeProvider time;
    private readonly ITimer timer;
    private RumblePattern? pending;
    // When the last alert (a pattern that doesn't yield) was asked for, and how long yielding ones are dropped after
    // that; set under the gate.
    private long alertAt;
    private TimeSpan alertHold;
    // The running pattern, its step, and that step's start (a TimeProvider timestamp) and length; set under the gate.
    private RumblePattern? playing;
    private int step;
    private long startedAt;
    private TimeSpan runLength;
    // Written only while holding motorGate.
    private bool running;
    private bool disposed;

    /// <summary>How long after an alert ends that a yielding pattern is still dropped (#2296), so the two are felt as
    /// separate things: about three of the heartbeat's beats' length, the mod's own choice, <c>[NEEDS VERIFICATION]</c>
    /// by hand.</summary>
    public static readonly TimeSpan QuietAfterAlert = TimeSpan.FromMilliseconds(300);

    public RumblePulse(IPadMotors motors, TimeProvider time, Action<string>? log = null)
    {
        ArgumentNullException.ThrowIfNull(motors);
        ArgumentNullException.ThrowIfNull(time);
        this.motors = motors;
        this.time = time;
        this.log = log;
        timer = time.CreateTimer(_ => Apply(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    public void Play(RumblePattern pattern)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        lock (gate)
        {
            if (disposed)
            {
                return;
            }
            if (!pattern.Yields)
            {
                (alertAt, alertHold) = (time.GetTimestamp(), pattern.Length + QuietAfterAlert);
            }
            else if (time.GetElapsedTime(alertAt) < alertHold)
            {
                return;
            }
            pending = pattern;
            timer.Change(TimeSpan.Zero, Timeout.InfiniteTimeSpan);
        }
    }

    /// <summary>Stops the timer and the motors.</summary>
    public void Dispose()
    {
        lock (gate)
        {
            if (disposed)
            {
                return;
            }
            disposed = true;
            pending = null;
            timer.Dispose();
        }
        lock (motorGate)
        {
            if (running)
            {
                running = false;
                Set(0, 0);
            }
        }
    }

    // A pending pattern starts its first step and sets its stop time; otherwise a running step, once that time has
    // passed, gives way to the next step or, after the last, stops. Each Change can queue its own callback, so a
    // callback that finds the stop time ahead (a stale one, or one queued by a step already started) sets the timer
    // again instead of cutting the new step short.
    private void Apply()
    {
        lock (motorGate)
        {
            RumbleStep? start = null;
            var stop = false;
            lock (gate)
            {
                if (disposed)
                {
                    return;
                }
                if (pending is { } next)
                {
                    pending = null;
                    playing = next;
                    step = 0;
                    start = Begin(next.Steps[0]);
                }
                else if (running)
                {
                    var left = runLength - time.GetElapsedTime(startedAt);
                    if (left > TimeSpan.Zero)
                    {
                        timer.Change(left, Timeout.InfiniteTimeSpan);
                    }
                    else if (playing is { } pattern && step + 1 < pattern.Steps.Count)
                    {
                        step++;
                        start = Begin(pattern.Steps[step]);
                    }
                    else
                    {
                        playing = null;
                        stop = true;
                    }
                }
            }
            if (start is { } now)
            {
                running = true;
                Set(now.Low, now.High);
            }
            else if (stop)
            {
                running = false;
                Set(0, 0);
            }
        }
    }

    // Under the gate: starts the clock on one step and sets the timer for its end.
    private RumbleStep Begin(RumbleStep next)
    {
        startedAt = time.GetTimestamp();
        runLength = next.Length;
        timer.Change(next.Length, Timeout.InfiniteTimeSpan);
        return next;
    }

    [SuppressMessage("Design", "CA1031", Justification = "A failed motor call runs on a timer thread; it must never " +
        "reach the game, so it is logged and dropped.")]
    private void Set(ushort low, ushort high)
    {
        try
        {
            motors.Drive(low, high);
        }
        catch (Exception e)
        {
            log?.Invoke($"rumble failed: {e.GetType().Name}");
        }
    }
}
