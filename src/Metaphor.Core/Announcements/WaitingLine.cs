using System.Diagnostics.CodeAnalysis;

namespace Metaphor.Core.Announcements;

/// <summary>A line that queues behind the speech, never cuts it, and is replaced by a newer line while it still waits
/// (#253's target name: a player moving fast leaves one name, not a pile). A screen reader's queue can't take a line
/// back, so the line waits here until the speech behind <see cref="ISpeechProgress"/> has ended, then is said queued.
/// When that speech can't tell whether it is speaking, nothing can be held back: the line is said queued at once and a
/// newer one does not replace it. A line is never said interrupting, except while <see cref="PassOn"/> hands the
/// waiting to the speech policy. Thread-safe; its poll runs on the clock's timer.
/// </summary>
public sealed class WaitingLine : IDisposable
{
    /// <summary>How often a waiting line checks whether the speech has ended.</summary>
    public static readonly TimeSpan Poll = TimeSpan.FromMilliseconds(50);

    private readonly Lock gate = new();
    private readonly IAnnouncer announcer;
    private readonly ISpeechProgress progress;
    private readonly TimeProvider clock;
    private readonly SpeechKind? kind;
    private readonly List<string> waiting = [];
    private ITimer? timer;
    private long? said;
    private SpeechSet? set;
    private bool disposed;

    /// <param name="announcer">Where each line is said, queued.</param>
    /// <param name="progress">Whether the speech behind <paramref name="announcer"/> is still going.</param>
    /// <param name="clock">Times the settle after a line and runs the poll.</param>
    /// <param name="kind">The kind each line is said as (#1326); none by default.</param>
    public WaitingLine(IAnnouncer announcer, ISpeechProgress progress, TimeProvider clock, SpeechKind? kind = null)
    {
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(progress);
        ArgumentNullException.ThrowIfNull(clock);
        this.announcer = announcer;
        this.progress = progress;
        this.clock = clock;
        this.kind = kind;
    }

    /// <summary>Whether each line goes straight on, for the speech policy (#1326) to say by its kind (#1448): a
    /// <see cref="Replace"/> as a move, interrupting, in a new <see cref="SpeechSet"/>, and an <see cref="Append"/> as
    /// the next of that set, queued. Asked on each line; never when unset.</summary>
    public Func<bool> PassOn { get; init; } = () => false;

    /// <summary>Whether a line waits for the speech to end.</summary>
    public bool IsWaiting
    {
        get
        {
            lock (gate)
            {
                return waiting.Count > 0;
            }
        }
    }

    /// <summary>Says <paramref name="text"/> once the speech ends, in place of any line still waiting.</summary>
    public void Replace(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        lock (gate)
        {
            waiting.Clear();
            if (PassOn())
            {
                set = new SpeechSet("waiting line");
                Pass(text, interrupt: true);
                return;
            }
            Put(text);
        }
    }

    /// <summary>Says <paramref name="text"/> after the line waiting, or at once queued when none waits: the next of
    /// a set said together, which a newer <see cref="Replace"/> drops with the rest.</summary>
    public void Append(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        lock (gate)
        {
            if (PassOn())
            {
                waiting.Clear();
                Pass(text, interrupt: false);
            }
            else if (waiting.Count > 0)
            {
                waiting.Add(text);
            }
            else
            {
                Say(text);
            }
        }
    }

    /// <summary>Says the waiting lines if the speech has ended; the timer calls it.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "The poll runs on a timer thread, where a throw ends the game.")]
    public void Flush()
    {
        try
        {
            lock (gate)
            {
                if (waiting.Count == 0 || disposed)
                {
                    Stop();
                    return;
                }
                if (Busy())
                {
                    return;
                }
                Send();
                Stop();
            }
        }
        catch (Exception)
        {
            // Nothing to tell: the next tick tries again.
        }
    }

    public void Dispose()
    {
        lock (gate)
        {
            disposed = true;
            waiting.Clear();
            timer?.Dispose();
            timer = null;
        }
    }

    // Under the lock.
    private void Put(string text)
    {
        if (disposed)
        {
            return;
        }
        if (waiting.Count == 0 && progress.IsSpeaking() is null)
        {
            Say(text); // Can't tell: queued now, not replaceable.
            return;
        }
        waiting.Add(text);
        if (Busy())
        {
            timer ??= clock.CreateTimer(_ => Flush(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            timer.Change(Poll, Poll);
            return;
        }
        Send();
        Stop();
    }

    // Under the lock: whether the speech may still be going, counting the settle after our own line, as the backend
    // may report "not speaking" just after it started one (PacedBackend.Settle).
    private bool Busy() => progress.IsSpeaking() is true || (said is { } at && clock.GetElapsedTime(at) < PacedBackend.Settle);

    private void Send()
    {
        var lines = waiting.ToArray();
        waiting.Clear();
        foreach (var line in lines)
        {
            Say(line);
        }
    }

    private void Say(string text)
    {
        said = clock.GetTimestamp();
        announcer.Announce(new Announcement(text, Interrupt: false) { Kind = kind });
    }

    // Under the lock: straight on, for the policy to say by its kind.
    private void Pass(string text, bool interrupt)
    {
        Stop();
        if (!disposed)
        {
            announcer.Announce(new Announcement(text, interrupt) { Kind = kind, Set = set });
        }
    }

    private void Stop() => timer?.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
}
