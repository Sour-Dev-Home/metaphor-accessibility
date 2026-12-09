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

/// <summary>A short controller vibration for a feature's cue (#915).</summary>
public interface IPadRumble
{
    /// <summary>Runs the motors at <paramref name="low"/> and <paramref name="high"/> for <paramref name="length"/>,
    /// then stops them. A pulse during another replaces it.</summary>
    void Pulse(ushort low, ushort high, TimeSpan length);
}

/// <summary>No rumble: where the hook layer gave no motors, and in tests.</summary>
public sealed class NoPadRumble : IPadRumble
{
    public static readonly NoPadRumble Instance = new();

    private NoPadRumble()
    {
    }

    public void Pulse(ushort low, ushort high, TimeSpan length)
    {
    }
}

/// <summary>Pulses over <see cref="IPadMotors"/> (#915). Every motor call runs on a timer of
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
    private (ushort Low, ushort High, TimeSpan Length)? pending;
    // The running pulse's start (a TimeProvider timestamp) and length; set under the gate.
    private long startedAt;
    private TimeSpan runLength;
    // Written only while holding motorGate.
    private bool running;
    private bool disposed;

    public RumblePulse(IPadMotors motors, TimeProvider time, Action<string>? log = null)
    {
        ArgumentNullException.ThrowIfNull(motors);
        ArgumentNullException.ThrowIfNull(time);
        this.motors = motors;
        this.time = time;
        this.log = log;
        timer = time.CreateTimer(_ => Apply(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    public void Pulse(ushort low, ushort high, TimeSpan length)
    {
        if (length <= TimeSpan.Zero)
        {
            return;
        }
        lock (gate)
        {
            if (disposed)
            {
                return;
            }
            pending = (low, high, length);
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

    // A pending pulse starts and sets its stop time; otherwise a running one stops once that time has passed. Each
    // Change can queue its own callback, so a callback that finds the stop time ahead (a stale one, or one queued by
    // a pulse already started) sets the timer again instead of cutting the new pulse short.
    private void Apply()
    {
        lock (motorGate)
        {
            (ushort Low, ushort High, TimeSpan Length)? start;
            var stop = false;
            lock (gate)
            {
                if (disposed)
                {
                    return;
                }
                start = pending;
                pending = null;
                if (start is { } next)
                {
                    startedAt = time.GetTimestamp();
                    runLength = next.Length;
                    timer.Change(next.Length, Timeout.InfiniteTimeSpan);
                }
                else if (running)
                {
                    var left = runLength - time.GetElapsedTime(startedAt);
                    if (left > TimeSpan.Zero)
                    {
                        timer.Change(left, Timeout.InfiniteTimeSpan);
                    }
                    else
                    {
                        stop = true;
                    }
                }
            }
            if (start is { } pulse)
            {
                running = true;
                Set(pulse.Low, pulse.High);
            }
            else if (stop)
            {
                running = false;
                Set(0, 0);
            }
        }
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
