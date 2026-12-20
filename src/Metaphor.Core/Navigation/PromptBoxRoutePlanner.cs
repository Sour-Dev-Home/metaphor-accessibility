using System.Numerics;

namespace Metaphor.Core.Navigation;

/// <summary>Routes that aim at a target's prompt box (#2368) when <c>routes</c> can't reach the target's own spot (past
/// its wall, on a ledge): then the first of <c>cells</c> to reach the box plans to its nearest cell it can (so the
/// graphs that keep round props and off ledges come first, the file's cells last). A plan <c>routes</c> finds, a target
/// in none of <c>boxes</c>, and one only a spot to avoid cuts off, are left as they are. A target's box is taken to be
/// the one holding it whose middle is nearest, which may be another thing's [NEEDS VERIFICATION by ear].
///
/// The idea of aiming at a place to stand in the game's trigger for a thing, where its prompt comes up, is Unseen
/// Desire's (github.com/AquaRose7/unseen-desire, GPL-3.0, commit a849efc9baa7fd12f665f66d782ebe139b64c199,
/// <c>p5r.accessibility/Components/Navigation/FieldNavigator.cs</c> lines 1832-1839, <c>TriggerGoal</c>). Written
/// anew; no code copied.</summary>
public sealed class PromptBoxRoutePlanner(
    IRoutePlanner routes, IReadOnlyList<NavRoutePlanner> cells, Func<int, IReadOnlyList<PromptBox>> boxes) : IRoutePlanner
{
    /// <inheritdoc/>
    public RoutePlan Plan(int? mapId, Vector3 start, Vector3 target) =>
        Plan(mapId, start, target, null, floorKnown: false, floor: null);

    /// <inheritdoc/>
    public RoutePlan Plan(int? mapId, Vector3 start, Vector3 target, Vector3? avoid) =>
        Plan(mapId, start, target, avoid, floorKnown: false, floor: null);

    /// <inheritdoc/>
    public RoutePlan Plan(int? mapId, Vector3 start, Vector3 target, Vector3? avoid, bool floorKnown) =>
        Plan(mapId, start, target, avoid, floorKnown, floor: null);

    /// <inheritdoc/>
    public RoutePlan Plan(int? mapId, Vector3 start, Vector3 target, Vector3? avoid, bool floorKnown, FloorSpan? floor)
    {
        var plan = routes.Plan(mapId, start, target, avoid, floorKnown, floor);
        if (plan.Outcome is not (RouteOutcome.NoPath or RouteOutcome.OffMesh) || mapId is not { } id)
        {
            return plan;
        }
        // Of the boxes holding the target, the one whose middle is nearest is taken as its own.
        var own = boxes(id)
            .Where(box => box.Holds(target) && (!floorKnown || Math.Abs(target.Y - box.At.Y) <= box.Rise))
            .OrderBy(box => Vector3.DistanceSquared(box.At, target))
            .FirstOrDefault();
        // A target reached but for the spot to avoid (#1755) is not one past its wall.
        if (own is null ||
            (avoid is not null && routes.Plan(mapId, start, target, null, floorKnown, floor).Outcome == RouteOutcome.Found))
        {
            return plan;
        }
        return cells.Select(planner => planner.PlanIntoBox(id, start, target, avoid, own))
            .FirstOrDefault(into => into is not null) ?? plan;
    }
}
