namespace Metaphor.Core;

/// <summary>The mod's time (#1872): now is a millisecond clock (<c>GameReads.Clock</c>, which dev mode records and a
/// replay answers from the recording), and timers run where <paramref name="timers"/> runs them (the thread pool in
/// the game, the recording's timer entries in a replay). Features take it from the feature context, never from the
/// system, so a replay moves their time as the recorded run's moved.</summary>
/// <param name="milliseconds">The clock, in milliseconds.</param>
/// <param name="timers">Makes the timers; only its <see cref="TimeProvider.CreateTimer"/> is used.</param>
public sealed class ClockTime(Func<long> milliseconds, TimeProvider timers) : TimeProvider
{
    private readonly Func<long> milliseconds = milliseconds ?? throw new ArgumentNullException(nameof(milliseconds));
    private readonly TimeProvider timers = timers ?? throw new ArgumentNullException(nameof(timers));

    /// <summary>Timestamps are the clock's milliseconds.</summary>
    public override long TimestampFrequency => 1000;

    /// <inheritdoc/>
    public override long GetTimestamp() => milliseconds();

    /// <summary>The clock's milliseconds after the Unix epoch: the features only take differences of it.</summary>
    public override DateTimeOffset GetUtcNow() => DateTimeOffset.UnixEpoch.AddMilliseconds(milliseconds());

    /// <inheritdoc/>
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) =>
        timers.CreateTimer(callback, state, dueTime, period);
}
