using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Metaphor.Core.Announcements;
using Metaphor.Core.Cues;

namespace Metaphor.Features.Field;

/// <summary>Where the <see cref="Beacon"/>'s target came from, so that it can be looked for again after the game took
/// control (#2073).</summary>
/// <param name="OnAnyMap">Whether it can be looked for on another map than it was found on: the objective can, a thing
/// the player picked can't.</param>
/// <param name="IsOn">Whether the player still has this kind of guidance on in the settings.</param>
/// <param name="Find">The target now, on the map and from the pose given; or what to say when there is none.</param>
public sealed record BeaconSource(bool OnAnyMap, Func<bool> IsOn, Func<int?, FieldPose, ObjectiveAnswer> Find)
{
    /// <summary>A place that is always there, such as the map cursor's spot.</summary>
    public static BeaconSource Place(BeaconTarget target, Func<bool>? isOn = null) =>
        new(false, isOn ?? (() => true), (_, _) => new(target, null));
}

// Carrying on after the game took control (#2073): a battle, menu, line, scene or map change interrupts the guidance, and
// once free roam has held the target is found again from its source and a route planned from where the player stands.
public sealed partial class Beacon
{
    /// <summary>How soon after carrying on to the same thing on the same map the next time is silent but for the beep:
    /// several short interruptions in a row, such as lines of one conversation, say it once. Ours, to tune by ear
    /// [NEEDS VERIFICATION by ear].</summary>
    public const long AgainQuietMilliseconds = 20_000;

    /// <summary>How long the target may stay unread, as while a new map's markers load, before guidance ends.</summary>
    public const long FindLimitMilliseconds = 5000;

    /// <summary>How often it is looked for meanwhile.</summary>
    public const long FindRetryMilliseconds = 500;

    /// <summary>The longest an action crossing (#2054) may take, free roam's settling included, for the route to go on as
    /// it was; after that the target is looked for again. Ours: how long the game's jump takes is [NEEDS VERIFICATION].
    /// </summary>
    public const long CrossingMilliseconds = 10_000;

    /// <summary>How long after carrying on the beacon's other lines wait their turn too: they follow a scene's last line
    /// or the area's name, not the player's own walk.</summary>
    public const long QueueMilliseconds = 5000;

    private BeaconSource? source;
    private bool away;
    private long? resumedAt;
    private bool interrupted;
    private long interruptedAt;
    private bool atCrossing;
    private long? findingSince;
    private long findAt;
    private bool againOwed;
    private long? againAt;
    private string? againName;
    private int interruptions;

    /// <summary>How often the game has taken control from guidance that carries on by itself: auto-walk stops when it
    /// changes, so it never moves the player again by itself.</summary>
    public int Interruptions => Volatile.Read(ref interruptions);

    /// <summary>What is said when guidance to <paramref name="name"/> carries on by itself.</summary>
    public static string AgainText(string name) => $"Guiding to {name} again";

    // Under the gate, as the rest below. The game took control: quiet until ResumeLocked, with a pick still being made
    // dropped, as it was made from a story and a place that may have changed.
    private void InterruptLocked(string why)
    {
        atCrossing = !interrupted && target is not null && route.AtCrossingSpot;
        interrupted = true;
        away = false;
        Interlocked.Increment(ref interruptions);
        interruptedAt = milliseconds();
        findingSince = null;
        DropChoiceLocked();
        PauseLocked(why);
    }

    // Quiet, with the target kept.
    private void PauseLocked(string why)
    {
        paused = true;
        sounding = false;
        cues.Silence(ToneChannel.Guidance);
        log?.Invoke($"beacon pause: {why}" + Locks());
    }

    // One poll while interrupted. Every line is queued: it must not cut the line of a scene just over or the area's name.
    private void ResumeLocked(long now)
    {
        if (!roam.Open())
        {
            findingSince = null;
            var taken = !field.InFreeRoam();
            if (taken && !away)
            {
                // Taken again after a moment of free roam, in which the player may have started auto-walk.
                Interlocked.Increment(ref interruptions);
            }
            away = taken;
            return;
        }
        away = false;
        if (now - interruptedAt < FreeRoamSettleMilliseconds || (findingSince is not null && now < findAt))
        {
            return;
        }
        if (findingSince is null)
        {
            findingSince = now;
            log?.Invoke("beacon resume: free roam held" + Locks());
        }
        if (source is not { } from || !from.IsOn() || !resumeOn())
        {
            EndAndSay("turned off in the settings");
            return;
        }
        var (read, here, pose, answer) = FindAgain(from);
        var moved = map is not null && here != map;
        // On a new map what says where the objective is may still load, so finding nothing there isn't final yet.
        if (!read || (moved && answer is { Target: null, Choice: null } && answer.Text != ObjectiveGuide.ArrivedText))
        {
            if (now - findingSince >= FindLimitMilliseconds)
            {
                EndAndSay(read ? "no target on this map" : "target unread");
                return;
            }
            findAt = now + FindRetryMilliseconds;
            return;
        }
        if (answer is null && moved)
        {
            EndAndSay("map changed");
            return;
        }
        if (answer is { Target: null, Choice: null })
        {
            EndAndSay("no target now", answer.Text == ObjectiveGuide.ArrivedText ? answer.Text : null);
            return;
        }
        map = here;
        paused = false;
        interrupted = false;
        nextPulseAt = now;
        resumedAt = now;
        if (answer is null)
        {
            log?.Invoke("beacon again: over the crossing");
            return;
        }
        if (answer.Choice is { } found)
        {
            target = null;
            route.Reset();
            choice = found;
            picking = found.Begin();
            pickingSince = now;
            log?.Invoke("beacon again: routes asked");
            againOwed = found.Name is null;
            if (moved)
            {
                againName = null;
            }
            if (found.Name is { } name)
            {
                SayAgain(name, moved, now);
            }
            return;
        }
        var next = answer.Target!;
        var same = !moved && target is { } before && SamePlace(before, next);
        target = next;
        if (same)
        {
            route.Again(next, pose);
        }
        else
        {
            route.Reset();
        }
        log?.Invoke(string.Create(CultureInfo.InvariantCulture, $"beacon again: moved={moved} same={same}"));
        LogStart(next.Unit);
        // Come back to it already there, the poll that follows says "Reached".
        if (!ArrivedLocked(pose, next))
        {
            SayAgain(Name(next), moved, now);
        }
    }

    // Reads the map and the pose and asks the source. Read is false when something can't be read yet. The answer is null
    // when there is nothing to ask: a picked thing on another map, or the player only went over the crossing the route
    // leads over (#2054), where the route goes on as it was.
    [SuppressMessage("Design", "CA1031", Justification = "A failed read must never reach the game; it reads as unknown.")]
    private (bool Read, int? Map, FieldPose Pose, ObjectiveAnswer? Answer) FindAgain(BeaconSource from)
    {
        try
        {
            var here = field.MapId();
            if ((here is null && map is not null) || field.ReadPose() is not { } pose)
            {
                return default;
            }
            var moved = map is not null && here != map;
            if (moved ? !from.OnAnyMap : OverTheCrossing(pose))
            {
                return (true, here, pose, null);
            }
            var answer = from.Find(here, pose);
            return (!answer.Unread, here, pose, answer);
        }
        catch (Exception)
        {
            return default;
        }
    }

    // Whether the game only took the player over the crossing: they stood in its spot, no scene played, it was as short
    // as a jump, and they are on the other side.
    private bool OverTheCrossing(FieldPose pose) =>
        atCrossing && milliseconds() - interruptedAt <= CrossingMilliseconds && route.Over(pose);

    private void SayAgain(string name, bool moved, long now)
    {
        var repeats = !moved && name == againName && againAt is { } at && now - at < AgainQuietMilliseconds;
        (againName, againAt, againOwed) = (name, now, false);
        if (!repeats)
        {
            announcer.Announce(new Announcement(AgainText(name), Interrupt: false));
        }
    }

    // Ends guidance by itself and says so.
    private void EndAndSay(string why, string? text = null)
    {
        EndLocked();
        log?.Invoke("beacon end: " + why);
        announcer.Announce(new Announcement(text ?? offLine.Line(), Interrupt: false));
    }

    private bool ArrivedLocked(FieldPose pose, BeaconTarget guided)
    {
        var (far, _, inReach) = Nearby.Measure(pose, guided.Unit, guided.DoorReachValue);
        // Over a break still to cross, only the game's own reach counts (#2054).
        return (inReach || !route.CrossingAhead) && Arrived(far, inReach) && WaypointRoute.SameFloor(pose, guided.Height);
    }

    private static bool SamePlace(BeaconTarget a, BeaconTarget b) =>
        a.Unit.X == b.Unit.X && a.Unit.Z == b.Unit.Z && a.Height == b.Height && a.OnGround == b.OnGround &&
        (a.Height is not null || Math.Abs(a.Unit.Y - b.Unit.Y) <= WaypointRoute.ReachHeight);
}
