namespace Metaphor.Core.Recording;

/// <summary>The mod's timers in dev mode (#1872, ADR 0035): each runs on <paramref name="inner"/>, and each firing is
/// written as an event, <see cref="Prefix"/> and the type that made the timer, before its callback runs, so the reads
/// the callback makes come after it, as an event's do. A replay fires the timer of that type at the entry, not by the
/// replay's own clock: the speech policy's poll, the holds' and the features' waits run where the game ran them.
/// </summary>
/// <param name="inner">Where the timers run: the system's in the game.</param>
/// <param name="recorder">Where each firing is written.</param>
public sealed class RecordedTimers(TimeProvider inner, IRecorder recorder) : TimeProvider
{
    /// <summary>The start of a timer entry's name; the rest is <see cref="Owner"/>.</summary>
    public const string Prefix = "Timer.";

    private readonly TimeProvider inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private readonly IRecorder recorder = recorder ?? throw new ArgumentNullException(nameof(recorder));

    /// <inheritdoc/>
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        ArgumentNullException.ThrowIfNull(callback);
        return inner.CreateTimer(new Fired(Owner(callback), callback, recorder).Run, state, dueTime, period);
    }

    /// <summary>The type that made a timer: the outermost type declaring its callback, a lambda's class included, or
    /// for a callback this wraps, the one it wraps.</summary>
    public static string Owner(Delegate callback)
    {
        ArgumentNullException.ThrowIfNull(callback);
        if (callback.Target is Fired fired)
        {
            return fired.Owner;
        }
        var type = callback.Method.DeclaringType;
        while (type?.DeclaringType is not null)
        {
            type = type.DeclaringType;
        }
        return type?.Name ?? "unknown";
    }

    // A firing: written, then run.
    private sealed class Fired(string owner, TimerCallback callback, IRecorder recorder)
    {
        public string Owner => owner;

        public void Run(object? state)
        {
            recorder.Add(RecordKind.Event, Prefix + owner, null, null);
            callback(state);
        }
    }
}
