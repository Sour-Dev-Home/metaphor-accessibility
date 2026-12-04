using System.Globalization;

namespace Metaphor.Core.Announcements;

/// <summary>The announcer in front of the speech backend that lets one source stop its own speech (#676), such as the
/// dialogue window's line when the window closes. A stop reaches the backend only while that source's line is still
/// the last thing said, so speech from anything else, queued or not, is never cut. A screen reader's stop cuts all
/// speech at once (<c>docs/raw-sources/prism-backend-stop-2026-11-21.md</c>), so this is the only way to keep the rest.
/// Safe to call from any of the game's threads; a stop and a line never cross.</summary>
public sealed class StoppableAnnouncer : IAnnouncer
{
    /// <summary>How long a press's stop waits for the line the press brings up (#1336): about six frames, past the
    /// 17-24 ms after which "Return to default settings?" and "Buy, 1 of 2" came on 2026-12-01e.</summary>
    public static readonly TimeSpan PressWait = TimeSpan.FromMilliseconds(100);

    private readonly Lock gate = new();
    private readonly IAnnouncer speech;
    private readonly Action stop;
    private readonly TimeProvider clock;
    private Announcement? last;
    private ITimer? pressStop;
    private long presses; // Each press's own number, so a late timer from an earlier press does nothing.
    private bool pressStopPending;
    private Announcement? pressLine; // The last line that took a press's stop as its cut, by reference, and when.
    private long pressLineAt;
    private long lastAt; // When <c>last</c> was said.
    private bool statusInPressWait; // A status line was said in the pending press's wait (#1485).
    private bool pressHadSpeech; // The pending press came while a line it may cut was speaking.

    /// <param name="speech">Where every announcement is said.</param>
    /// <param name="stop">Stops what <paramref name="speech"/> is saying; must not throw.</param>
    /// <param name="progress">What the speech behind it can tell of its progress (#1109); none by default.</param>
    /// <param name="clock">Times <see cref="PressWait"/>; the system's by default.</param>
    public StoppableAnnouncer(IAnnouncer speech, Action stop, ISpeechProgress? progress = null, TimeProvider? clock = null)
    {
        ArgumentNullException.ThrowIfNull(speech);
        ArgumentNullException.ThrowIfNull(stop);
        this.speech = speech;
        this.stop = stop;
        Progress = progress ?? SpeechProgress.CantTell;
        this.clock = clock ?? TimeProvider.System;
    }

    /// <summary>Whether the speech behind it is still speaking, and its cuts (#1109).</summary>
    public ISpeechProgress Progress { get; }

    public void Announce(Announcement announcement)
    {
        ArgumentNullException.ThrowIfNull(announcement);
        var tookPressStop = false;
        // Said under the lock, so a stop can't land between the check and a newer line.
        lock (gate)
        {
            // Kept by reference, as its source's stop compares it so.
            last = announcement;
            lastAt = clock.GetTimestamp();
            if (pressStopPending && announcement.Kind == SpeechKind.Status)
            {
                // #1485: a status line never takes a press's cut; it is not the line the press brings up.
                statusInPressWait = true;
            }
            else if (pressStopPending)
            {
                // The press's stop is this line's own cut, so no separate stop can land after it.
                pressStopPending = false;
                pressStop?.Dispose();
                announcement = announcement with { Interrupt = true };
                pressLine = last; // As handed in, like last.
                pressLineAt = clock.GetTimestamp();
                tookPressStop = true;
            }
            Timing.Sent(last, announcement.Interrupt, tookPressStop ? "press" : null);
            speech.Announce(announcement);
        }
        if (tookPressStop)
        {
            Log("stop: press's line interrupts");
        }
    }

    /// <summary>Told after each <see cref="StopAll"/> (the player asked for silence), outside its lock, such as the speech
    /// policy's queue (#1326), whose waiting lines it drops as the backend does. A press's stop doesn't tell it.</summary>
    public Action Stopped { get; set; } = () => { };

    /// <summary>Hears each stop with its cause, and each press stop held back (#1413), outside its lock; must not throw.
    /// </summary>
    public Action<string> Log { get; set; } = _ => { };

    /// <summary>Hears each line handed on, whether it interrupts, and each stop with its cause (#1462), under the lock so
    /// its events keep their order.</summary>
    public SpeechTiming Timing { get; set; } = SpeechTiming.None;

    /// <summary>Stops whatever is being said, from any source: the player asked for silence (#879's stop key).</summary>
    public void StopAll()
    {
        lock (gate)
        {
            Stop("stop-key");
        }
        Log("stop: stop key");
        Stopped();
    }

    /// <summary>Stops whatever is being said for a press (#1036), so it never cuts the line the press brings up
    /// (#1336): the next line within <see cref="PressWait"/> interrupts in its place, else the stop runs then. A
    /// separate stop followed within ~20 ms by the press's line cut that line on NVDA on 2026-12-01e, though the mod sent
    /// them in order; why is <c>[NEEDS VERIFICATION]</c>. A press within <see cref="PressWait"/> of the line an earlier
    /// press brought up, which brings no line of its own, doesn't cut that line while it is still the last said (#1413);
    /// a later one does, as #1036 asks. That such a press is what silenced the Party page's Status line on 2026-12-03,
    /// and that it came within the wait, is <c>[NEEDS VERIFICATION]</c>: read from this code, not a log. A line said
    /// within <see cref="PressWait"/> before the press is spared too, still being the last said (#1451): the Party page's
    /// line came 1 ms before the pad read saw the press that opened it; that this cut it is
    /// <c>[NEEDS VERIFICATION]</c> (no stop was logged). A <see cref="SpeechKind.Status"/> line in the wait takes no
    /// cut (#1485: "Autosaving" took one 43 ms after a press, the 2026-12-04 session's message log, pad press at 2202962 ms
    /// and the autosave layout at 2203005 ms); the press's own line still does, and with none the stop
    /// runs only if a line it may cut was speaking at the press, so a status line said into silence plays on.</summary>
    public void StopBeforeNextLine()
    {
        lock (gate)
        {
            pressStopPending = true;
            pressStop?.Dispose();
            var press = ++presses;
            // The line an earlier press brought up (#1413), or any line said within the wait before this press: the
            // game can draw a page and the mod speak before its pad read sees the press that opened it (#1451).
            var spared = pressLine is not null && ReferenceEquals(last, pressLine)
                && clock.GetElapsedTime(pressLineAt) < PressWait ? pressLine
                : last is not null && clock.GetElapsedTime(lastAt) < PressWait ? last : null;
            statusInPressWait = false;
            pressHadSpeech = last is not null && spared is null && Progress.IsSpeaking() is not false;
            pressStop = clock.CreateTimer(_ => StopIfPending(press, spared), null, PressWait, Timeout.InfiniteTimeSpan);
        }
    }

    private void StopIfPending(long press, Announcement? spared)
    {
        string line;
        lock (gate)
        {
            if (!pressStopPending || press != presses)
            {
                return;
            }
            if (spared is not null && ReferenceEquals(last, spared))
            {
                pressStopPending = false;
                pressStop?.Dispose();
                line = "press stop skipped: the line a press brought up plays on";
            }
            else if (statusInPressWait && !pressHadSpeech)
            {
                // #1485: nothing the press could cut was speaking, so its stop would cut only the status line.
                pressStopPending = false;
                pressStop?.Dispose();
                line = "press stop skipped: a status line plays on";
            }
            else
            {
                // Not Stopped: a press's cut is not a request for silence, and a line the press brought up may wait in
                // the speech policy's queue (#1326).
                var cut = last is null ? "nothing" : last.Private ? "a private line" : $"\"{LogText.Cap(last.Text)}\"";
                Stop("press");
                line = string.Create(
                    CultureInfo.InvariantCulture,
                    $"stop: press with no line in {PressWait.TotalMilliseconds:0} ms, cut {cut}");
            }
        }
        Log(line);
    }

    // Under the lock.
    private void Stop(string cause)
    {
        pressStopPending = false;
        pressStop?.Dispose();
        last = null;
        pressLine = null;
        stop();
        Timing.Cut(cause);
    }

    /// <summary>A new source whose speech can be stopped.</summary>
    public SpeechSource Source() => new(this);

    /// <summary>Stops speech if <paramref name="line"/>, by reference, is the last announcement said.</summary>
    internal void StopIfLast(Announcement line)
    {
        lock (gate)
        {
            if (!ReferenceEquals(last, line))
            {
                return;
            }
            last = null;
            pressLine = null;
            stop();
            Timing.Cut("source");
        }
        Log("stop: source's shown line");
    }
}

/// <summary>One source of speech that <see cref="StoppableAnnouncer"/> can stop (#676). Its lines go through
/// <see cref="Through"/>; <see cref="Shown"/> marks the latest of them as on screen, and <see cref="StopSpeaking"/>
/// stops only that one, so a line said after the last mark, which may belong to what comes next, is left to play.
/// </summary>
public sealed class SpeechSource
{
    private readonly Lock gate = new();
    private readonly StoppableAnnouncer owner;
    private Announcement? latest;
    private Announcement? shown;

    internal SpeechSource(StoppableAnnouncer owner) => this.owner = owner;

    /// <summary>An announcer that marks what it's handed as this source's, then hands it to <paramref name="next"/>.
    /// </summary>
    public IAnnouncer Through(IAnnouncer next)
    {
        ArgumentNullException.ThrowIfNull(next);
        return new Marking(this, next);
    }

    /// <summary>Marks the source's latest line as on screen.</summary>
    public void Shown()
    {
        lock (gate)
        {
            shown = latest;
        }
    }

    /// <summary>Stops the line last marked shown, if nothing has been said since it.</summary>
    public void StopSpeaking()
    {
        Announcement? line;
        lock (gate)
        {
            line = shown;
            shown = null;
        }
        if (line is not null)
        {
            owner.StopIfLast(line);
        }
    }

    private void Mark(Announcement announcement)
    {
        lock (gate)
        {
            latest = announcement;
        }
    }

    private sealed class Marking(SpeechSource source, IAnnouncer next) : IAnnouncer
    {
        public void Announce(Announcement announcement)
        {
            ArgumentNullException.ThrowIfNull(announcement);
            source.Mark(announcement);
            next.Announce(announcement);
        }
    }
}
