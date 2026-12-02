namespace Metaphor.Core.Tests.Announcements;

/// <summary>A clock that moves only when the test advances it, and whose timers fire only on <see cref="Tick"/>, so
/// nothing races a thread.</summary>
internal sealed class ManualClock : TimeProvider
{
    private readonly List<ManualTimer> timers = [];
    private long ticks;

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public override long GetTimestamp() => ticks;

    public void Advance(TimeSpan by) => ticks += by.Ticks;

    /// <summary>Fires every running timer once.</summary>
    public void Tick()
    {
        foreach (var timer in timers.Where(t => t.Running).ToList())
        {
            timer.Fire();
        }
    }

    /// <summary>Whether any timer is running.</summary>
    public bool AnyRunning => timers.Any(t => t.Running);

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = new ManualTimer(callback, state);
        timer.Change(dueTime, period);
        timers.Add(timer);
        return timer;
    }

    private sealed class ManualTimer(TimerCallback callback, object? state) : ITimer
    {
        public bool Running { get; private set; }

        public void Fire() => callback(state);

        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            Running = dueTime != Timeout.InfiniteTimeSpan;
            return true;
        }

        public void Dispose() => Running = false;

        public ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
