using System.Globalization;
using System.Numerics;
using Metaphor.Core.Navigation;

namespace Metaphor.Features.Field;

/// <summary>The <see cref="Beacon"/>'s route (#690): asks <paramref name="routes"/> for a plan, run by
/// <paramref name="run"/> off the game's thread, follows it with a <see cref="RouteFollower"/>, and gives the corner to
/// aim at, or null to aim straight at the target. Logs each plan's outcome to <paramref name="log"/>. Not thread-safe:
/// the beacon calls it under its lock.</summary>
internal sealed class BeaconRoute(
    IRoutePlanner? routes, Func<Func<RoutePlan>, Task<RoutePlan>> run, IFieldReads field, Action<string>? log)
{
    private readonly RouteFollower follower = new();
    private Task<RoutePlan>? pending;
    private Vector3 pendingFrom;
    private bool saidStraight;
    private Vector3? edge;
    private bool saidEdge;

    /// <summary>Forgets the route, a plan being made and whether no route or the edge was said, for a new start.
    /// </summary>
    public void Reset()
    {
        follower.Reset();
        pending = null;
        saidStraight = false;
        edge = null;
        saidEdge = false;
    }

    /// <summary>True once per start, when the route's target is past the walkable cells' edge
    /// (<see cref="RoutePlan.Edge"/>) and <paramref name="pose"/> has come within <see cref="Beacon.ArrivalDistance"/>
    /// of the edge's cell (#1871 row 9: at the inn's door, its marker inside, the beep went on into the wall and
    /// nothing said the walk was as near as it goes).</summary>
    public bool AtEdge(FieldPose pose)
    {
        if (saidEdge || edge is not { } at ||
            Vector2.Distance(new(pose.X, pose.Z), new(at.X, at.Z)) > Beacon.ArrivalDistance)
        {
            return false;
        }
        saidEdge = true;
        return true;
    }

    /// <summary>The next corner of the route to guide toward from <paramref name="pose"/>, or null to guide straight
    /// at <paramref name="unit"/>: takes a finished plan, follows the route, and asks for a new one when the follower
    /// wants it. Sets <paramref name="straight"/> when a plan has found no route, the first time since the start.
    /// </summary>
    public Vector3? Aim(FieldUnit unit, FieldPose pose, long now, ref bool straight)
    {
        if (routes is null)
        {
            return null;
        }
        var player = new Vector3(pose.X, pose.Y, pose.Z);
        straight |= TakePlan(now);
        var step = follower.Step(player, now);
        if (step.Replan is { } why && pending is null)
        {
            Ask(routes, field.MapId(), player, new Vector3(unit.X, unit.Y, unit.Z));
            log?.Invoke($"beacon route asked: {why}");
            // A plan that finished at once (or a planner run inline) is followed from this poll.
            straight |= TakePlan(now);
            if (pending is null)
            {
                step = follower.Step(player, now);
            }
        }
        return step.Aim;
    }

    /// <summary>Plans anew from <paramref name="pose"/> to <paramref name="unit"/> going around <paramref name="spot"/>
    /// (#1755: the player stands against something the map's files miss), in place of a plan still being made. Does
    /// nothing without a planner.</summary>
    public void Avoid(FieldUnit unit, FieldPose pose, Vector3 spot)
    {
        if (routes is null)
        {
            return;
        }
        Ask(routes, field.MapId(), new Vector3(pose.X, pose.Y, pose.Z), new Vector3(unit.X, unit.Y, unit.Z), spot);
        log?.Invoke(string.Create(CultureInfo.InvariantCulture,
            $"beacon route asked: avoiding ({spot.X:0.#},{spot.Z:0.#})"));
    }

    // Starts planning; its own method so the closure is allocated only when a route is asked for.
    private void Ask(IRoutePlanner planner, int? mapId, Vector3 player, Vector3 to, Vector3? avoid = null)
    {
        pendingFrom = player;
        pending = run(() => planner.Plan(mapId, player, to, avoid));
    }

    // Hands a finished plan to the follower; true when it is the first since the start to find no route.
    private bool TakePlan(long now)
    {
        if (pending is not { IsCompleted: true } done)
        {
            return false;
        }
        pending = null;
        var plan = done.IsCompletedSuccessfully
            ? done.Result
            : RoutePlan.Failed(RouteOutcome.NoNavMesh, $"plan failed: {done.Exception?.InnerException?.GetType().Name}");
        follower.Accept(plan, pendingFrom, now);
        edge = plan.Outcome == RouteOutcome.Found ? plan.Edge : null;
        log?.Invoke(string.Create(CultureInfo.InvariantCulture,
            $"beacon route {plan.Outcome} corners={plan.Corners.Count} {plan.Detail}"));
        if (plan.Outcome is RouteOutcome.Found or RouteOutcome.Loading || saidStraight)
        {
            return false;
        }
        saidStraight = true;
        return true;
    }
}
