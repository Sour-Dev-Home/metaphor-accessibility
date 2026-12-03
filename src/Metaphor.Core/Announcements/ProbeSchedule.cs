namespace Metaphor.Core.Announcements;

/// <summary>When <see cref="SwitchingAnnouncer"/> may start a probe for a screen reader (#1331, #1334): at most one per
/// interval, a confirming one sooner, and a replacement only once a probe has gone unanswered for
/// <see cref="SwitchingAnnouncer.ProbeTimeout"/> and no call into the library is in flight. Not thread-safe: the
/// announcer calls it under its own lock.</summary>
internal sealed class ProbeSchedule(TimeProvider clock, OneCallAtATime calls, Action<string> log)
{
    private bool probing;
    private bool toldStuck;
    private int running;
    private int generation;
    private long last = clock.GetTimestamp(); // The caller just started its backends, so this counts as a probe.

    /// <summary>Whether a probe should start now, given the announcer wants one. Logs once when a call has been in
    /// flight past the timeout.</summary>
    public bool Due(bool unconfirmed)
    {
        var since = clock.GetElapsedTime(last);
        if (probing)
        {
            if (calls.InFlightFor is { } inFlight)
            {
                // A new probe would only wait its turn behind it (#1334).
                if (inFlight >= SwitchingAnnouncer.ProbeTimeout && !toldStuck)
                {
                    toldStuck = true;
                    log($"probe: a call into the speech library has had no answer for {inFlight.TotalSeconds:0} s; "
                        + "no new probe until it answers");
                }
                return false;
            }
            // A probe that never ran would otherwise end probing for the session. Whether NVDA's RPC can block like
            // this is [NEEDS VERIFICATION]; 2026-12-01d logged no probes, so it can't rule it out.
            return running < 2 && since >= SwitchingAnnouncer.ProbeTimeout;
        }
        return since >= (unconfirmed ? SwitchingAnnouncer.ConfirmInterval : SwitchingAnnouncer.ProbeInterval);
    }

    /// <summary>Records that a probe is being started; returns its generation, to give to <see cref="Finish"/>.</summary>
    public int Begin()
    {
        probing = true;
        running++;
        last = clock.GetTimestamp();
        return ++generation;
    }

    /// <summary>The probe could not be queued: the next due line tries again.</summary>
    public void BeginFailed()
    {
        probing = false;
        running--;
    }

    /// <summary>A probe has answered. Returns false when a newer probe has answered or will, so this one's result isn't
    /// used.</summary>
    public bool Finish(int probeGeneration)
    {
        running--;
        toldStuck = false; // It answered.
        if (probeGeneration != generation)
        {
            return false;
        }
        probing = false;
        return true;
    }
}
