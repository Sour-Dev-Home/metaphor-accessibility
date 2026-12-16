using System.Diagnostics.CodeAnalysis;

namespace Metaphor.Features.Field;

/// <summary>The guide key's beacon (#183, #724): it starts the <see cref="Beacon"/> toward the thing last stepped to on
/// the nearby list, or the nearest not already reached once that step is forgotten, and stops it when it's on.
/// <see cref="FieldControls"/> takes the reads, speaks the lines and moves the beacon on each read.</summary>
internal sealed class GuideControl(Beacon beacon, IFieldReads field, NearbyListControl list, Func<bool> isOn)
{
    private void Start(BeaconTarget target) =>
        beacon.Start(target, new BeaconSource(false, isOn, (_, _) => list.Again(target)));

    /// <summary>Stops the beacon when it's on, but keeps it on while it is coming back after an interruption
    /// (<see cref="Beacon.KeepOn"/>); otherwise starts it toward the thing last stepped to, while the step is
    /// remembered, or else the nearest thing not already reached (<see cref="Beacon.Arrived(NearbyThing)"/>). Returns
    /// the line to say instead when it starts nothing: a thing already reached is "Already next to" (#183, by ear
    /// 2026-11-22: the nearest, a person within reach, was "Reached" at once). A read that throws starts nothing and
    /// says nothing.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "A failed read must never reach the game; it says nothing.")]
    public string? Toggle()
    {
        if (beacon.Active)
        {
            if (!beacon.KeepOn())
            {
                beacon.Stop();
            }
            return null;
        }
        var stepped = list.Stepped();
        BeaconTarget? target;
        string? said;
        try
        {
            target = stepped is not null ? Unreached(stepped, out said) : NearestUnreached(out said);
        }
        catch (Exception)
        {
            return null;
        }
        if (target is not null)
        {
            Start(target);
        }
        return said;
    }

    /// <summary>Auto-walk's start (#184, the maintainer's decision of 2026-12-07, after by ear run 6 said "Start the
    /// guidance beep first" to a thing just picked): the beacon guides to the thing stepped to on the list, started now
    /// unless it already guides there; with none stepped, to what it already guides to, else to the objective
    /// <paramref name="objective"/> starts (null when objective guidance is off). One line at most: the beacon's
    /// "Guiding to", "Walking to" when it already guided there, or why it can't. A read that throws says nothing.
    /// </summary>
    [SuppressMessage("Design", "CA1031", Justification = "A failed read must never reach the game; it says nothing.")]
    public WalkStart Walk(Func<string?>? objective)
    {
        try
        {
            if (list.Stepped() is { } stepped && !Equals(beacon.Target, stepped))
            {
                if (Unreached(stepped, out var said) is not { } target)
                {
                    return new(false, said);
                }
                Start(target);
                return new(true, null);
            }
            if (beacon.Waits() is { } why)
            {
                return new(false, why);
            }
            if (beacon.Interrupted)
            {
                // It looks for the target again once free roam has held (#2073), which may be another, or none.
                return new(true, BeaconChoice.FindingText);
            }
            if (beacon.Choice is { } choice)
            {
                // The objective key's pick is still being made (#2040): it walks there once it is. Read before the
                // target, which is set before the pick is cleared.
                return new(true, choice.Name is { } name ? $"Walking to {name}" : BeaconChoice.FindingText);
            }
            if (beacon.Target is { } guided)
            {
                return new(true, $"Walking to {Beacon.Name(guided)}");
            }
            objective?.Invoke();
            return beacon.Active ? new(true, null) : new(false, AutoWalk.NoTargetText);
        }
        catch (Exception)
        {
            return new(false, null);
        }
    }

    /// <summary>The stepped thing, or null with <paramref name="said"/> that it's already reached from where the player
    /// stands now. An unreadable pose leaves the test to the beacon's first poll.</summary>
    private BeaconTarget? Unreached(BeaconTarget stepped, out string? said)
    {
        said = null;
        if (field.ReadPose() is { } pose)
        {
            var (distance, _, inReach) = Nearby.Measure(pose, stepped.Unit, stepped.DoorReachValue);
            if (Beacon.Arrived(distance, inReach))
            {
                said = AlreadyNextTo(stepped.Unit);
                return null;
            }
        }
        return stepped;
    }

    /// <summary>The nearest thing on a fresh list that isn't already reached, or null with <paramref name="said"/> why
    /// there's none.</summary>
    private BeaconTarget? NearestUnreached(out string? said)
    {
        said = null;
        if (list.ReadNamed() is not { } view)
        {
            said = "Can't read the field";
            return null;
        }
        var things = list.Things(view, list.Category);
        if (things.Count == 0)
        {
            said = "Nothing nearby";
            return null;
        }
        if (things.FirstOrDefault(thing => !Beacon.Arrived(thing)) is not { } unreached)
        {
            said = AlreadyNextTo(things[0].Unit);
            return null;
        }
        return new BeaconTarget(unreached.Unit, view.DoorReachValue);
    }

    private static string AlreadyNextTo(FieldUnit unit) => $"Already next to {unit.Name ?? Nearby.KindWord(unit.Says)}";
}
