using System.Globalization;
using System.Numerics;
using Metaphor.Core.Navigation;

namespace Metaphor.Features.Field;

/// <summary>One step of <see cref="RouteSteer"/>.</summary>
/// <param name="Following">Whether it steers by the route; false hands back to the beep's bearing (no route, or the beep
/// aims somewhere else, such as over an action crossing).</param>
/// <param name="Bearing">The way to push the stick, from the screen's facing, left positive; meaningful only while
/// <paramref name="Following"/>.</param>
/// <param name="Stuck">True once it has tried <see cref="RouteSteer.MaxRecoveries"/> times and still makes no progress.
/// </param>
/// <param name="Avoid">A spot to plan the route around, at the end of a recovery, or null.</param>
/// <param name="Note">A line for the report log, or null.</param>
public readonly record struct SteerStep(
    bool Following, double Bearing = 0, bool Stuck = false, Vector3? Avoid = null, string? Note = null);

/// <summary>Auto-walk along the guidance route (#2143): steers toward a point <see cref="LookAhead"/> along the route's
/// corners from the player, so it turns at each corner rather than cutting from where the beep moved on
/// (<see cref="RouteFollower.AdvanceRadius"/> before it), and recovers when it makes no progress: it backs off, side-steps,
/// then asks for the route to be planned around the spot ahead; after <see cref="MaxRecoveries"/> tries it is stuck.
/// The walk cells have no hole at many of the mine's placed props (docs/findings/mine-props-not-in-walk-cells-static.md),
/// so if those are what the player bumps [NEEDS VERIFICATION], no plan alone gets round them. The distances and times are ours, to tune by ear [NEEDS VERIFICATION by ear].
/// Not thread-safe: <see cref="AutoWalk"/> calls it under its gate.</summary>
public sealed class RouteSteer
{
    /// <summary>How far along the route ahead the point steered at is: short, so a turn stays near its corner.</summary>
    public const double LookAhead = 60;

    /// <summary>How near a corner counts as reached.</summary>
    public const double CornerReached = 40;

    /// <summary>The widest angle between the beep's bearing and the route's next corner at which it still steers by the
    /// route; wider, the beep aims elsewhere (over a crossing, past a lead's end) and it steers by the beep.</summary>
    public const double AgreeLimit = Math.PI / 6;

    /// <summary>How long without <see cref="RouteFollower.ProgressDistance"/> of progress along the route counts as
    /// stuck: shorter than the beep's own 3 s re-plan, so it recovers first.</summary>
    public const long StuckMilliseconds = 1500;

    /// <summary>How long it pushes back, away from where it was going.</summary>
    public const long BackOffMilliseconds = 400;

    /// <summary>How long it pushes sideways after backing off.</summary>
    public const long SideStepMilliseconds = 600;

    /// <summary>How many recoveries it tries before it is stuck for good.</summary>
    public const int MaxRecoveries = 3;

    /// <summary>How much progress along the route after a recovery forgets the tries before.</summary>
    public const double ClearedDistance = 200;

    /// <summary>How long the beep must point away from the route before it steers by the beep: its bearing is from its
    /// last poll, so near a corner or while the camera turns it may differ for a moment.</summary>
    public const long DisagreeMilliseconds = 500;

    // How much longer the route may get at once before it counts as a new plan, not lost progress.
    private const double NewPlanGrowth = 100;

    private enum Phase
    {
        Walk,
        BackOff,
        SideStep,
    }

    private IReadOnlyList<Vector3> last = [];
    private Vector3? passing;
    private double best = double.PositiveInfinity;
    private long bestAt;
    private double clearedFrom = double.PositiveInfinity;
    private int tries;
    private Phase phase;
    private long phaseUntil;
    private double stuckHeading;
    private Vector3 stuckSpot;
    private long? disagreeSince;
    private Vector2 approach;
    private Vector2? approachTo;

    /// <summary>Forgets the route and any recovery: at a start, and while it isn't steering by the route.</summary>
    public void Restart()
    {
        last = [];
        passing = null;
        best = double.PositiveInfinity;
        clearedFrom = double.PositiveInfinity;
        tries = 0;
        phase = Phase.Walk;
        disagreeSince = null;
        approachTo = null;
    }

    /// <summary>One step for the player at <paramref name="pose"/>, the route's <paramref name="corners"/> still to walk
    /// (the next first, as <see cref="Beacon.RouteAhead"/>), and the beep's <paramref name="beep"/> bearing.</summary>
    public SteerStep Step(FieldPose pose, IReadOnlyList<Vector3> corners, double beep, long now)
    {
        ArgumentNullException.ThrowIfNull(corners);
        var at = new Vector2(pose.X, pose.Z);
        if (corners.Count == 0)
        {
            Restart();
            return new(false);
        }
        if (phase != Phase.Walk)
        {
            // A recovery runs to its end whatever the beep says meanwhile.
            Track(corners, at);
            return Recover(pose, now);
        }
        if (Math.Abs(CameraFrame.Normalised(CameraFrame.Bearing(pose, corners[0].X, corners[0].Z) - beep)) > AgreeLimit)
        {
            disagreeSince ??= now;
            if (now - disagreeSince >= DisagreeMilliseconds)
            {
                Restart();
            }
            return new(false);
        }
        disagreeSince = null;
        Track(corners, at);
        var way = Way(at, corners);
        var remaining = Remaining(at, way);
        if (way.Count == 1 && remaining <= CornerReached)
        {
            // At the route's end with the target not reached: the beep, and the stall test, take it from here.
            return new(false);
        }
        if (remaining > best + NewPlanGrowth || double.IsPositiveInfinity(best))
        {
            (best, bestAt) = (remaining, now);
        }
        else if (remaining < best - RouteFollower.ProgressDistance)
        {
            (best, bestAt) = (remaining, now);
        }
        if (clearedFrom - remaining >= ClearedDistance)
        {
            (tries, clearedFrom) = (0, double.PositiveInfinity);
        }
        var heading = Heading(at, Carrot(at, way));
        if (now - bestAt < StuckMilliseconds)
        {
            return new(true, Relative(pose, heading));
        }
        if (++tries > MaxRecoveries)
        {
            return new(true, Relative(pose, heading), Stuck: true, Note: string.Create(CultureInfo.InvariantCulture,
                $"auto-walk stuck at {Place(at)} after {MaxRecoveries} tries"));
        }
        // Stuck: back off, step aside (left, then right, in turn), then plan around the spot ahead.
        (phase, phaseUntil, stuckHeading, clearedFrom) = (Phase.BackOff, now + BackOffMilliseconds, heading, remaining);
        stuckSpot = new Vector3(
            pose.X + (float)(Math.Sin(heading) * AutoWalk.AvoidAheadUnits), pose.Y,
            pose.Z + (float)(Math.Cos(heading) * AutoWalk.AvoidAheadUnits));
        var side = tries % 2 == 1 ? "left" : "right";
        return new(true, Relative(pose, heading + Math.PI), Note: string.Create(CultureInfo.InvariantCulture,
            $"auto-walk stuck at {Place(at)}: backing off, side-stepping {side}, try {tries} of {MaxRecoveries}"));
    }

    // A recovery step: back off, then side-step, then plan around the spot.
    private SteerStep Recover(FieldPose pose, long now)
    {
        if (phase == Phase.BackOff && now >= phaseUntil)
        {
            (phase, phaseUntil) = (Phase.SideStep, now + SideStepMilliseconds);
        }
        if (phase == Phase.SideStep && now >= phaseUntil)
        {
            phase = Phase.Walk;
            (best, bestAt) = (double.PositiveInfinity, now);
            return new(true, Relative(pose, stuckHeading), Avoid: stuckSpot,
                Note: "auto-walk planning around " + Place(new(stuckSpot.X, stuckSpot.Z)));
        }
        // Headings are left positive (CameraFrame.Bearing): a left side-step adds a quarter turn.
        var aside = tries % 2 == 1 ? Math.PI / 2 : -Math.PI / 2;
        return new(true, Relative(pose, phase == Phase.BackOff ? stuckHeading + Math.PI : stuckHeading + aside));
    }

    // Keeps the corner the beep moved on from (it moves on RouteFollower.AdvanceRadius early) until it is reached or
    // passed, so the walk turns there; a new plan forgets it.
    private void Track(IReadOnlyList<Vector3> corners, Vector2 at)
    {
        if (last.Count > 0 && !Same(last[0], corners[0]))
        {
            // Moved on one corner or several at once: the corner just before the new first is the one to turn at.
            var moved = -1;
            for (var i = 1; i < last.Count && moved < 0; i++)
            {
                moved = Same(last[i], corners[0]) ? i : -1;
            }
            passing = moved > 0 ? last[moved - 1] : null;
        }
        last = corners;
    }

    // The corners to walk, from the one being passed, without those already reached or passed.
    private List<Vector2> Way(Vector2 at, IReadOnlyList<Vector3> corners)
    {
        var way = new List<Vector2>(corners.Count + 1);
        if (passing is { } corner)
        {
            way.Add(Flat(corner));
        }
        way.AddRange(corners.Select(Flat));
        if (approachTo != way[0])
        {
            (approach, approachTo) = (at, way[0]);
        }
        while (way.Count > 1 && Passed(at, approach, way[0], way[1]))
        {
            if (passing is { } kept && Same(Flat(kept), way[0]))
            {
                passing = null;
            }
            (approach, approachTo) = (way[0], way[1]);
            way.RemoveAt(0);
        }
        return way;
    }

    // Reached; or near it, past it on the way in from where it was approached and on the side of the leg after it:
    // walked by. Both sides count, so on a hairpin a player still coming in isn't sent across to the next leg.
    private static bool Passed(Vector2 at, Vector2 from, Vector2 corner, Vector2 next) =>
        Vector2.Distance(at, corner) <= CornerReached ||
        (Vector2.Distance(at, corner) <= RouteFollower.AdvanceRadius && Vector2.Dot(at - corner, next - corner) > 0 &&
            Vector2.Dot(at - corner, corner - from) > 0);

    private static bool Same(Vector2 a, Vector2 b) => Vector2.DistanceSquared(a, b) < 1;

    private static double Remaining(Vector2 at, List<Vector2> way)
    {
        double length = Vector2.Distance(at, way[0]);
        for (var i = 1; i < way.Count; i++)
        {
            length += Vector2.Distance(way[i - 1], way[i]);
        }
        return length;
    }

    // The point LookAhead along the way from the player, or its end.
    private static Vector2 Carrot(Vector2 at, List<Vector2> way)
    {
        var left = LookAhead;
        var from = at;
        foreach (var corner in way)
        {
            var leg = Vector2.Distance(from, corner);
            if (leg >= left)
            {
                return from + ((corner - from) * (float)(left / leg));
            }
            left -= leg;
            from = corner;
        }
        return way[^1];
    }

    private static double Heading(Vector2 from, Vector2 to) => Math.Atan2(to.X - from.X, to.Y - from.Y);

    private static double Relative(FieldPose pose, double heading) =>
        CameraFrame.Normalised(heading - CameraFrame.Ahead(pose));

    private static bool Same(Vector3 a, Vector3 b) => Vector3.DistanceSquared(a, b) < 1;

    private static Vector2 Flat(Vector3 v) => new(v.X, v.Z);

    private static string Place(Vector2 at) => string.Create(CultureInfo.InvariantCulture, $"({at.X:0}, {at.Y:0})");
}
