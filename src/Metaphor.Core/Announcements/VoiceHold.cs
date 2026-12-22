using System.Diagnostics.CodeAnalysis;

namespace Metaphor.Core.Announcements;

/// <summary>The voice hold (#1091, #1424; <c>speech.voiceHold</c>, testing), in front of the speech policy: while a
/// voiced dialogue line plays, the mod's own notices (<see cref="Holds"/>: the status lines, notices and help such as
/// tips) wait, so they don't start over the voice. They are handed on in order when the voice ends, and each one held
/// for <see cref="Cap"/> goes on anyway, so nothing is lost to a long clip or a wrong read; the speech policy then
/// times them as fresh. Every other line, urgent and dialogue lines among them, passes at once. While a line waits, a
/// later notice waits behind it. The voice read is a timer (<see cref="Input.DialogueVoiceClock"/>), so a hold that
/// ends early or late is a by-ear question; <see cref="Log"/> says each release and why. A voice read of null (unread,
/// or no dialogue line up) holds nothing. A held tip (<see cref="Announcement.Tip"/>, #2490) waits
/// <see cref="TipSettle"/> more once the voice ends, so a choice opening then is said first, and is dropped, told by its
/// <see cref="Announcement.OnDropped"/>, if it no longer fits (<see cref="TipLine.Fits"/>) when it is handed on. Thread-safe; lines are handed on outside the lock.</summary>
public sealed class VoiceHold : IAnnouncer, IDisposable
{
    /// <summary>The longest a notice waits for a voice.</summary>
    public static readonly TimeSpan Cap = TimeSpan.FromSeconds(6);

    /// <summary>How often held notices check the voice.</summary>
    public static readonly TimeSpan Poll = TimeSpan.FromMilliseconds(100);

    /// <summary>How long no voice must have played before a held tip goes on. The one case measured: on
    /// 2026-12-22 (mod 030f4051, game build 548ddc95), a new game's name confirmed while the voice played, the report log
    /// (<c>report-log.txt</c>) had the hold's release at 71467 ms and the speech timing log
    /// (<see cref="SpeechTiming.FileName"/>) the first choice's line at 71801 ms. That a second covers every choice is
    /// <c>[NEEDS VERIFICATION]</c> by ear.</summary>
    public static readonly TimeSpan TipSettle = TimeSpan.FromSeconds(1);

    private readonly Lock gate = new();
    private readonly IAnnouncer next;
    private readonly Func<bool?> voicePlaying;
    private readonly Func<bool> on;
    private readonly TimeProvider clock;
    private readonly List<(Announcement Line, long Since)> held = [];
    private readonly Queue<(Announcement Line, bool Held)> outbox = new();
    private ITimer? timer;
    private long? quietSince;
    private bool draining;
    private bool disposed;

    /// <param name="next">Where each line goes on to: the speech policy.</param>
    /// <param name="voicePlaying">Whether a voiced line plays; null when that can't be read.</param>
    /// <param name="on">Whether the hold is on, read on each line and each poll.</param>
    /// <param name="clock">Times the cap and the poll.</param>
    public VoiceHold(IAnnouncer next, Func<bool?> voicePlaying, Func<bool> on, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(next);
        ArgumentNullException.ThrowIfNull(voicePlaying);
        ArgumentNullException.ThrowIfNull(on);
        ArgumentNullException.ThrowIfNull(clock);
        this.next = next;
        this.voicePlaying = voicePlaying;
        this.on = on;
        this.clock = clock;
    }

    /// <summary>Hears each release: how many lines, after how long, and why.</summary>
    public Action<string> Log { get; init; } = _ => { };

    /// <summary>How many lines wait for the voice.</summary>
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

    /// <summary>Whether a line of this kind waits for a voice: the mod's own notices, never the player's moves, dialogue,
    /// battle events, pop-ups or urgent lines.</summary>
    public static bool Holds(Announcement line)
    {
        ArgumentNullException.ThrowIfNull(line);
        return line.Kind is SpeechKind.Status or SpeechKind.Notice or SpeechKind.Help;
    }

    /// <summary>The hold's voice signal: null while <paramref name="read"/> reads nothing (no dialogue line up, or the
    /// controller not located), else whether <paramref name="playing"/> says a voice plays.</summary>
    public static Func<bool?> Signal(Func<Input.VoiceSample?> read, Func<bool> playing)
    {
        ArgumentNullException.ThrowIfNull(read);
        ArgumentNullException.ThrowIfNull(playing);
        return () => read() is null ? null : playing();
    }

    public void Announce(Announcement announcement)
    {
        ArgumentNullException.ThrowIfNull(announcement);
        lock (gate)
        {
            if (on() && Holds(announcement) && (held.Count > 0 || voicePlaying() is true))
            {
                announcement.Tip?.Held();
                held.Add((announcement, clock.GetTimestamp()));
                Due();
            }
            else
            {
                outbox.Enqueue((announcement, false));
            }
        }
        Drain();
    }

    /// <summary>Drops every held line, telling each: the player asked for silence.</summary>
    public void Clear()
    {
        List<Announcement> dropped;
        lock (gate)
        {
            dropped = held.Select(line => line.Line).Concat(outbox.Select(line => line.Line)).ToList();
            held.Clear();
            quietSince = null;
            outbox.Clear();
            StopPoll();
        }
        foreach (var line in dropped)
        {
            TellDropped(line);
        }
    }

    [SuppressMessage("Design", "CA1031", Justification = "A handler's failure must not stop the speech or the others.")]
    private static void TellDropped(Announcement line)
    {
        try
        {
            line.OnDropped?.Invoke();
        }
        catch (Exception)
        {
            // Nothing to tell: the line was dropped either way.
        }
    }

    public void Dispose()
    {
        lock (gate)
        {
            disposed = true;
            timer?.Dispose();
            timer = null;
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
                Due();
            }
            Drain();
        }
        catch (Exception)
        {
            lock (gate)
            {
                draining = false;
            }
        }
    }

    // Under the lock: moves the lines due to the outbox, and polls while any wait. All are due when the hold is off; once
    // the voice ended all but the tips, which wait for it to stay quiet; else those held for the cap.
    private void Due()
    {
        var now = clock.GetTimestamp();
        Predicate<(Announcement Line, long Since)> due;
        string why;
        if (!on() || voicePlaying() is not true)
        {
            quietSince ??= now;
            var settled = !on() || clock.GetElapsedTime(quietSince.Value, now) >= TipSettle;
            due = line => settled || line.Line.Tip is null;
            why = "voice ended";
        }
        else
        {
            quietSince = null;
            due = line => clock.GetElapsedTime(line.Since, now) > Cap;
            why = "cap";
        }
        var released = held.FindAll(due);
        if (released.Count > 0)
        {
            Log($"voice hold: released {released.Count} after {(long)clock.GetElapsedTime(released[0].Since, now).TotalMilliseconds} ms, {why}");
            foreach (var (line, _) in released)
            {
                outbox.Enqueue((line, true));
            }
            held.RemoveAll(due);
        }
        if (held.Count == 0 || disposed)
        {
            quietSince = null;
            StopPoll();
        }
        else
        {
            timer ??= clock.CreateTimer(_ => Flush(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            timer.Change(Poll, Poll);
        }
    }

    // Hands the outbox on, outside the lock, one line at a time and by one thread at a time, so lines keep their order
    // whichever thread released them; a line another thread (or a handler on this one) adds meanwhile is handed on by
    // the thread already draining.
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
            bool waited;
            lock (gate)
            {
                if (outbox.Count == 0)
                {
                    draining = false;
                    return;
                }
                (line, waited) = outbox.Dequeue();
            }
            try
            {
                if (waited && line.Tip is { } tip)
                {
                    if (!tip.Fits())
                    {
                        Log("voice hold: dropped a tip that no longer fits");
                        TellDropped(line);
                        continue;
                    }
                    tip.Released();
                }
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

    private void StopPoll() => timer?.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
}
