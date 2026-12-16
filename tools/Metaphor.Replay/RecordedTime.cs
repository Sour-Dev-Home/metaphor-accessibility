namespace Metaphor.Replay;

/// <summary>The recording's own time, for what the hook layer times by the system's clock (#1991): the stoppable
/// announcer's wait after a press. A replay reaches the next line at once, so by the real clock every line would be the
/// one the press brought up, and interrupt. A timer fires as the recording passes its time.</summary>
internal sealed class RecordedTime : TimeProvider
{
    private readonly List<Waiting> timers = [];
    private long now;

    public override long TimestampFrequency => 1000;

    public override long GetTimestamp() => now;

    /// <summary>Moves to <paramref name="milliseconds"/>, firing each timer due on the way, the first due first.</summary>
    public void MoveTo(long milliseconds)
    {
        while (timers.Where(timer => timer.Due <= milliseconds).MinBy(timer => timer.Due) is { } due)
        {
            now = Math.Max(now, due.Due);
            due.Fire();
        }
        now = Math.Max(now, milliseconds);
    }

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = new Waiting(this, () => callback(state));
        timer.Change(dueTime, period);
        return timer;
    }

    // Fires once: nothing it times repeats.
    private sealed class Waiting(RecordedTime time, Action fire) : ITimer
    {
        public long Due { get; private set; }

        public void Fire()
        {
            time.timers.Remove(this);
            fire();
        }

        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            time.timers.Remove(this);
            if (dueTime != Timeout.InfiniteTimeSpan)
            {
                Due = time.now + (long)dueTime.TotalMilliseconds;
                time.timers.Add(this);
            }
            return true;
        }

        public void Dispose() => time.timers.Remove(this);

        public ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
