namespace Metaphor.Features.Field;

/// <summary>Leads along a route (#1582): the open waypoints of one row on one field, in <c>waypoints.json</c>'s order.
/// The next point is the one after the last the player reached, not the nearest, so a climb over several floors leads
/// stair by stair. Reaching a later point skips the ones before it, and walking back onto an earlier one leads on from
/// there. The progress is kept for one route at a time, moves only when asked (a point walked past between asks isn't
/// counted, and a reload doesn't take it back), and starts over when another route is asked for. Safe to call
/// from several threads.</summary>
public sealed class WaypointRoute
{
    /// <summary>How near across the ground a point counts as reached, in world units: twice
    /// <see cref="Beacon.ArrivalDistance"/>, as a route point is a spot the player walks past
    /// [NEEDS VERIFICATION: by ear].</summary>
    public const double ReachDistance = 2 * Beacon.ArrivalDistance;

    /// <summary>How far above or below a point with a height the player may stand and still reach it: the route
    /// planner's 200 units when the navmesh gives no agent height (<c>Routes</c>), less than the fort's floors apart
    /// (375 units and more on game build 548ddc95, the 2026-12-08 waypoints) [NEEDS VERIFICATION: by ear].</summary>
    public const float ReachHeight = 200;

    private readonly Lock gate = new();
    private ObjectiveWaypoint? first;
    private int reached = -1;

    /// <summary>The point to lead to on <paramref name="route"/> for the player at <paramref name="pose"/>, or null on an
    /// empty route.</summary>
    public ObjectiveWaypoint? Next(IReadOnlyList<ObjectiveWaypoint> route, FieldPose pose)
    {
        ArgumentNullException.ThrowIfNull(route);
        if (route.Count == 0)
        {
            return null;
        }
        lock (gate)
        {
            if (!Equals(first, route[0]))
            {
                first = route[0];
                reached = -1;
            }
            for (var index = route.Count - 1; index >= 0; index--)
            {
                if (Reaches(pose, route[index]))
                {
                    reached = index;
                    break;
                }
            }
            return route[Math.Min(reached + 1, route.Count - 1)];
        }
    }

    /// <summary>Whether the player at <paramref name="pose"/> stands on the floor at height <paramref name="pointY"/>,
    /// when given: within <see cref="ReachHeight"/>, or on any floor without one.</summary>
    public static bool SameFloor(FieldPose pose, float? pointY) =>
        pointY is not { } y || Math.Abs(pose.Y - y) <= ReachHeight;

    private static bool Reaches(FieldPose pose, ObjectiveWaypoint point)
    {
        var dx = (double)pose.X - point.X;
        var dz = (double)pose.Z - point.Z;
        return SameFloor(pose, point.Y) && Math.Sqrt((dx * dx) + (dz * dz)) <= ReachDistance;
    }
}
