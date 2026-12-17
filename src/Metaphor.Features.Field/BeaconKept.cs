using System.Diagnostics.CodeAnalysis;
using Metaphor.Core.Announcements;

namespace Metaphor.Features.Field;

// The guide keys' press while guidance is coming back by itself (#2073, maintainer decision 2026-12-16): the player can't
// tell yet that it is, so the press means "guide me" and keeps it on, with an answer at once.
public sealed partial class Beacon
{
    /// <summary>How long after a press that kept guidance on another one does too, so two quick presses don't end up off.
    /// Ours, to tune by ear [NEEDS VERIFICATION by ear].</summary>
    public const long QuickPressMilliseconds = 1000;

    // Free roam still reads open, but a scene's file has compiled: the interruption is about to begin, not over.
    private bool sceneComing;
    // A press is being answered: its line cuts in, as any key's does.
    private bool pressing;
    // It is the objective key's, which asks where to go: with nothing to guide to it gets the line and the wait goes on.
    private bool asking;
    private long? keptAt;
    // From an interruption until the beep or its line is back, a pick being made in between included.
    private bool returning;
    // "Finding the way" answered the press: the beep alone follows, with no "again".
    private bool findingSaid;
    // The player started this guidance and nothing has interrupted it since, so its line has no "again".
    private bool fresh;

    /// <summary>A guide key's press while guidance is on: true when it keeps it on, having answered, since guidance was
    /// coming back after an interruption; false when it isn't: the press is then the cancel it usually is, or, for the
    /// objective key while guidance waits with nothing to guide to, a question (#2111). With
    /// <paramref name="instead"/>, the objective key's, what comes back is the objective, not a thing picked before, and
    /// a wait the game interrupted is looked at now, so that the poll doesn't look again and say it twice.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "A failed read must never reach the game; it ends guidance.")]
    internal bool KeepOn(BeaconSource? instead = null)
    {
        try
        {
            lock (gate)
            {
                var now = milliseconds();
                var quick = keptAt is { } last && now - last < QuickPressMilliseconds;
                if (!active || sceneComing || Loaded() ||
                    (held ? !LooksAgain() && (instead is null || !heldAsk) : !returning && !quick))
                {
                    return false;
                }
                (pressing, asking) = (true, instead is not null);
                keptAt = now;
                log?.Invoke("beacon kept on by a press");
                try
                {
                    AnswerLocked(instead, now);
                }
                finally
                {
                    (pressing, asking) = (false, false);
                }
                return true;
            }
        }
        catch (Exception e)
        {
            FailedRead(e);
            return true;
        }
    }

    /// <summary>Whether what it guides to came from <paramref name="asked"/>.</summary>
    internal bool IsFrom(BeaconSource asked)
    {
        lock (gate)
        {
            return ReferenceEquals(source, asked);
        }
    }

    private void AnswerLocked(BeaconSource? instead, long now)
    {
        if (instead is not null && !ReferenceEquals(source, instead))
        {
            source = instead;
            target = null;
            DropChoiceLocked();
            route.Reset();
            (exit, atCrossing, interrupted, fresh, findingSince) = (null, false, true, true, null);
            PauseLocked("the objective instead");
        }
        if (interrupted)
        {
            noneSaid = false;
            // A press while it is already looking on this map doesn't put the answer off (#1871). Another map has its own
            // time, and a press where it waits asks anew.
            var here = field.MapId();
            if (findingSince is null || findingOn != here || (held && here == map))
            {
                (findingSince, findingOn) = (now, here);
            }
            ComeBackLocked(now);
        }
        else if (target is { } found)
        {
            SayAgain(Name(found), moved: false, now);
        }
        else
        {
            FindingLocked();
        }
    }

    // Waiting on a map with nothing to guide to isn't coming back, until the player is on another map or a scene has
    // played, which may have given an objective here.
    private bool LooksAgain() =>
        (heldAsk && storyMoved) || (field.MapId() is { } here && here != map);

    private void FindingLocked()
    {
        findingSaid = true;
        Say(BeaconChoice.FindingText);
    }

    // Still nothing to guide to here: quiet, unless a press asked. The objective key's gets the line (#2111), the guide
    // key's is the cancel it is while guidance waits.
    private void StayHeldLocked(string? text)
    {
        if (pressing && !asking)
        {
            EndLocked();
            Say(OffText);
            return;
        }
        var owed = findingSaid || asking;
        HoldLocked("still nothing", heldText, exit);
        if (owed)
        {
            noneSaid = text is not null;
            Say(text ?? heldText);
        }
    }

    // A line of guidance coming back: queued after the scene's last line or the area's name, unless it answers a press.
    private void Say(string text) => announcer.Announce(new Announcement(text, Interrupt: pressing));
}
