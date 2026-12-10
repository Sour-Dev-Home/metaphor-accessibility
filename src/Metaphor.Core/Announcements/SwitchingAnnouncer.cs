using System.Diagnostics.CodeAnalysis;

namespace Metaphor.Core.Announcements;

/// <summary>The announcer that moves to a screen reader started after the game, and back to the Windows voice when it
/// quits (#527). It looks for a screen reader at most once per <see cref="ProbeInterval"/>, off the speaking thread, and
/// only when there is a reason: while it isn't on one, or after a line failed. A reader is left only once
/// <see cref="SpeechMoves"/> confirms it gone (#1331). A line that failed on a reader that has since quit is said again
/// on the backend it moves to, the last such line only; a line that failed on a reader still running isn't, since
/// NVDA's <c>output</c> fails the same way when its braille failed after the speech
/// (<c>docs/raw-sources/prism-backend-redetection-2026-11-20.md</c>). Every change of backend is logged as
/// <c>speech: name</c> and said on the new backend; each probe's answer is logged with the failed calls that led to it.
/// It reports its progress (#1109): the current backend's "is speaking" where that backend can tell, and a cut for each
/// interrupting line, stop and change of backend.</summary>
public sealed class SwitchingAnnouncer : IAnnouncer, ISpeechProgress
{
    /// <summary>How often, at most, it looks for a screen reader.</summary>
    public static readonly TimeSpan ProbeInterval = TimeSpan.FromSeconds(3);

    /// <summary>How soon after a probe found no screen reader the next line probes again to confirm it (#1331).
    /// </summary>
    public static readonly TimeSpan ConfirmInterval = TimeSpan.FromSeconds(1);

    /// <summary>How long a probe may go unanswered before another is started, so one that never ran can't end probing
    /// for the session (#1331). At most two are queued at once, and none starts while a call into the library is in
    /// flight, since every call takes its turn (<see cref="OneCallAtATime"/>, #1334); one in flight this long is logged.
    /// </summary>
    public static readonly TimeSpan ProbeTimeout = TimeSpan.FromSeconds(30);

    /// <summary>The log line when nothing can speak.</summary>
    public const string NoBackend = "speech unavailable: no speech backend is available";

    private readonly object gate = new();
    private readonly ISpeechBackend? fallback;
    private readonly Func<ISpeechBackend?> findScreenReader;
    private readonly Action<string> log;
    private readonly TimeProvider clock;
    private readonly Action<Action> inBackground;
    private readonly SpeechMoves moves;
    private readonly OneCallAtATime calls;
    private readonly LineDelivery delivery;
    private ISpeechBackend? current;
    private readonly ProbeSchedule schedule;

    /// <param name="screenReader">The screen reader started at load, or null.</param>
    /// <param name="fallback">The Windows voice started at load, used whenever no screen reader is running; or null.
    /// It is never disposed, so moving back to it costs nothing.</param>
    /// <param name="findScreenReader">Starts the first screen reader that is running, in order of preference, or
    /// returns null. Runs on <paramref name="inBackground"/>'s thread; must not throw, though a throw is caught.</param>
    /// <param name="log">Where a change of backend is reported.</param>
    /// <param name="clock">Times <see cref="ProbeInterval"/>; the last probe counts as now, since the caller just
    /// started its backends.</param>
    /// <param name="inBackground">Runs a probe off the speaking thread: the thread pool in the game.</param>
    public SwitchingAnnouncer(
        ISpeechBackend? screenReader,
        ISpeechBackend? fallback,
        Func<ISpeechBackend?> findScreenReader,
        Action<string> log,
        TimeProvider clock,
        Action<Action> inBackground)
    {
        ArgumentNullException.ThrowIfNull(clock);
        calls = new OneCallAtATime(clock);
        // OneCore replaces the line playing with each new one, so its queued lines are held until it is done (#1327).
        // Its poll's calls take their turn too.
        this.fallback = PacedBackend.ForReplacing(calls.Wrap(fallback), clock);
        this.findScreenReader = findScreenReader;
        this.log = log;
        this.clock = clock;
        this.inBackground = inBackground;
        current = calls.Wrap(screenReader) ?? this.fallback;
        moves = new SpeechMoves(log, screenReader?.Name);
        delivery = new LineDelivery(moves);
        schedule = new ProbeSchedule(clock, calls, log);
    }

    /// <summary>Whether a change of backend is said aloud on the new one (#1331): the setting, read at each change. On
    /// until set.</summary>
    public Func<bool> SaysMoves { get => moves.SaysMoves; set => moves.SaysMoves = value; }

    /// <summary>Hears each notice of a move as it is said (#1331), for the transcript; must not throw.</summary>
    public Action<Announcement> Noticed { get; set; } = _ => { };

    /// <summary>Starts the screen reader, then the fallback, and builds the announcer on them. A throw after the screen
    /// reader started releases it before going on to the caller, so a failed start leaves nothing open (#681).</summary>
    /// <param name="startScreenReader">Starts the screen reader running at load, or returns null.</param>
    /// <param name="startFallback">Starts the Windows voice, or returns null.</param>
    /// <param name="findScreenReader">As in the constructor.</param>
    /// <param name="log">As in the constructor.</param>
    /// <param name="clock">As in the constructor.</param>
    /// <param name="inBackground">As in the constructor.</param>
    public static SwitchingAnnouncer StartWith(
        Func<ISpeechBackend?> startScreenReader,
        Func<ISpeechBackend?> startFallback,
        Func<ISpeechBackend?> findScreenReader,
        Action<string> log,
        TimeProvider clock,
        Action<Action> inBackground)
    {
        ArgumentNullException.ThrowIfNull(startScreenReader);
        ArgumentNullException.ThrowIfNull(startFallback);
        var screenReader = startScreenReader();
        ISpeechBackend? fallback = null;
        try
        {
            fallback = startFallback();
            return new SwitchingAnnouncer(screenReader, fallback, findScreenReader, log, clock, inBackground);
        }
        catch
        {
            if (screenReader is not null)
            {
                BackendRelease.Release(screenReader);
            }
            if (fallback is not null)
            {
                BackendRelease.Release(fallback);
            }
            throw;
        }
    }

    /// <summary>Which backend is speaking, or null while none is.</summary>
    public string? BackendName
    {
        get
        {
            lock (gate)
            {
                return current?.Name;
            }
        }
    }

    public long Cuts
    {
        get
        {
            lock (gate)
            {
                return delivery.Cuts;
            }
        }
    }

    /// <summary>The current backend's answer, null when it can't tell or the query throws. Never throws.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "Speech failing must never reach the game.")]
    public bool? IsSpeaking()
    {
        try
        {
            lock (gate)
            {
                return current?.IsSpeaking();
            }
        }
        catch (Exception)
        {
            return null;
        }
    }

    [SuppressMessage("Design", "CA1031", Justification = "Speech failing must never reach the game.")]
    public void Announce(Announcement announcement)
    {
        ArgumentNullException.ThrowIfNull(announcement);
        int generation;
        try
        {
            lock (gate)
            {
                delivery.Offer(current, announcement);
                if (!ProbeDue())
                {
                    return;
                }
                generation = schedule.Begin();
                delivery.LineFailed = false;
            }
        }
        catch (Exception)
        {
            // Nothing to tell: the transcript (dev mode) still has the line.
            return;
        }
        try
        {
            inBackground(() => Probe(generation));
        }
        catch (Exception)
        {
            lock (gate)
            {
                schedule.BeginFailed(); // The next due line tries again.
            }
        }
    }

    /// <summary>Stops what the current backend is saying (#676), and forgets a failed line, so a move to another backend
    /// doesn't say it after all. Never throws.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "Speech failing must never reach the game.")]
    public void StopSpeaking()
    {
        try
        {
            lock (gate)
            {
                delivery.Forget();
                current?.StopSpeaking();
            }
        }
        catch (Exception)
        {
            // Nothing to tell: the line goes on, as before #676.
        }
    }

    private bool ProbeDue()
    {
        if (!(current is null || current == fallback || delivery.LineFailed || moves.Unconfirmed))
        {
            return false;
        }
        return schedule.Due(moves.Unconfirmed);
    }

    [SuppressMessage("Design", "CA1031", Justification = "A probe runs on a thread-pool thread, where a throw ends the game.")]
    private void Probe(int generation)
    {
        ISpeechBackend? found = null;
        try
        {
            found = calls.Find(findScreenReader);
        }
        catch (Exception)
        {
            // As if none was running.
        }
        try
        {
            lock (gate)
            {
                if (!schedule.Finish(generation))
                {
                    // A newer probe has answered or will: this one's reader isn't used.
                    if (found is not null)
                    {
                        BackendRelease.Release(found);
                    }
                    return;
                }
                var previous = current;
                var onScreenReader = previous is not null && previous != fallback;
                if (!moves.Acts(onScreenReader, previous?.Name, found?.Name))
                {
                    return; // Still on the fallback or silent, or the reader isn't yet confirmed gone.
                }
                try
                {
                    SwitchTo(found ?? fallback, previous, onScreenReader);
                }
                catch (Exception)
                {
                    // A backend threw mid-switch: release both readers and settle on the fallback, so no handle is
                    // left behind (#532). Dispose is idempotent, so releasing one already released is harmless.
                    if (onScreenReader)
                    {
                        BackendRelease.Release(previous!);
                    }
                    if (found is not null)
                    {
                        BackendRelease.Release(found);
                    }
                    current = fallback;
                    delivery.Cut();
                    delivery.ResetRoute();
                    delivery.Unsaid = null;
                }
            }
        }
        catch (Exception)
        {
            // Nothing to tell; the next line tries again.
        }
        finally
        {
            SayWaitingAfterProbe();
        }
    }

    /// <summary>The probe's turn is over, so the lines that waited on it go now (#1334). Never throws.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "A probe runs on a thread-pool thread, where a throw ends the game.")]
    private void SayWaitingAfterProbe()
    {
        try
        {
            lock (gate)
            {
                delivery.SayWaiting(current);
            }
        }
        catch (Exception)
        {
            // The next line says them first.
        }
    }

    /// <summary>Moves from <paramref name="previous"/> to <paramref name="next"/>, under the lock. Throws only if
    /// <paramref name="next"/>, the log or <see cref="Noticed"/> does.</summary>
    private void SwitchTo(ISpeechBackend? next, ISpeechBackend? previous, bool releasePrevious)
    {
        var renamed = next?.Name != previous?.Name;
        current = next;
        delivery.Cut(); // What the previous backend had queued may not be said.
        delivery.ResetRoute();
        if (previous is not null && previous == fallback && next != previous)
        {
            // Else its held lines, and its voice, would play on over the new backend (#1331).
            (previous as PacedBackend)?.DropHeld();
            moves.Silence(previous, next?.Name);
        }
        if (releasePrevious)
        {
            // A reader that failed a line is replaced even by a fresh copy of itself, whose connection is new.
            BackendRelease.Release(previous!);
        }
        if (!renamed)
        {
            delivery.Unsaid = null; // It may have been spoken already; saying it again could double it.
            return;
        }
        if (moves.Notice(next, next == fallback) is { } notice)
        {
            // Once, first, so the player knows why the voice changed, and whole: the failed line and a press wait.
            Noticed(notice);
            if (delivery.Say(current, notice))
            {
                (next as PacedBackend)?.KeepPlaying();
            }
        }
        if (delivery.Unsaid is { } unsaid && delivery.Say(current, unsaid))
        {
            delivery.Unsaid = null;
        }
        log(next is null ? NoBackend : $"speech: {next.Name}");
    }
}
