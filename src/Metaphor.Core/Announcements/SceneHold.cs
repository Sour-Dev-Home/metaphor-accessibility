using System.Diagnostics.CodeAnalysis;

namespace Metaphor.Core.Announcements;

/// <summary>The scene hold (#1705; behind <c>speech.voiceHold</c>, testing), between the speech policy and the speech:
/// while a scene or field event runs, the <see cref="SpeechKind.Status"/> lines (the area, date, mission and
/// "Autosaving") wait, so a status line queued before the event, which the policy hands on when the player advances the
/// event's line, isn't said in the middle of it. A scene runs from a <see cref="SpeechKind.Dialogue"/> line until the
/// roaming read (free roam with the controls unlocked) holds for <see cref="Settle"/>, the beacon's settle (#709: free
/// roam reads true for a moment between the lines of one scene), or until <see cref="Cap"/> after its last dialogue line,
/// so nothing is lost to a wrong read. Held lines are then said as one line, in order, each text once (#1091's fold);
/// one not lasting and held past <see cref="SpeechPolicy.StaleAfter"/> is dropped, as the policy would.
/// That the roaming read stays false through a field event's camera turns between its lines is [NEEDS VERIFICATION]:
/// the by-ear check on #1705. Every other line passes at once. Thread-safe; lines are handed on outside the lock.
/// </summary>
public sealed class SceneHold : IAnnouncer, IDisposable
{
    /// <summary>How long roaming must hold before the scene counts as over.</summary>
    public static readonly TimeSpan Settle = TimeSpan.FromSeconds(1);

    /// <summary>How long after the last dialogue line a scene counts as over whatever the roaming read says.</summary>
    public static readonly TimeSpan Cap = TimeSpan.FromSeconds(30);

    /// <summary>How often a running scene reads roaming.</summary>
    public static readonly TimeSpan Poll = TimeSpan.FromMilliseconds(100);

    private readonly Lock gate = new();
    private readonly IAnnouncer next;
    private readonly Func<bool> roaming;
    private readonly Func<bool> on;
    private readonly TimeProvider clock;
    private readonly List<(Announcement Line, long Since)> held = [];
    private readonly List<Action> dropped = [];
    private readonly Queue<Announcement> outbox = new();
    private ITimer? timer;
    private long? lastLine;
    private long? roamingSince;
    private bool draining;
    private bool disposed;

    /// <param name="next">Where each line goes on to: the speech.</param>
    /// <param name="roaming">Whether the player roams freely with the controls unlocked.</param>
    /// <param name="on">Whether the hold is on, read on each line and each poll.</param>
    /// <param name="clock">Times the settle, the cap and the poll.</param>
    public SceneHold(IAnnouncer next, Func<bool> roaming, Func<bool> on, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(next);
        ArgumentNullException.ThrowIfNull(roaming);
        ArgumentNullException.ThrowIfNull(on);
        ArgumentNullException.ThrowIfNull(clock);
        this.next = next;
        this.roaming = roaming;
        this.on = on;
        this.clock = clock;
    }

    /// <summary>Hears each release: how many lines, after how long, and why.</summary>
    public Action<string> Log { get; init; } = _ => { };

    /// <summary>How many lines wait for the scene to end.</summary>
    public int Held
    {
        get
        {
            lock (gate)
            {
                return held.Count;
            }
        }
    }

    public void Announce(Announcement announcement)
    {
        ArgumentNullException.ThrowIfNull(announcement);
        lock (gate)
        {
            if (!on() && held.Count > 0)
            {
                End("off"); // Before this line, so the held ones keep their place.
            }
            if (announcement.Kind == SpeechKind.Dialogue && on())
            {
                lastLine = clock.GetTimestamp();
                roamingSince = null;
                timer ??= clock.CreateTimer(_ => Flush(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
                timer.Change(Poll, Poll);
            }
            if (announcement.Kind == SpeechKind.Status && on() && Running())
            {
                held.Add((announcement, clock.GetTimestamp()));
                return;
            }
            outbox.Enqueue(announcement);
        }
        Drain();
        TellDropped();
    }

    /// <summary>Drops every held line, telling each: the player asked for silence.</summary>
    public void Clear()
    {
        lock (gate)
        {
            dropped.AddRange(held.Select(line => line.Line.OnDropped).OfType<Action>());
            held.Clear();
        }
        TellDropped();
    }

    public void Dispose()
    {
        lock (gate)
        {
            disposed = true;
            timer?.Dispose();
            timer = null;
        }
        Clear();
    }

    // Tells each line dropped unsaid, outside the lock, as SpeechPolicy.TellDropped.
    [SuppressMessage("Design", "CA1031", Justification = "A handler's failure must not stop the speech or the others.")]
    private void TellDropped()
    {
        Action[] told;
        lock (gate)
        {
            told = [.. dropped];
            dropped.Clear();
        }
        foreach (var handler in told)
        {
            try
            {
                handler();
            }
            catch (Exception)
            {
                // Nothing to tell: the line was dropped either way.
            }
        }
    }

    // On the timer's thread, where a throw would end the game: a failed poll is skipped and the next one tries again.
    [SuppressMessage("Design", "CA1031", Justification = "An exception on the timer thread would crash the game.")]
    private void Flush()
    {
        try
        {
            lock (gate)
            {
                if (disposed || !on())
                {
                    End("off");
                }
                else
                {
                    Running();
                }
            }
            Drain();
            TellDropped();
        }
        catch (Exception)
        {
            lock (gate)
            {
                draining = false;
            }
        }
    }

    // Under the lock: whether a scene runs, ending it (and releasing the held lines) once roaming has settled or the
    // last dialogue line is older than the cap.
    private bool Running()
    {
        if (lastLine is not { } line)
        {
            return false;
        }
        if (clock.GetElapsedTime(line) > Cap)
        {
            End("cap");
            return false;
        }
        if (!roaming())
        {
            roamingSince = null;
            return true;
        }
        roamingSince ??= clock.GetTimestamp();
        if (clock.GetElapsedTime(roamingSince.Value) < Settle)
        {
            return true;
        }
        End("scene ended");
        return false;
    }

    // Under the lock: the scene is over; the held lines go to the outbox, and the poll stops.
    private void End(string why)
    {
        if (held.Count > 0 && lastLine is { } line)
        {
            Log($"scene hold: released {held.Count} {(long)clock.GetElapsedTime(line).TotalMilliseconds} ms after the last dialogue line, {why}");
        }
        // As the policy: a line held past SpeechPolicy.StaleAfter is dropped unless lasting; the rest go as one line,
        // each text once (#1091's fold).
        Announcement? first = null;
        var texts = new List<string>();
        foreach (var (announcement, since) in held)
        {
            if (!announcement.Lasting && clock.GetElapsedTime(since) > SpeechPolicy.StaleAfter)
            {
                if (announcement.OnDropped is { } told)
                {
                    dropped.Add(told);
                }
                continue;
            }
            first ??= announcement;
            if (!texts.Contains(announcement.Text))
            {
                texts.Add(announcement.Text);
            }
        }
        if (first is not null)
        {
            outbox.Enqueue(texts.Count == 1 ? first : first with { Text = string.Join(" ", texts[..^1].Select(Sentence).Append(texts[^1])) });
        }
        held.Clear();
        lastLine = null;
        roamingSince = null;
        timer?.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    private static string Sentence(string text) =>
        text.EndsWith('.') || text.EndsWith('!') || text.EndsWith('?') ? text : text + ".";

    // Hands the outbox on, outside the lock, one line at a time and by one thread at a time, so lines keep their order
    // whichever thread released them (as VoiceHold.Drain).
    private void Drain()
    {
        lock (gate)
        {
            if (draining)
            {
                return;
            }
            draining = true;
        }
        while (true)
        {
            Announcement line;
            lock (gate)
            {
                if (outbox.Count == 0)
                {
                    draining = false;
                    return;
                }
                line = outbox.Dequeue();
            }
            try
            {
                next.Announce(line);
            }
            catch
            {
                lock (gate)
                {
                    draining = false;
                }
                throw;
            }
        }
    }
}
