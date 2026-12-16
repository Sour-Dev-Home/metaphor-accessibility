using Metaphor.Core.Recording;

namespace Metaphor.Replay;

/// <summary>The mod's timers in a replay (#1872): none fires on its own. A recording's timer entry
/// (<see cref="RecordedTimers"/>) fires the armed timer its type made, the one due first, where the game fired it; a
/// type with none armed fires nothing, and the determinism check finds what that changed.</summary>
/// <param name="now">The replay's time, in milliseconds, to order one type's timers by when each is due.</param>
public sealed class ReplayTimers(Func<long> now) : TimeProvider
{
    private readonly List<Timer> timers = [];
    private readonly Lock gate = new();

    /// <inheritdoc/>
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        ArgumentNullException.ThrowIfNull(callback);
        var timer = new Timer(this, RecordedTimers.Owner(callback), callback, state);
        timer.Change(dueTime, period);
        lock (gate)
        {
            timers.Add(timer);
        }
        return timer;
    }

    /// <summary>Fires the armed timer <paramref name="owner"/> made that is due first; false when it has none.</summary>
    public bool Fire(string owner)
    {
        Timer? next;
        lock (gate)
        {
            next = timers.Where(timer => timer.Owner == owner && timer.DueAt is not null)
                .OrderBy(timer => timer.DueAt).FirstOrDefault();
        }
        next?.Run();
        return next is not null;
    }

    /// <summary>The first timer past due whose maker <paramref name="recorded"/> doesn't know, or null: a timer the mod
    /// got after the recording was made has no entry to fire it (#2101). Past due, not due now, since what happens now
    /// may still put it off.</summary>
    internal (string Owner, Action Run)? NextDue(Func<string, bool> recorded)
    {
        ArgumentNullException.ThrowIfNull(recorded);
        lock (gate)
        {
            var at = now();
            return timers.Where(timer => timer.DueAt < at && !recorded(timer.Owner)).OrderBy(timer => timer.DueAt)
                .FirstOrDefault() is { } due ? (due.Owner, due.Run) : null;
        }
    }

    private sealed class Timer(ReplayTimers timers, string owner, TimerCallback callback, object? state) : ITimer
    {
        private TimeSpan period = Timeout.InfiniteTimeSpan;

        public string Owner => owner;

        public long? DueAt { get; private set; }

        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            this.period = period;
            DueAt = dueTime == Timeout.InfiniteTimeSpan ? null : timers.Now() + (long)dueTime.TotalMilliseconds;
            return true;
        }

        public void Run()
        {
            DueAt = period == Timeout.InfiniteTimeSpan || period <= TimeSpan.Zero
                ? null
                : (DueAt ?? timers.Now()) + (long)period.TotalMilliseconds;
            callback(state);
        }

        public void Dispose()
        {
            DueAt = null;
            lock (timers.gate)
            {
                timers.timers.Remove(this);
            }
        }

        public ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }
    }

    private long Now() => now();
}
