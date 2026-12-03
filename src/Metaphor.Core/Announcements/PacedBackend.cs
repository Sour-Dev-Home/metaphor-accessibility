using System.Diagnostics.CodeAnalysis;

namespace Metaphor.Core.Announcements;

/// <summary>Holds queued lines for a backend that replaces what it is saying, and hands each over once the line before
/// it has ended (#1327). Prism's OneCore backend plays one source on one media player, so a queued line handed to it
/// cuts the line playing: a burst of five was heard as its last line only. NVDA and SAPI keep their own queue and are
/// not paced (<c>docs/raw-sources/prism-queued-lines-2026-12-01.md</c>).
///
/// A line ends when the backend says it is no longer speaking, at least <see cref="Settle"/> after it started, or at
/// the latest after <see cref="LongestTime"/>, so a stuck "speaking" can't hold the rest for ever. An interrupting line
/// and a stop drop the held lines, as they cut the line playing. A backend that can't tell whether it is speaking is
/// not held at all, since nothing would say when to go on. Thread-safe: its poll runs on the clock's timer.</summary>
public sealed class PacedBackend : ISpeechBackend
{
    /// <summary>How often a held line checks whether the line before it has ended.</summary>
    public static readonly TimeSpan Poll = TimeSpan.FromMilliseconds(50);

    /// <summary>How long a line counts as playing, whatever the backend says: OneCore's player may report a passing
    /// state, such as opening its source, just after the line started
    /// (<c>docs/raw-sources/prism-queued-lines-2026-12-01.md</c>).</summary>
    public static readonly TimeSpan Settle = TimeSpan.FromMilliseconds(300);

    /// <summary>The backend whose speaking replaces rather than queues.</summary>
    public const string ReplacingBackend = "OneCore";

    private static readonly TimeSpan PerCharacter = TimeSpan.FromMilliseconds(150);
    private static readonly TimeSpan Base = TimeSpan.FromSeconds(2);

    private readonly Lock gate = new();
    private readonly ISpeechBackend inner;
    private readonly TimeProvider clock;
    private readonly Queue<(string Text, bool Output)> held = new();
    private ITimer? poll;
    private long started;
    private TimeSpan longest;
    private bool disposed;
    private bool keep;

    /// <param name="inner">The backend that says each line.</param>
    /// <param name="clock">Times each line and runs the poll.</param>
    public PacedBackend(ISpeechBackend inner, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(inner);
        ArgumentNullException.ThrowIfNull(clock);
        this.inner = inner;
        this.clock = clock;
    }

    /// <summary>The backend paced when it is <see cref="ReplacingBackend"/>, else the backend itself.</summary>
    [return: NotNullIfNotNull(nameof(backend))]
    public static ISpeechBackend? ForReplacing(ISpeechBackend? backend, TimeProvider clock) =>
        backend?.Name == ReplacingBackend ? new PacedBackend(backend, clock) : backend;

    /// <summary>The longest a line of this text may hold the next: a guard against a stuck "speaking", set well above
    /// any speaking rate expected so a slow voice is not cut. OneCore's own rate was not measured
    /// <c>[NEEDS VERIFICATION]</c>.</summary>
    public static TimeSpan LongestTime(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return Base + (PerCharacter * text.Length);
    }

    public string Name => inner.Name;

    public int Output(string text, bool interrupt) => Say(text, interrupt, output: true);

    public int Speak(string text, bool interrupt) => Say(text, interrupt, output: false);

    public int StopSpeaking()
    {
        lock (gate)
        {
            Clear();
            return Kept() ? 0 : inner.StopSpeaking();
        }
    }

    /// <summary>Keeps the line just handed over to its end (#1331): until then an interrupting line waits behind it in
    /// place of the held lines, and a stop drops only the held lines. For the notice of a move to this backend, which
    /// the line that failed before it and the player's next press cut on 2026-12-01e.</summary>
    public void KeepPlaying()
    {
        lock (gate)
        {
            keep = true;
        }
    }

    /// <summary>True while a line is held; otherwise the backend's answer.</summary>
    public bool? IsSpeaking()
    {
        lock (gate)
        {
            return held.Count > 0 ? true : inner.IsSpeaking();
        }
    }

    /// <summary>Drops the held lines and leaves the line playing, no longer kept: the announcer moved to another
    /// backend.</summary>
    public void DropHeld()
    {
        lock (gate)
        {
            Clear();
            keep = false;
        }
    }

    public void Dispose()
    {
        lock (gate)
        {
            if (disposed)
            {
                return;
            }
            disposed = true;
            Clear();
            poll?.Dispose();
            poll = null;
            inner.Dispose();
        }
    }

    private int Say(string text, bool interrupt, bool output)
    {
        lock (gate)
        {
            if (interrupt)
            {
                Clear();
                if (!Kept())
                {
                    return Send(text, interrupt: true, output);
                }
            }
            else if (held.Count == 0 && !Busy())
            {
                return Send(text, interrupt: false, output);
            }
            held.Enqueue((text, output));
            poll ??= clock.CreateTimer(_ => Tick(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            poll.Change(Poll, Poll);
            return 0; // PRISM_OK: accepted, to be said in turn
        }
    }

    /// <summary>Under the lock: hands the line over and times it.</summary>
    private int Send(string text, bool interrupt, bool output)
    {
        keep = false; // Only the line kept is.
        started = clock.GetTimestamp();
        longest = LongestTime(text);
        if (output)
        {
            var status = inner.Output(text, interrupt);
            if (status != OutputRoute.NotImplemented)
            {
                return status;
            }
        }
        return inner.Speak(text, interrupt);
    }

    /// <summary>Under the lock: whether the line last handed over may still be playing.</summary>
    private bool Busy()
    {
        if (inner.IsSpeaking() is not { } speaking)
        {
            return false; // Can't tell: not paced.
        }
        var elapsed = clock.GetElapsedTime(started);
        return elapsed < longest && (speaking || elapsed < Settle);
    }

    /// <summary>Under the lock: whether the line kept (<see cref="KeepPlaying"/>) may still be playing.</summary>
    private bool Kept() => keep = keep && Busy();

    [SuppressMessage("Design", "CA1031", Justification = "The poll runs on a timer thread, where a throw ends the game.")]
    private void Tick()
    {
        try
        {
            lock (gate)
            {
                if (held.Count == 0 || disposed)
                {
                    poll?.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
                    return;
                }
                if (Busy())
                {
                    return;
                }
                var line = held.Dequeue();
                if (Send(line.Text, interrupt: false, line.Output) == OneCallAtATime.Busy)
                {
                    // Another call into the library is in flight (#1334): first again, for the next tick.
                    var rest = held.ToArray();
                    held.Clear();
                    held.Enqueue(line);
                    foreach (var later in rest)
                    {
                        held.Enqueue(later);
                    }
                    return;
                }
                if (held.Count == 0)
                {
                    poll?.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
                }
            }
        }
        catch (Exception)
        {
            // Nothing to tell: the next tick tries the next line.
        }
    }

    /// <summary>Under the lock: forgets the held lines and stops the poll.</summary>
    private void Clear()
    {
        held.Clear();
        poll?.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }
}
