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
    // When it began to look, and on which map.
    private long? findingSince;
    private int? findingOn;
    private long findAt;
    private bool againOwed;
    private long? againAt;
    private string? againName;
    private int interruptions;
    // Guidance to the objective with nothing to guide to on this map: quiet until another map, or until the game has
    // taken control and the story may have moved on.
    private bool held;
    private bool heldAsk;
    private string heldText = "";
    private bool noneSaid;
    // The exit reached on this map, whose beep doesn't start again here.
    private BeaconTarget? exit;
    private string exitText = "";
    // A scene has played since, so another exit may be the way on now.
    private bool storyMoved;
    private bool loadAsked;

    /// <summary>How often guidance that carries on by itself has stopped for a while, the game having taken control or
    /// nothing being left to guide to on this map: auto-walk stops when it changes, so it never moves the player again
    /// by itself.</summary>
    public int Interruptions => Volatile.Read(ref interruptions);

    /// <summary>What is said when guidance to <paramref name="name"/> carries on by itself.</summary>
    public static string AgainText(string name) => $"Guiding to {name} again";

    // Under the gate, as the rest below. The game took control: quiet until ResumeLocked, with a pick still being made
    // dropped, as it was made from a story and a place that may have changed.
    private void InterruptLocked(string why)
    {
        atCrossing = !interrupted && target is not null && route.AtCrossingSpot;
        heldAsk = true;
        interrupted = true;
        away = false;
        Interlocked.Increment(ref interruptions);
        interruptedAt = milliseconds();
        findingSince = null;
        (returning, findingSaid, fresh) = (true, false, false);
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
        if (Loaded())
        {
            LeftLocked("save loaded");
            return;
        }
        if (!roam.Open())
        {
            findingSince = null;
            var taken = !field.InFreeRoam();
            heldAsk |= taken;
            sceneComing &= !taken;
            if (taken && !away)
            {
                // Taken again after a moment of free roam, in which the player may have started auto-walk.
                Interlocked.Increment(ref interruptions);
            }
            away = taken;
            return;
        }
        away = false;
        // Free roam with the load question gone: the player said no.
        loadAsked = false;
        sceneComing = false;
        if (held && source?.IsOn() == true && resumeOn() && !heldAsk && (field.MapId() is not { } at || at == map))
        {
            return;
        }
        if (now - interruptedAt < FreeRoamSettleMilliseconds || (findingSince is not null && now < findAt))
        {
            return;
        }
        if (findingSince is null)
        {
            (findingSince, findingOn) = (now, field.MapId());
            log?.Invoke("beacon resume: free roam held" + Locks());
        }
        ComeBackLocked(now);
    }

    // Looks for the target and carries on to it, once free roam has held or at once for a press.
    private void ComeBackLocked(long now)
    {
        if (source is not { } from || !from.IsOn() || !resumeOn())
        {
            EndAndSay("turned off in the settings");
            return;
        }
        var (read, here, pose, answer) = FindAgain(from);
        var moved = map is not null && here != map;
        // On a new map what says where the objective is may still load, so finding nothing there isn't final yet.
        var none = answer is { Target: null, Choice: null, Exit: null } &&
            answer.Text?.StartsWith(ObjectiveGuide.ArrivedText, StringComparison.Ordinal) != true;
        if (!read || (moved && none))
        {
            if (now - findingSince < FindLimitMilliseconds)
            {
                findAt = now + FindRetryMilliseconds;
                if (pressing)
                {
                    FindingLocked();
                }
            }
            else if (held && here == map)
            {
                StayHeldLocked(answer?.Text);
            }
            else if (from.OnAnyMap && none && !Unreachable(answer) &&
                answer?.Text is { } unread and not ObjectiveGuide.LoadingText)
            {
                HoldNoneLocked(here, unread);
            }
            else
            {
                EndAndSay(read ? "no way to the target" : "target unread");
            }
            return;
        }
        if (answer is null && moved)
        {
            EndAndSay("map changed");
            return;
        }
        if (moved)
        {
            exit = null;
        }
        if (answer is { Target: null, Choice: null })
        {
            if (!none)
            {
                map = here;
                ArrivedAtLocked(answer);
            }
            else if (Unreachable(answer))
            {
                EndAndSay("no way to the target", pressing ? answer.Text : null);
            }
            else if (held)
            {
                StayHeldLocked(answer?.Text);
            }
            else if (from.OnAnyMap)
            {
                HoldNoneLocked(here, answer.Text!);
            }
            else
            {
                EndAndSay("no target now");
            }
            return;
        }
        if (exit is { } reached && answer?.Target is { } found && StillReached(reached, found))
        {
            HoldLocked("the same exit", exitText, reached);
            return;
        }
        map = here;
        paused = false;
        interrupted = false;
        held = false;
        returning = true;
        noneSaid = false;
        nextPulseAt = now;
        resumedAt = now;
        if (answer is null)
        {
            log?.Invoke("beacon again: over the crossing");
            if (pressing && target is { } ahead)
            {
                SayAgain(Name(ahead), moved, now);
            }
            return;
        }
        if (answer.Choice is { } asked)
        {
            target = null;
            route.Reset();
            choice = asked;
            picking = asked.Begin();
            pickingSince = now;
            log?.Invoke("beacon again: routes asked");
            // With an exit reached here the pick may be that exit again, so nothing is said before it is known.
            againOwed = asked.Name is null || exit is not null || pressing;
            if (moved)
            {
                againName = null;
            }
            if (pressing)
            {
                FindingLocked();
            }
            else if (!againOwed && asked.Name is { } name)
            {
                SayAgain(name, moved, now);
            }
            return;
        }
        exit = null;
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
        else if (pressing)
        {
            EndAndSay("already there", $"Already next to {Name(next)}");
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
        catch (Exception e)
        {
            log?.Invoke($"beacon again: read failed: {e.GetType().Name}");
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
        if (pressing || (!repeats && !findingSaid))
        {
            returning = false;
            Say(fresh ? $"Guiding to {name}" : AgainText(name));
        }
    }

    // Whether reaching this only leads on: an exit on the way to the objective, with guidance carrying on.
    private bool CarriesOnPast(BeaconTarget reached) =>
        source is { OnAnyMap: true } && resumeOn() && FieldExits.LeadsOn(reached);

    // After an exit reached on this map another one isn't guided to either, unless the story has moved on since: which
    // of two exits leads on is by the nearer, so walking about would start the beep again. A press asks for it, though.
    private bool StillReached(BeaconTarget reached, BeaconTarget found) =>
        !pressing && !findingSaid && FieldExits.LeadsOn(found) && (!storyMoved || SamePlace(reached, found));

    // The objective is on this map with no path from the floor the player stands on. Guidance ends, as they can walk to
    // the right floor, where nothing would tell a silent wait to look again.
    private static bool Unreachable(ObjectiveAnswer? answer) =>
        answer?.Text is ObjectiveGuide.NoPathText or ObjectiveGuide.AboveText or ObjectiveGuide.BelowText;

    // Quiet on this map, at the exit reached or with nothing to guide to; text is what auto-walk's key says meanwhile.
    private void HoldLocked(string why, string text, BeaconTarget? at)
    {
        target = null;
        DropChoiceLocked();
        route.Reset();
        (held, heldAsk, heldText, storyMoved) = (true, false, text, false);
        noneSaid &= at is null;
        (exit, exitText) = (at, at is null ? "" : text);
        interrupted = true;
        away = false;
        interruptedAt = milliseconds();
        findingSince = null;
        againName = null;
        (returning, findingSaid, fresh, keptAt) = (false, false, false, null);
        Interlocked.Increment(ref interruptions);
        PauseLocked(why);
    }

    // Nothing to guide to on this map: said once until guidance carries on, with the line a press would get.
    private void HoldNoneLocked(int? here, string text)
    {
        map = here;
        HoldLocked("no target on this map", text, null);
        if (!noneSaid)
        {
            noneSaid = true;
            Say(text);
        }
    }

    // Already there when it was looked for: the objective ends guidance, an exit on the way to it doesn't.
    private void ArrivedAtLocked(ObjectiveAnswer there)
    {
        var known = exit is { } before && there.Exit is { } same && StillReached(before, same);
        if (there.Exit is { } leads && CarriesOnPast(leads))
        {
            HoldLocked("at the exit", there.Text!, leads);
        }
        else
        {
            EndLocked();
            log?.Invoke("beacon end: already there");
        }
        if (!known || pressing)
        {
            Say(there.Text!);
        }
    }

    /// <summary>With guidance waiting for another map, why there is nothing to walk to here; else null. Away from the
    /// exit it was reached at there is: guidance ends without a line, for the caller to start again.</summary>
    internal string? Waits()
    {
        var pose = field.ReadPose();
        var here = field.MapId();
        lock (gate)
        {
            // On another map it is looked for again by itself, and the walk waits for that.
            if (!held || here != map)
            {
                return null;
            }
            if (exit is { } left && pose is { } at && !ArrivedLocked(at, left))
            {
                EndLocked();
                log?.Invoke("beacon end: started again from the exit");
                return null;
            }
            return heldText;
        }
    }

    /// <summary>The game asks whether to load a save, or (<paramref name="asked"/> false) another screen shows the
    /// player said no. A load then shows as the map going unread, or changing, before free roam is back.</summary>
    internal void LoadAsked(bool asked)
    {
        lock (gate)
        {
            loadAsked = asked && active;
        }
    }

    /// <summary>The player is leaving this save for the title screen: guidance that carries on by itself ends for good,
    /// and says so. Does nothing when idle, or with <see cref="FieldFeature.GuidanceResume"/> off.</summary>
    internal void SaveLeft()
    {
        lock (gate)
        {
            if (active && resumeOn())
            {
                LeftLocked("title screen");
            }
        }
    }

    private bool Loaded() =>
        loadAsked && field.MapId() is var here && (here is null || (map is not null && here != map));

    private void LeftLocked(string why)
    {
        EndLocked();
        log?.Invoke("beacon end: " + why);
        // Without the next-step hint: there is no next step on a title or loading screen.
        announcer.Announce(new Announcement(OffText, Interrupt: false));
    }

    // A read threw: guidance ends, and with it carrying on by itself the player hears so.
    private void FailedRead(Exception e)
    {
        lock (gate)
        {
            if (!active)
            {
                return;
            }
            log?.Invoke($"beacon end: read failed: {e.GetType().Name}");
            if (resumeOn())
            {
                EndAndSay("read failed");
            }
            else
            {
                EndLocked();
            }
        }
    }

    // Ends guidance by itself and says so.
    private void EndAndSay(string why, string? text = null)
    {
        EndLocked();
        log?.Invoke("beacon end: " + why);
        Say(text ?? offLine.Line());
    }

    private bool ArrivedLocked(FieldPose pose, BeaconTarget guided)
    {
        var (far, _, inReach) = Nearby.Measure(pose, guided.Unit, guided.DoorReachValue);
        // Over a break still to cross, only the game's own reach counts (#2054); the way to the next room is walked
        // through, never arrived at (#2109).
        return guided.Room is not { WayOn: true } && (inReach || !route.CrossingAhead) && Arrived(far, inReach) && WaypointRoute.SameFloor(pose, guided.Height);
    }

    private static bool SamePlace(BeaconTarget a, BeaconTarget b) =>
        a.Unit.X == b.Unit.X && a.Unit.Z == b.Unit.Z && a.Height == b.Height && a.OnGround == b.OnGround && a.Floor == b.Floor &&
        (a.Height is not null || Math.Abs(a.Unit.Y - b.Unit.Y) <= WaypointRoute.ReachHeight);
}
