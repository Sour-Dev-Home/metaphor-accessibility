using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Numerics;
using Metaphor.Core.Announcements;
using Metaphor.Core.Cues;

namespace Metaphor.Features.Field;

// The polling and pulsing half of Beacon: Tick reads the field, pauses or ends the guidance, and sounds the pulses.
public sealed partial class Beacon
{
    /// <summary>Moves the beacon on to now: reads the field when a poll is due, stops on arrival or on leaving free
    /// roam, and starts or ends a pulse when one is due. Returns at once when idle. A read that throws stops it
    /// silently, or with "Guidance off" while <see cref="FieldFeature.GuidanceResume"/> is on.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "A failed read must never reach the game; it stops the beacon.")]
    public void Tick()
    {
        if (!active)
        {
            if (offLine.Due() is { } line)
            {
                announcer.Announce(new Announcement(line, Interrupt: true));
            }
            return;
        }
        string? reached = null;
        string? off = null;
        string? noRoute = null;
        var queue = false;
        try
        {
            lock (gate)
            {
                var now = milliseconds();
                if (interrupted)
                {
                    if (!polled || now - polledAt >= PollMilliseconds)
                    {
                        (polled, polledAt) = (true, now);
                        ResumeLocked(now);
                        // Guiding again: the poll below reads the field from here.
                        polled = interrupted;
                    }
                    if (interrupted || !active)
                    {
                        return;
                    }
                }
                queue = resumedAt is { } since && now - since < QueueMilliseconds;
                if (choice is not null)
                {
                    if (polled && now - polledAt < PollMilliseconds)
                    {
                        return;
                    }
                    (polled, polledAt) = (true, now);
                    if (!TakeChoice(now))
                    {
                        return;
                    }
                    (polled, nextPulseAt) = (false, now);
                }
                if (target is not { } guided)
                {
                    return;
                }
                if (!polled || now - polledAt >= PollMilliseconds)
                {
                    polled = true;
                    polledAt = now;
                    // Out of free roam the beep pauses and comes back when free roam has held (#702, #709); on another
                    // map it ends.
                    if (!pauseOn())
                    {
                        // The pause is its own setting while it is tested (#783): off, leaving free roam ends the
                        // beep as before.
                        paused = false;
                        if (!field.InFreeRoam())
                        {
                            EndLocked();
                            return;
                        }
                    }
                    else if (!roam.Open())
                    {
                        // Free roam still settling after a press is only a pause: nothing was interrupted.
                        if (resumeOn() && !field.InFreeRoam())
                        {
                            InterruptLocked("not free roam");
                        }
                        else if (!paused)
                        {
                            PauseLocked("not free roam");
                        }
                        return;
                    }
                    if (paused)
                    {
                        paused = false;
                        log?.Invoke("beacon resume: free roam held" + Locks());
                        nextPulseAt = now;
                        // Back on another map the target is gone: it ends and says so (#1581).
                        if (!resumeOn() && field.MapId() != map)
                        {
                            EndLocked();
                            off = offLine.Line();
                            log?.Invoke("beacon end: map changed");
                            return;
                        }
                    }
                    // A map that changed, or a pose that went, with free roam still read as open: an interruption too.
                    if (resumeOn() && field.MapId() is { } here && here != (map ??= here))
                    {
                        InterruptLocked("map changed");
                        return;
                    }
                    if (field.ReadPose() is not { } pose)
                    {
                        if (resumeOn())
                        {
                            InterruptLocked("no pose");
                            return;
                        }
                        EndLocked();
                        return;
                    }
                    var (far, _, inReach) = Nearby.Measure(pose, guided.Unit, guided.DoorReachValue);
                    if (guided.Room?.Elsewhere(pose) is { } there)
                    {
                        // The player is in another room of the map (#2109): on to that room's target, with no step where
                        // it is the same place.
                        if (!SamePlace(there, guided))
                        {
                            StepLocked(there, now, "another room, its target");
                            return;
                        }
                        target = guided = there;
                    }
                    if (ArrivedLocked(pose, guided))
                    {
                        if (guided.Then?.Invoke(pose) is { } following)
                        {
                            // An intermediate route point (#1796).
                            StepLocked(following, now, "route point reached, next point");
                            return;
                        }
                        // A lift (#2224) says what to do there, on reaching it and while guidance waits at it.
                        reached = guided.Arrival ?? $"Reached {Name(guided)}";
                        if (CarriesOnPast(guided))
                        {
                            HoldLocked("reached the exit", guided.Arrival ?? $"Already at {Name(guided)}", guided);
                        }
                        else
                        {
                            EndLocked();
                        }
                        var unit = guided.Unit;
                        log?.Invoke(string.Create(CultureInfo.InvariantCulture,
                            $"beacon reached kind={unit.Kind} at=({unit.X:0.#},{unit.Y:0.#},{unit.Z:0.#}) player=({pose.X:0.#},{pose.Y:0.#},{pose.Z:0.#}) distance={far:0.#} inReach={inReach}"));
                        return;
                    }
                    distance = far;
                    // The beep's direction is from what is ahead on screen, the camera-relative frame (maintainer, by
                    // ear 2026-11-21 on PR #667); the facing, which the reach test needs, stands in when it isn't read.
                    var aim = route.Aim(guided, pose, now, ref noRoute) ??
                        new Vector3(guided.Unit.X, guided.Unit.Y, guided.Unit.Z);
                    // As near as the cells go (#1871): said once, and the beep goes on, for an exit past the edge.
                    reached = route.AtEdge(pose) ? NearestText + Name(guided)
                        : route.AtCrossing(pose) ? TextFor(route.SpotKind) : null;
                    waiting = route.WaitsAtCrossing(pose);
                    bearing = CameraFrame.Bearing(pose, aim.X, aim.Z);
                    elevation = CameraFrame.Elevation(pose, aim.X, aim.Y, aim.Z);
                }
                if (paused)
                {
                    return;
                }
                // The controller's heartbeat beside the beep (#2296): its own rate, by the distance to the target.
                heartbeat?.Guide(now, distance);
                if (sounding && now >= pulseEndsAt)
                {
                    cues.Silence(ToneChannel.Guidance);
                    sounding = false;
                }
                if (now >= nextPulseAt)
                {
                    // Placed by the shared frame: muffled behind and narrowed by height while on (#903, #650). No
                    // near-field glide (#1035): the aim is a corner or the target, not something passed nearby.
                    cues.Hold(ToneChannel.Guidance,
                        placement.Place(new HeldTone(Hertz(bearing), 0, Volume), bearing, elevation));
                    sounding = true;
                    (returning, findingSaid) = (false, false);
                    pulseEndsAt = now + PulseMilliseconds;
                    nextPulseAt = now + IntervalMilliseconds(distance);
                }
            }
        }
        catch (Exception e)
        {
            FailedRead(e);
            return;
        }
        finally
        {
            if (reached is not null)
            {
                announcer.Announce(new Announcement(reached, Interrupt: !queue));
            }
            else if (off is not null)
            {
                announcer.Announce(new Announcement(off, Interrupt: true));
            }
            else if (noRoute is not null)
            {
                announcer.Announce(new Announcement(noRoute, Interrupt: false));
            }
        }
    }

    // On to the next target with a soft cue, saying nothing (#1796), under the gate.
    private void StepLocked(BeaconTarget next, long now, string why)
    {
        target = next;
        route.Reset();
        sounding = false;
        nextPulseAt = now;
        cues.Silence(ToneChannel.Guidance);
        cues.Play(Cue.Mark);
        log?.Invoke("beacon step: " + why);
    }

    // One poll of a target still being picked (#2040), under the gate: true once it is the target. What is said is said
    // under the gate, so a press on another thread can't turn guidance off between the pick landing and its line,
    // and queued: the player may have asked for something else since. Out of
    // free roam or on another map the pick is dropped rather than held, since its line would come long after the press;
    // with guidance carrying on (#2073) a new one is made once free roam has held.
    private bool TakeChoice(long now)
    {
        _ = roam.Open();
        var open = field.InFreeRoam();
        if (resumeOn() && (!open || field.MapId() != map))
        {
            InterruptLocked(open ? "map changed while picking" : "not free roam while picking");
            return false;
        }
        if (!open)
        {
            EndLocked();
            offLine.Owe();
            log?.Invoke("beacon end: not free roam while picking");
            return false;
        }
        if (field.MapId() != map)
        {
            return EndChoice("map changed");
        }
        if (picking is not { IsCompleted: true } done || choice is not { } made)
        {
            return false;
        }
        if (!done.IsCompletedSuccessfully)
        {
            return EndChoice($"pick failed: {done.Exception?.InnerException?.GetType().Name}");
        }
        var picked = done.Result;
        var unit = picked.Unit;
        log?.Invoke(string.Create(CultureInfo.InvariantCulture, $"beacon picked after={now - pickingSince}ms"));
        if (exit is { } before && StillReached(before, picked))
        {
            HoldLocked("the same exit", exitText, before);
            return false;
        }
        exit = null;
        if (made.Name is null || againOwed)
        {
            if (field.ReadPose() is not { } pose)
            {
                return EndChoice("no pose");
            }
            var (far, _, inReach) = Nearby.Measure(pose, unit, picked.DoorReachValue);
            if (Arrived(far, inReach) && WaypointRoute.SameFloor(pose, picked.Height))
            {
                ArrivedAtLocked(ObjectiveAnswer.Arrived(picked));
                return false;
            }
            if (againOwed)
            {
                SayAgain(Name(picked), moved: false, now);
            }
            else
            {
                announcer.Announce(new Announcement($"Guiding to {Name(picked)}", Interrupt: false));
            }
        }
        // The target first: a reader without the gate (GuideControl.Walk) then always finds one of the two.
        Volatile.Write(ref target, picked);
        DropChoiceLocked();
        LogStart(unit);
        return true;
    }

    // Ends a pick that can't land and says so, under the gate.
    private bool EndChoice(string why)
    {
        EndLocked();
        log?.Invoke("beacon end: " + why);
        announcer.Announce(new Announcement(offLine.Line(), Interrupt: false));
        return false;
    }

    // The player's lock values for a pause or resume log line (#702's probe); empty without the message log, so out of dev mode.
    private string Locks() => log is not null && field.PlayerLocks() is { } locks ? " " + locks : "";
}
