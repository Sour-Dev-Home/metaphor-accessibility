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
    /// silently, so nothing reaches the game.</summary>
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
        try
        {
            lock (gate)
            {
                if (target is not { } guided)
                {
                    return;
                }
                var now = milliseconds();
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
                        if (!paused)
                        {
                            paused = true;
                            sounding = false;
                            cues.Silence(ToneChannel.Guidance);
                            log?.Invoke("beacon pause: not free roam" + Locks());
                        }
                        return;
                    }
                    if (paused)
                    {
                        paused = false;
                        log?.Invoke("beacon resume: free roam held" + Locks());
                        nextPulseAt = now;
                        // Back on another map the target is gone: it ends and says so (#1581).
                        if (field.MapId() != map)
                        {
                            EndLocked();
                            off = offLine.Line();
                            log?.Invoke("beacon end: map changed");
                            return;
                        }
                    }
                    if (field.ReadPose() is not { } pose)
                    {
                        EndLocked();
                        return;
                    }
                    var (far, _, inReach) = Nearby.Measure(pose, guided.Unit, guided.DoorReachValue);
                    if (Arrived(far, inReach) && WaypointRoute.SameFloor(pose, guided.Height))
                    {
                        if (guided.Then?.Invoke(pose) is { } following)
                        {
                            // An intermediate route point (#1796): a soft cue, and on to the next point, saying nothing.
                            target = following;
                            route.Reset();
                            sounding = false;
                            nextPulseAt = now;
                            cues.Silence(ToneChannel.Guidance);
                            cues.Play(Cue.Mark);
                            log?.Invoke("beacon step: route point reached, next point");
                            return;
                        }
                        EndLocked();
                        reached = $"Reached {Name(guided)}";
                        var unit = guided.Unit;
                        log?.Invoke(string.Create(CultureInfo.InvariantCulture,
                            $"beacon reached kind={unit.Kind} at=({unit.X:0.#},{unit.Y:0.#},{unit.Z:0.#}) player=({pose.X:0.#},{pose.Y:0.#},{pose.Z:0.#}) distance={far:0.#} inReach={inReach}"));
                        return;
                    }
                    distance = far;
                    // The beep's direction is from what is ahead on screen, the camera-relative frame (maintainer, by
                    // ear 2026-11-21 on PR #667); the facing, which the reach test needs, stands in when it isn't read.
                    var aim = route.Aim(guided.Unit, pose, now, ref noRoute) ??
                        new Vector3(guided.Unit.X, guided.Unit.Y, guided.Unit.Z);
                    // As near as the cells go (#1871): said once, and the beep goes on, for an exit past the edge.
                    reached = route.AtEdge(pose) ? NearestText + Name(guided) : null;
                    bearing = CameraFrame.Bearing(pose, aim.X, aim.Z);
                    elevation = CameraFrame.Elevation(pose, aim.X, aim.Y, aim.Z);
                }
                if (paused)
                {
                    return;
                }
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
                    pulseEndsAt = now + PulseMilliseconds;
                    nextPulseAt = now + IntervalMilliseconds(distance);
                }
            }
        }
        catch (Exception)
        {
            End();
            return;
        }
        finally
        {
            if (reached is not null)
            {
                announcer.Announce(new Announcement(reached, Interrupt: true));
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

    // The player's lock values for a pause or resume log line (#702's probe); empty without the message log, so out of dev mode.
    private string Locks() => log is not null && field.PlayerLocks() is { } locks ? " " + locks : "";
}
