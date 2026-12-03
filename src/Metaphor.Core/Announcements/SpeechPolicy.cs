using System.Diagnostics.CodeAnalysis;

namespace Metaphor.Core.Announcements;

/// <summary>The speech policy (#1326, decisions of 2026-12-03), in front of the speech every feature speaks through.
/// While <c>speech.policy</c> is on, a line that names a <see cref="Announcement.Kind"/> is said by its kind's
/// <see cref="SpeechClass"/>, not by its own <see cref="Announcement.Interrupt"/>:
/// <list type="bullet">
/// <item>Interrupt cuts the line being said. The lines waiting their turn survive, but a focus move
/// (<see cref="SpeechKind.Navigation"/>) drops the waiting help lines, which were tied to the old focus. A line of an
/// interrupt kind that its call marks as not interrupting is the next of a set said together (a tilt line after the place
/// line), so it follows the line before it.</item>
/// <item>Queue waits until the speech has ended, first in first out, one line at a time. A newer line of a kind takes
/// the place of a waiting one of that kind (never of the one speaking). A line older than <see cref="StaleAfter"/> at
/// its turn is dropped, except urgent and <see cref="Announcement.Lasting"/> ones.</item>
/// <item>Urgent cuts anything but a dialogue line; behind one, it waits first in the queue.</item>
/// </list>
/// A line of any kind but <see cref="SpeechKind.Key"/> and <see cref="SpeechKind.Dialogue"/> that repeats the last line
/// said, exactly, within <see cref="RepeatWindow"/> is dropped silently. When the speech can't tell whether it is
/// speaking (<see cref="ISpeechProgress.IsSpeaking"/> null), nothing can be held back: a queued line is said queued at
/// once, as <see cref="WaitingLine"/> does. While the setting is off, and for a line with no kind, every line is passed on
/// unchanged, as before the policy. Thread-safe; its poll runs on the clock's timer.</summary>
public sealed class SpeechPolicy : IAnnouncer, IDisposable
{
    /// <summary>How long a line may wait for its turn before it is dropped.</summary>
    public static readonly TimeSpan StaleAfter = TimeSpan.FromSeconds(5);

    /// <summary>How soon an exact repeat of the last line said is dropped.</summary>
    public static readonly TimeSpan RepeatWindow = TimeSpan.FromSeconds(2);

    /// <summary>How often a waiting line checks whether the speech has ended.</summary>
    public static readonly TimeSpan Poll = TimeSpan.FromMilliseconds(50);

    private readonly Lock gate = new();
    private readonly IAnnouncer speech;
    private readonly ISpeechProgress progress;
    private readonly Func<bool> on;
    private readonly TimeProvider clock;
    private readonly List<(Announcement Line, long Since)> waiting = [];
    private ITimer? timer;
    private long? said;
    private string? lastText;
    private SpeechKind? lastKind;
    private bool disposed;

    /// <param name="speech">Where each line is said.</param>
    /// <param name="progress">Whether the speech behind <paramref name="speech"/> is still going.</param>
    /// <param name="on">Whether the policy is on (<c>speech.policy</c>), read on each line.</param>
    /// <param name="clock">Times the waits, the repeat window and the poll.</param>
    public SpeechPolicy(IAnnouncer speech, ISpeechProgress progress, Func<bool> on, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(speech);
        ArgumentNullException.ThrowIfNull(progress);
        ArgumentNullException.ThrowIfNull(on);
        ArgumentNullException.ThrowIfNull(clock);
        this.speech = speech;
        this.progress = progress;
        this.on = on;
        this.clock = clock;
    }

    /// <summary>How many lines wait their turn.</summary>
    public int Waiting
    {
        get
        {
            lock (gate)
            {
                return waiting.Count;
            }
        }
    }

    public void Announce(Announcement announcement)
    {
        ArgumentNullException.ThrowIfNull(announcement);
        lock (gate)
        {
            if (!on() || announcement.Kind is not { } kind)
            {
                Say(announcement);
                return;
            }
            if (!SpeechKinds.SkipsRepeatFilter(kind) && IsRepeat(announcement.Text))
            {
                return;
            }
            switch (SpeechKinds.ClassOf(kind))
            {
                case SpeechClass.Interrupt:
                    Interrupt(announcement, kind);
                    break;
                case SpeechClass.Urgent:
                    Urgent(announcement);
                    break;
                default:
                    Queue(announcement, kind);
                    break;
            }
        }
    }

    /// <summary>Drops every line waiting its turn: the player asked for silence.</summary>
    public void Clear()
    {
        lock (gate)
        {
            waiting.Clear();
            StopPoll();
        }
    }

    /// <summary>Says the next waiting line if the speech has ended; the timer calls it.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "The poll runs on a timer thread, where a throw ends the game.")]
    public void Flush()
    {
        try
        {
            lock (gate)
            {
                if (disposed || !on())
                {
                    waiting.Clear();
                }
                SayNext();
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

    // Under the lock, as the rest below.
    private void Interrupt(Announcement announcement, SpeechKind kind)
    {
        if (!announcement.Interrupt)
        {
            Say(announcement); // The next of a set, after the line before it.
            return;
        }
        if (kind == SpeechKind.Navigation)
        {
            waiting.RemoveAll(line => line.Line.Kind == SpeechKind.Help);
        }
        Say(announcement);
        SayNext();
    }

    private void Urgent(Announcement announcement)
    {
        if (lastKind == SpeechKind.Dialogue && progress.IsSpeaking() is null)
        {
            Say(announcement with { Interrupt = false }); // Can't tell or hold it back: queued behind the dialogue line.
            return;
        }
        if (lastKind != SpeechKind.Dialogue || !Busy())
        {
            Say(announcement with { Interrupt = true });
            SayNext();
            return;
        }
        var first = waiting.FindIndex(line => line.Line.Kind != SpeechKind.Urgent);
        waiting.Insert(first < 0 ? waiting.Count : first, (announcement, clock.GetTimestamp()));
        SayNext();
    }

    private void Queue(Announcement announcement, SpeechKind kind)
    {
        if (waiting.Count == 0 && progress.IsSpeaking() is null)
        {
            Say(announcement with { Interrupt = false }); // Can't tell: queued now, not replaceable.
            return;
        }
        var same = waiting.FindIndex(line => line.Line.Kind == kind);
        if (same >= 0)
        {
            waiting[same] = (announcement, clock.GetTimestamp());
        }
        else
        {
            waiting.Add((announcement, clock.GetTimestamp()));
        }
        SayNext();
    }

    // Says the first waiting line still fresh once the speech has ended, dropping stale ones; polls while any wait.
    private void SayNext()
    {
        while (waiting.Count > 0 && !Busy())
        {
            var (line, since) = waiting[0];
            waiting.RemoveAt(0);
            if (line.Kind != SpeechKind.Urgent && !line.Lasting && clock.GetElapsedTime(since) > StaleAfter)
            {
                continue;
            }
            Say(line with { Interrupt = false });
        }
        if (waiting.Count == 0 || disposed)
        {
            StopPoll();
            return;
        }
        timer ??= clock.CreateTimer(_ => Flush(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        timer.Change(Poll, Poll);
    }

    // Whether the speech may still be going, counting the settle after our own line, as the backend may report "not
    // speaking" just after it started one (PacedBackend.Settle).
    private bool Busy() =>
        progress.IsSpeaking() is true || (said is { } at && clock.GetElapsedTime(at) < PacedBackend.Settle);

    private bool IsRepeat(string text) =>
        said is { } at && clock.GetElapsedTime(at) < RepeatWindow
        && string.Equals(lastText, text.Trim(), StringComparison.Ordinal);

    private void Say(Announcement announcement)
    {
        said = clock.GetTimestamp();
        lastText = announcement.Text.Trim();
        lastKind = announcement.Kind;
        speech.Announce(announcement);
    }

    private void StopPoll() => timer?.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
}
