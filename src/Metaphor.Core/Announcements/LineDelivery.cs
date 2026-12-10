namespace Metaphor.Core.Announcements;

/// <summary>How <see cref="SwitchingAnnouncer"/> gets a line onto the current backend: the say itself, the lines that
/// gave up waiting for a call into the library (#1334), the line that failed and may be said again on the next backend,
/// and the count of cuts. Not thread-safe: every member runs under the announcer's lock.</summary>
internal sealed class LineDelivery(SpeechMoves moves)
{
    /// <summary>How many lines, the latest, are kept while a call into the library holds up the rest (#1334).</summary>
    private const int MostWaiting = 8;

    private readonly List<Announcement> waiting = []; // Lines that gave up waiting for their turn (#1334), in order.
    private OutputRoute route = new();
    private bool busy; // The last Say gave up waiting for its turn.

    /// <summary>The last line that failed, said again on the backend it moves to; null once said or forgotten.</summary>
    public Announcement? Unsaid { get; set; }

    /// <summary>Whether a line failed since the last probe was started.</summary>
    public bool LineFailed { get; set; }

    /// <summary>How many times speech was cut: an interrupting line, a stop, a change of backend.</summary>
    public long Cuts { get; private set; }

    /// <summary>Counts a cut.</summary>
    public void Cut() => Cuts++;

    /// <summary>Starts the output route afresh, for a new backend.</summary>
    public void ResetRoute() => route = new OutputRoute();

    /// <summary>Takes a new line: after the lines before it, once the call in flight answers, else says it, else
    /// keeps it as <see cref="Unsaid"/> if it failed.</summary>
    public void Offer(ISpeechBackend? current, Announcement announcement)
    {
        if (announcement.Interrupt)
        {
            waiting.Clear(); // Cut, as a line said would have been.
        }
        if (!SayWaiting(current))
        {
            Wait(announcement); // After the lines before it, once the call in flight answers (#1334).
        }
        else if (Say(current, announcement))
        {
            Unsaid = null;
        }
        else if (busy)
        {
            Wait(announcement);
        }
        else
        {
            Unsaid = announcement;
            LineFailed = true;
        }
    }

    /// <summary>Forgets a failed line and the lines waiting, and counts the cut.</summary>
    public void Forget()
    {
        Unsaid = null;
        waiting.Clear();
        Cuts++;
    }

    /// <summary>Says the line on <paramref name="current"/>; false if it failed, nothing can speak, or it gave up
    /// waiting for its turn, which sets <see cref="busy"/> and isn't a failure.</summary>
    public bool Say(ISpeechBackend? current, Announcement announcement)
    {
        busy = false;
        if (current is null)
        {
            return false;
        }
        if (announcement.Interrupt)
        {
            Cuts++;
        }
        if (route.TriesOutput)
        {
            var status = current.Output(announcement.Text, announcement.Interrupt);
            if (status == OneCallAtATime.Busy)
            {
                busy = true;
                return false;
            }
            if (!route.SpeakInstead(status))
            {
                return moves.Result(current.Name, "output", status);
            }
        }
        var spoken = current.Speak(announcement.Text, announcement.Interrupt);
        busy = spoken == OneCallAtATime.Busy;
        return !busy && moves.Result(current.Name, "speak", spoken);
    }

    /// <summary>Says the lines waiting their turn, in order; false if one still has to wait.</summary>
    public bool SayWaiting(ISpeechBackend? current)
    {
        while (waiting.Count > 0)
        {
            var line = waiting[0];
            if (!Say(current, line))
            {
                if (busy)
                {
                    return false;
                }
                Unsaid = line;
                LineFailed = true;
            }
            waiting.RemoveAt(0);
        }
        return true;
    }

    /// <summary>Keeps a line for when the call in flight answers, the last few only.</summary>
    private void Wait(Announcement announcement)
    {
        waiting.Add(announcement);
        if (waiting.Count > MostWaiting)
        {
            waiting.RemoveAt(0);
        }
    }
}
