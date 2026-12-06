using System.Diagnostics.CodeAnalysis;

namespace Metaphor.Core.Announcements;

/// <summary>The speech policy (#1326, decisions of 2026-12-03), in front of the speech every feature speaks through.
/// While <c>speech.policy</c> is on, a line that names a <see cref="Announcement.Kind"/> is said by its kind's
/// <see cref="SpeechClass"/>, not by its own <see cref="Announcement.Interrupt"/>:
/// <list type="bullet">
/// <item>Interrupt cuts the line being said. The lines waiting their turn survive, but a focus move
/// (<see cref="SpeechKind.Navigation"/>) drops the waiting help lines, which were tied to the old focus. A line of an
/// interrupt kind that its call marks as not interrupting is the next of a set said together (a tilt line after the place
/// line), so it follows the line before it. A line of a <see cref="SpeechSet.Kept"/> set (#1450: the battle results) is
/// not cut by one, unless it is a dialogue line: the move waits for it, the latest move in place of any earlier.</item>
/// <item>Queue waits until the speech has ended, first in first out, one line at a time. A newer line of a kind takes
/// the place of a waiting one of that kind (never of the one speaking). The lines of a <see cref="SpeechSet"/> (#1385)
/// are exempt: they wait in turn, and only a later set from the same source takes their place. A line older than
/// <see cref="StaleAfter"/> at its turn is dropped, except urgent, target (#1699: only the latest waits, so it is never
/// out of date) and <see cref="Announcement.Lasting"/> ones. Where <see cref="Estimates"/> says so, the speech counts as
/// ended once <see cref="SpeakingEstimate"/> says it should have, even while the backend still says it speaks. At a
/// <see cref="SpeechKind.Status"/> line's turn, the other status lines waiting are said with it as one line (#1091). A line
/// dropped unsaid has its <see cref="Announcement.OnDropped"/> called, outside the lock. One exception (#1448): a
/// <see cref="SpeechKind.Target"/> line whose call interrupts, said when the last line said was a target line, cuts it
/// and drops the waiting target lines, since a target move is the player's own and only the current target matters.
/// </item>
/// <item>Urgent cuts anything but a dialogue line; behind one, it waits first in the queue.</item>
/// </list>
/// A line of any kind but <see cref="SpeechKind.Key"/> and <see cref="SpeechKind.Dialogue"/> that repeats the last line
/// said, exactly, within <see cref="RepeatWindow"/> is dropped silently, unless it is a lasting
/// <see cref="SpeechKind.BattleEvent"/> (#1449: each action's line is never dropped). When the speech can't tell whether it is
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
    private readonly List<Action> dropped = [];
    private ITimer? timer;
    private long? said;
    private TimeSpan estimate; // How long the speech said by then should go on from <see cref="said"/> (#1699).
    private string? lastText;
    private SpeechKind? lastKind;
    private SpeechSet? lastSet;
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

    /// <summary>Hears each line as it comes, with the lines waiting ahead of it, and each line dropped unsaid with why
    /// (#1462).</summary>
    public SpeechTiming Timing { get; init; } = SpeechTiming.None;

    /// <summary>Whether a waiting line goes once the speech said so far should have ended by
    /// <see cref="SpeakingEstimate"/>, plus its margin, even while the backend still says it speaks (#1699): for NVDA,
    /// whose end comes late or only on the next press. Read at each wait; off by default.</summary>
    public Func<bool> Estimates { get; init; } = () => false;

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
            Timing.Queued(announcement, waiting.Count);
            if (!on() || announcement.Kind is not { } kind)
            {
                Say(announcement);
                return;
            }
            if (!SpeechKinds.SkipsRepeatFilter(kind) && !NeverDropped(announcement) && IsRepeat(announcement.Text))
            {
                Timing.Dropped(announcement, "repeat");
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
        TellDropped();
    }

    /// <summary>Drops every line waiting its turn: the player asked for silence.</summary>
    public void Clear()
    {
        lock (gate)
        {
            DropAll(_ => true, "stop");
            StopPoll();
        }
        TellDropped();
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
                    DropAll(_ => true, "off");
                }
                SayNext();
            }
        }
        catch (Exception)
        {
            // Nothing to tell: the next tick tries again.
        }
        TellDropped();
    }

    public void Dispose()
    {
        lock (gate)
        {
            disposed = true;
            DropAll(_ => true, "off");
            timer?.Dispose();
            timer = null;
        }
        TellDropped();
    }

    // Under the lock, as the rest below.
    private void Interrupt(Announcement announcement, SpeechKind kind)
    {
        if (!announcement.Interrupt)
        {
            // The next of a set, after the line before it, which may be waiting for a kept line.
            var before = waiting.FindLastIndex(line => IsHeldMove(line.Line));
            if (before < 0)
            {
                Say(announcement);
                return;
            }
            Hold(announcement, before + 1);
            return;
        }
        if (kind == SpeechKind.Navigation)
        {
            DropAll(line => line.Kind == SpeechKind.Help, "focus");
        }
        // Only the latest move matters: one still held behind a kept line (#1450) is out of date, kept line or not.
        DropAll(IsHeldMove, "replaced");
        if (kind != SpeechKind.Dialogue && lastSet is { Kept: true } && Busy())
        {
            // #1450: the player's own move waits for a kept set's line (the battle results) rather than cutting it,
            // after the kept lines.
            var kept = lastSet;
            Hold(announcement, waiting.FindLastIndex(line => line.Line.Set == kept || line.Line.Kind == SpeechKind.Urgent) + 1);
            return;
        }
        Say(announcement);
        SayNext();
    }

    // A move held to wait at <paramref name="place"/>, lasting, so a long kept line doesn't leave it stale.
    private void Hold(Announcement announcement, int place)
    {
        var held = announcement with { Lasting = true };
        Timing.Alias(announcement, held);
        waiting.Insert(place, (held, clock.GetTimestamp()));
        SayNext();
    }

    // Only the player's own lines wait in the interrupt class: those held behind a kept line.
    private static bool IsHeldMove(Announcement line) =>
        line.Kind is { } kind && SpeechKinds.ClassOf(kind) == SpeechClass.Interrupt;

    private void Urgent(Announcement announcement)
    {
        if (lastKind == SpeechKind.Dialogue && progress.IsSpeaking() is null)
        {
            Say(announcement, interrupt: false); // Can't tell or hold it back: queued behind the dialogue line.
            return;
        }
        if (lastKind != SpeechKind.Dialogue || !Busy())
        {
            Say(announcement, interrupt: true);
            SayNext();
            return;
        }
        var first = waiting.FindIndex(line => line.Line.Kind != SpeechKind.Urgent);
        waiting.Insert(first < 0 ? waiting.Count : first, (announcement, clock.GetTimestamp()));
        SayNext();
    }

    private void Queue(Announcement announcement, SpeechKind kind)
    {
        if (kind == SpeechKind.Target && announcement.Interrupt && lastKind == SpeechKind.Target)
        {
            // #1448: a target move is the player's own and only the current target matters, so it cuts the target
            // line before it and drops any waiting.
            DropAll(line => line.Kind == SpeechKind.Target, "target");
            Say(announcement);
            SayNext();
            return;
        }
        if (waiting.Count == 0 && progress.IsSpeaking() is null)
        {
            Say(announcement, interrupt: false); // Can't tell: queued now, not replaceable.
            return;
        }
        waiting.Insert(Place(announcement, kind), (announcement, clock.GetTimestamp()));
        SayNext();
    }

    // Where a queued line waits (#1385): last, in turn, when lines of its own set wait; else in the place of the waiting
    // lines of its kind it replaces, which it drops: for a line on its own, one on its own; for a set's line, those of
    // an earlier set from the same source. Else last.
    private int Place(Announcement announcement, SpeechKind kind)
    {
        var set = announcement.Set;
        if (set is not null && waiting.Exists(line => line.Line.Set == set))
        {
            return waiting.Count;
        }
        var place = waiting.Count;
        for (var i = waiting.Count - 1; i >= 0; i--)
        {
            var line = waiting[i].Line;
            if (line.Kind == kind && (set is null ? line.Set is null : line.Set?.Source == set.Source))
            {
                Drop(i, "replaced");
                place = i;
            }
        }
        return place;
    }

    private void Drop(int index, string why)
    {
        var line = waiting[index].Line;
        if (line.OnDropped is { } told)
        {
            dropped.Add(told);
        }
        waiting.RemoveAt(index);
        Timing.Dropped(line, why);
    }

    private void DropAll(Predicate<Announcement> which, string why)
    {
        for (var i = waiting.Count - 1; i >= 0; i--)
        {
            if (which(waiting[i].Line))
            {
                Drop(i, why);
            }
        }
    }

    // Tells each line dropped unsaid, outside the lock: a caller's handler may take its own lock, which may be held by a
    // thread waiting on ours (TipStore.Say).
    [SuppressMessage("Design", "CA1031", Justification = "A handler's failure must not stop the speech or the others.")]
    private void TellDropped()
    {
        Action[] told;
        lock (gate)
        {
            if (dropped.Count == 0)
            {
                return;
            }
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

    // Says the first waiting line still fresh once the speech has ended, dropping stale ones; polls while any wait.
    private void SayNext()
    {
        while (waiting.Count > 0 && !Busy())
        {
            var (line, since) = waiting[0];
            waiting.RemoveAt(0);
            if (line.Kind is not (SpeechKind.Urgent or SpeechKind.Target) && !line.Lasting
                && clock.GetElapsedTime(since) > StaleAfter)
            {
                if (line.OnDropped is { } told)
                {
                    dropped.Add(told);
                }
                Timing.Dropped(line, "stale");
                continue;
            }
            Say(line.Kind == SpeechKind.Status ? Folded(line) : line, interrupt: false);
        }
        if (waiting.Count == 0 || disposed)
        {
            StopPoll();
            return;
        }
        timer ??= clock.CreateTimer(_ => Flush(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        timer.Change(Poll, Poll);
    }

    // #1091: the status line at its turn with the other fresh waiting ones folded in, in order, so a scene start's area,
    // date, mission and "Autosaving" make one line, not starts spaced over the next voiced line; SayNext drops stale ones.
    private Announcement Folded(Announcement first)
    {
        var text = first.Text;
        for (var i = 0; i < waiting.Count; i++)
        {
            var (line, since) = waiting[i];
            if (line.Kind is SpeechKind.Urgent or SpeechKind.Dialogue || line.Set is { Kept: true })
            {
                break; // Never jump a line held ahead of the rest.
            }
            if (line.Kind != SpeechKind.Status || (!line.Lasting && clock.GetElapsedTime(since) > StaleAfter))
            {
                continue;
            }
            waiting.RemoveAt(i--);
            Timing.Dropped(line, "folded");
            text = string.Concat(text, text.EndsWith('.') || text.EndsWith('!') || text.EndsWith('?') ? " " : ". ",
                line.Text);
        }
        if (text == first.Text)
        {
            return first;
        }
        var folded = first with { Text = text };
        Timing.Alias(first, folded);
        return folded;
    }

    // Whether the speech may still be going, counting the settle after our own line, as the backend may report "not
    // speaking" just after it started one (PacedBackend.Settle).
    private bool Busy() =>
        (progress.IsSpeaking() is true && !Overdue())
        || (said is { } at && clock.GetElapsedTime(at) < PacedBackend.Settle);

    // Whether the speech should have ended by its estimate and margin (#1699), where Estimates says so.
    private bool Overdue() =>
        said is { } at && clock.GetElapsedTime(at) >= estimate + SpeakingEstimate.Margin && Estimates();

    // A lasting battle event (an action's line, a new condition, a turn or a result) is its own event, never dropped
    // (#1449): two enemies' same attack for the same number is two actions, not a repeat.
    private static bool NeverDropped(Announcement line) => line.Kind == SpeechKind.BattleEvent && line.Lasting;

    private bool IsRepeat(string text) =>
        said is { } at && clock.GetElapsedTime(at) < RepeatWindow
        && string.Equals(lastText, text.Trim(), StringComparison.Ordinal);

    // Says the line, with its interrupt set to <paramref name="interrupt"/> when one is given; the timing log hears the
    // copy said as the line it came as.
    private void Say(Announcement line, bool? interrupt = null)
    {
        var announcement = line;
        if (interrupt is { } cuts)
        {
            announcement = line with { Interrupt = cuts };
            Timing.Alias(line, announcement);
        }
        // A queued line follows what is still to be said; an interrupting one cuts it.
        var left = said is { } before && !announcement.Interrupt ? estimate - clock.GetElapsedTime(before) : TimeSpan.Zero;
        estimate = (left > TimeSpan.Zero ? left : TimeSpan.Zero) + SpeakingEstimate.Of(announcement.Text);
        said = clock.GetTimestamp();
        lastText = announcement.Text.Trim();
        lastKind = announcement.Kind;
        lastSet = announcement.Set;
        speech.Announce(announcement);
    }

    private void StopPoll() => timer?.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
}
