using System.Numerics;
using Metaphor.Core.Navigation;

namespace Metaphor.Features.Field;

/// <summary>Auto-walk's stall test (#1755, by ear 2026-12-08: it pushed into an object, the beacon's route asked again
/// and found the same way): the player standing still while it walks, for <see cref="RouteFollower.StuckMilliseconds"/>
/// with less than <see cref="RouteFollower.ProgressDistance"/> moved, the route follower's own stuck test. The first
/// stall names the spot <see cref="AutoWalk.AvoidAheadUnits"/> ahead to plan the route around; the second, still stuck,
/// says it is stuck. Not thread-safe: <see cref="AutoWalk"/> calls it under its gate.</summary>
internal sealed class WalkStall(IFieldReads field, Func<long> clock)
{
    private Vector2? anchor;
    private long anchorAt;
    private bool replanned;

    /// <summary>Starts the count again: at a start, and while the beep has no bearing yet, since standing still then
    /// is no stall.</summary>
    public void Restart() => anchor = null;

    /// <summary>One check while it walks toward <paramref name="bearing"/> (the beep's, left positive from the screen's
    /// facing): whether it is stuck for good, and the spot to plan the route around at the first stall.</summary>
    public (bool Stuck, Vector3? Around) Check(double bearing)
    {
        if (field.ReadPose() is not { } pose)
        {
            return (false, null);
        }
        var here = new Vector2(pose.X, pose.Z);
        var now = clock();
        if (anchor is not { } at || Vector2.Distance(at, here) >= RouteFollower.ProgressDistance)
        {
            (anchor, anchorAt, replanned) = (here, now, false);
            return (false, null);
        }
        if (now - anchorAt < RouteFollower.StuckMilliseconds)
        {
            return (false, null);
        }
        anchorAt = now;
        if (replanned)
        {
            return (true, null);
        }
        replanned = true;
        var heading = CameraFrame.Ahead(pose) + bearing;
        return (false, new Vector3(
            pose.X + (float)(Math.Sin(heading) * AutoWalk.AvoidAheadUnits), pose.Y,
            pose.Z + (float)(Math.Cos(heading) * AutoWalk.AvoidAheadUnits)));
    }
}
