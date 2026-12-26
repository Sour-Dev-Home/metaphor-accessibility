using System.Globalization;
using System.Numerics;
using Metaphor.Core.Navigation;

namespace Metaphor.Features.Field;

/// <summary>The <see cref="Beacon"/>'s route (#690): asks <paramref name="routes"/> for a plan, run by
/// <paramref name="run"/> off the game's thread, follows it with a <see cref="RouteFollower"/>, and gives the corner to
/// aim at, or null to aim straight at the target: the farthest corner a straight walk from the player reaches where
/// the planner tells (<see cref="IRoutePlanner.Straight"/>, #2457). Logs each plan's outcome to <paramref name="log"/>.
/// Not thread-safe: the beacon calls it under its lock.</summary>
internal sealed class BeaconRoute(
    IRoutePlanner? routes, Func<Func<RoutePlan>, Task<RoutePlan>> run, IFieldReads field, Action<string>? log)
{
    private readonly RouteFollower follower = new();
    private int? straightMap;
    private Func<Vector3, Vector3, bool>? walksStraight;
    private Func<Vector3, Footing>? standsOn;
    private Task<RoutePlan>? pending;
    private Vector3 pendingFrom;
    private bool saidStraight;
    private Vector3? edge;
    private bool partWay;
    private Vector3? saidEdge;
    private RouteStep here;
    private Vector3? saidCrossing;
    private Vector3 landing;

    /// <summary>The route's corners still to walk (<see cref="RouteFollower.Ahead"/>).</summary>
    public IReadOnlyList<Vector3> Ahead => follower.Ahead;

    /// <summary>Forgets the route, a plan being made and whether no route or the edge was said, for a new start.
    /// </summary>
    public void Reset()
    {
        follower.Reset();
        pending = null;
        saidStraight = false;
        edge = null;
        partWay = false;
        saidEdge = null;
        here = default;
        saidCrossing = null;
    }

    /// <summary>Whether the route goes over an action crossing still ahead (#2054): the target is on the other side of a
    /// break in the floor, so being near it isn't arriving.</summary>
    public bool CrossingAhead => follower.CrossingAhead;

    /// <summary>Whether the player, as last followed, stands in an action crossing's spot.</summary>
    public bool AtCrossingSpot => here.Crossing is not null;

    /// <summary>What using the spot the player stands in does (<see cref="AtCrossingSpot"/>).</summary>
    public CrossingKind SpotKind => here.Kind;

    /// <summary>Whether <paramref name="pose"/> is over the crossing whose spot the player last stood in: nearer its
    /// landing than the spot.</summary>
    public bool Over(FieldPose pose)
    {
        var at = new Vector3(pose.X, pose.Y, pose.Z);
        return here.Crossing is { } spot && Vector3.Distance(at, landing) < Vector3.Distance(at, spot);
    }

    /// <summary>Plans anew from <paramref name="pose"/> to the same <paramref name="target"/> after an interruption
    /// (#2073), in place of a plan still being made; the route before is followed until then, and what was said of it
    /// isn't said again. Does nothing without a planner.</summary>
    public void Again(BeaconTarget target, FieldPose pose)
    {
        if (routes is not null)
        {
            Ask(routes, field.MapId(), new Vector3(pose.X, pose.Y, pose.Z), target);
            log?.Invoke("beacon route asked: again");
        }
    }

    /// <summary>Whether the player at <paramref name="pose"/> stands in an action crossing's spot and faces its landing
    /// closely enough (<see cref="FacingLimit"/>) that only using it is left: nothing to walk to. Never at a jump the game
    /// starts by itself (<see cref="CrossingKind.AutoJump"/>, #2387) or a volume that moves the player when walked into
    /// (<see cref="CrossingKind.Move"/>, #2438): there the beep goes on toward the landing.</summary>
    public bool WaitsAtCrossing(FieldPose pose) =>
        here is { Crossing: not null, Aim: { } land } && here.Kind is not (CrossingKind.AutoJump or CrossingKind.Move) &&
        Math.Abs(CameraFrame.Normalised(Math.Atan2(land.X - pose.X, land.Z - pose.Z) - pose.Heading)) <= FacingLimit;

    /// <summary>The widest angle from the landing that counts as facing it: inside the game's own 90°, at pi/2
    /// (docs/findings/field-action-spots-join-areas-static.md), so a turn a little short still gets the prompt.</summary>
    public const double FacingLimit = Math.PI / 4;

    /// <summary>How far across the ground from a crossing's spot the player has left it: outside every spot of chapter 1
    /// (up to 540 across, data/fields/maps/) and short of a dash jump's far side.</summary>
    public const double CrossingLeft = 400;

    /// <summary>True once on coming to an action crossing's spot: what to do there is said then. True again after the
    /// player has been to another, or <see cref="CrossingLeft"/> away from it, as over the break.</summary>
    public bool AtCrossing(FieldPose pose)
    {
        if (here.Crossing is { } at)
        {
            if (saidCrossing == at)
            {
                return false;
            }
            saidCrossing = at;
            return true;
        }
        if (saidCrossing is { } said && Vector2.Distance(new(pose.X, pose.Z), new(said.X, said.Z)) > CrossingLeft)
        {
            saidCrossing = null;
        }
        return false;
    }

    /// <summary>True once per start, when the route's target is past the walkable cells' edge
    /// (<see cref="RoutePlan.Edge"/>) and <paramref name="pose"/> has come within <see cref="Beacon.ArrivalDistance"/>
    /// of the edge's cell (#1871 row 9: at the inn's door, its marker inside, the beep went on into the wall and
    /// nothing said the walk was as near as it goes). On a lead part of the way it is true again at another edge more
    /// than that distance from the last: past a break in the cells the next area has its own (#2021: map 143 has
    /// two).</summary>
    public bool AtEdge(FieldPose pose)
    {
        if (CrossingAhead || edge is not { } at || !Near(new(pose.X, pose.Y, pose.Z), at) ||
            (saidEdge is { } said && (!partWay || Near(said, at))))
        {
            return false;
        }
        saidEdge = at;
        return true;
    }

    private static bool Near(Vector3 a, Vector3 b) =>
        Vector2.Distance(new(a.X, a.Z), new(b.X, b.Z)) <= Beacon.ArrivalDistance;

    /// <summary>The next corner of the route to guide toward from <paramref name="pose"/>, or null to guide straight
    /// at <paramref name="target"/>: takes a finished plan, follows the route, and asks for a new one when the follower
    /// wants it. Sets <paramref name="noRoute"/> to what to say when a plan has found no route, the first time since the
    /// start: <see cref="Beacon.PartWayText"/> when it leads part of the way (#2021), else
    /// <see cref="Beacon.NoPathText"/>.</summary>
    public Vector3? Aim(BeaconTarget target, FieldPose pose, long now, ref string? noRoute)
    {
        if (routes is null)
        {
            return null;
        }
        var player = new Vector3(pose.X, pose.Y, pose.Z);
        noRoute = TakePlan(now) ?? noRoute;
        var walks = Straight();
        // Made once, as Straight's test, not on each poll.
        standsOn ??= at => routes.Under(field.MapId(), at);
        var step = follower.Step(player, now, walks, standsOn);
        if (step.Replan is { } why && pending is null)
        {
            Ask(routes, field.MapId(), player, target);
            log?.Invoke($"beacon route asked: {why}");
            // A plan that finished at once (or a planner run inline) is followed from this poll.
            noRoute = TakePlan(now) ?? noRoute;
            if (pending is null)
            {
                step = follower.Step(player, now, walks, standsOn);
            }
        }
        here = step;
        if (step is { Crossing: { } spot, Aim: { } aim })
        {
            // The aim there is the way from the spot to its landing, taken from the player (RouteFollower.Step).
            landing = spot + aim - player;
        }
        return step.Aim;
    }

    /// <summary>Plans anew from <paramref name="pose"/> to <paramref name="target"/> going around <paramref name="spot"/>
    /// (#1755: the player stands against something the map's files miss), in place of a plan still being made. Does
    /// nothing without a planner.</summary>
    public void Avoid(BeaconTarget target, FieldPose pose, Vector3 spot)
    {
        if (routes is null)
        {
            return;
        }
        Ask(routes, field.MapId(), new Vector3(pose.X, pose.Y, pose.Z), target, spot);
        log?.Invoke(string.Create(CultureInfo.InvariantCulture,
            $"beacon route asked: avoiding ({spot.X:0.#},{spot.Z:0.#})"));
    }

    // The planner's straight-walk test on the map now, or none while straight aim is off; made once, so a poll
    // allocates nothing.
    private Func<Vector3, Vector3, bool>? Straight()
    {
        if (routes is not { StraightAim: true } planner)
        {
            return null;
        }
        straightMap = field.MapId();
        return walksStraight ??= (from, to) => planner.Straight(straightMap, from, to);
    }

    // Starts planning; its own method so the closure is allocated only when a route is asked for.
    private void Ask(IRoutePlanner planner, int? mapId, Vector3 player, BeaconTarget target, Vector3? avoid = null)
    {
        pendingFrom = player;
        var to = new Vector3(target.Unit.X, target.Unit.Y, target.Unit.Z);
        pending = run(() => planner.Plan(mapId, player, to, avoid, target.OnGround, target.Floor));
    }

    // Hands a finished plan to the follower; what to say when it is the first since the start to find no route.
    private string? TakePlan(long now)
    {
        if (pending is not { IsCompleted: true } done)
        {
            return null;
        }
        pending = null;
        var plan = done.IsCompletedSuccessfully
            ? done.Result
            : RoutePlan.Failed(RouteOutcome.NoNavMesh, $"plan failed: {done.Exception?.InnerException?.GetType().Name}");
        follower.Accept(plan, pendingFrom, now);
        edge = plan.Edge;
        partWay = plan.Outcome == RouteOutcome.NoPath;
        log?.Invoke(string.Create(CultureInfo.InvariantCulture,
            $"beacon route {plan.Outcome} corners={plan.Corners.Count} {plan.Detail}"));
        if (plan.Outcome is RouteOutcome.Found or RouteOutcome.Loading || saidStraight)
        {
            return null;
        }
        saidStraight = true;
        return plan.Corners.Count > 0 ? Beacon.PartWayText : Beacon.NoPathText;
    }
}
