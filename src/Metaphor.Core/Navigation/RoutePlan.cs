using System.Numerics;

namespace Metaphor.Core.Navigation;

/// <summary>What came of planning a route.</summary>
public enum RouteOutcome
{
    /// <summary>A path joins the two; <see cref="RoutePlan.Corners"/> holds it.</summary>
    Found,

    /// <summary>The map's navmesh is still being read; asking again shortly may find it.</summary>
    Loading,

    /// <summary>No navmesh for the map: its id unread, no file for it, or the file unreadable.</summary>
    NoNavMesh,

    /// <summary>The player or the target isn't on, or near, a walkable cell of the map's navmesh.</summary>
    OffMesh,

    /// <summary>Both are on the navmesh, but no path joins them within the search's bound.</summary>
    NoPath,
}

/// <summary>A planned route (#690).</summary>
/// <param name="Outcome">What came of it.</param>
/// <param name="Corners">On <see cref="RouteOutcome.Found"/>, the points to walk to in turn, the last the target's own
/// position. On <see cref="RouteOutcome.NoPath"/>, the way over the player's own area to its cell nearest the target
/// (<see cref="NavGaps.Lead"/>), then the target, or empty with nowhere nearer to lead; otherwise empty.</param>
/// <param name="Detail">What was read, as numbers and file names, for the development log.</param>
/// <param name="Edge">For a target past the walkable cells' edge, the centre of the cell the route was planned to
/// (<see cref="NavGaps.EdgeGoal"/>), or on <see cref="RouteOutcome.NoPath"/> where the lead ends: as near as the cells
/// go. Null otherwise.</param>
public sealed record RoutePlan(RouteOutcome Outcome, IReadOnlyList<Vector3> Corners, string Detail, Vector3? Edge = null)
{
    /// <summary>The action crossings on the way (#2054), in order; none on most routes.</summary>
    public IReadOnlyList<RouteCrossing> Crossings { get; init; } = [];

    /// <summary>A plan that found no route.</summary>
    public static RoutePlan Failed(RouteOutcome outcome, string detail) => new(outcome, [], detail);
}

/// <summary>Plans walking routes on the player's map. Called off the game's thread.</summary>
public interface IRoutePlanner
{
    /// <summary>The route on map <paramref name="mapId"/> from <paramref name="start"/> to <paramref name="target"/>, in the
    /// game's units (<c>X</c> and <c>Z</c> across the ground, <c>Y</c> up). The target is the caller's choice (the
    /// objective, a door, or later the story order's next step, #1619); a planner only finds the way to it.</summary>
    RoutePlan Plan(int? mapId, Vector3 start, Vector3 target);

    /// <summary>As <see cref="Plan(int?, Vector3, Vector3)"/>, going around <paramref name="avoid"/> (#1755: a spot the
    /// player is stuck at, an object the map's files miss). A planner that can't avoid a spot plans as before.</summary>
    RoutePlan Plan(int? mapId, Vector3 start, Vector3 target, Vector3? avoid) => Plan(mapId, start, target);

    /// <summary>As <see cref="Plan(int?, Vector3, Vector3, Vector3?)"/>; with <paramref name="floorKnown"/> the target's
    /// height is its floor's, so ground above or below it is no way there (#2048): with none on its floor reached, the plan is
    /// <see cref="RouteOutcome.NoPath"/>. A planner that can't tell plans as before.</summary>
    RoutePlan Plan(int? mapId, Vector3 start, Vector3 target, Vector3? avoid, bool floorKnown) =>
        Plan(mapId, start, target, avoid);

    /// <summary>As <see cref="Plan(int?, Vector3, Vector3, Vector3?, bool)"/>; <paramref name="floor"/> is the target's floor
    /// when only that is known, not its ground's height (#2102): a target past the cells' edge is then led to on that
    /// floor when the crossings reach it. A planner that can't tell plans as before.</summary>
    RoutePlan Plan(int? mapId, Vector3 start, Vector3 target, Vector3? avoid, bool floorKnown, FloorSpan? floor) =>
        Plan(mapId, start, target, avoid, floorKnown);

    /// <summary>Whether, on map <paramref name="mapId"/>, a straight walk from <paramref name="start"/> to
    /// <paramref name="goal"/> over the cells this planner plans on crosses no wall, drop or climb (#2457,
    /// <see cref="StraightWalks"/>). Called on the game's thread, so it never waits. A planner that can't tell says
    /// false, and a route is followed corner by corner as before.</summary>
    bool Straight(int? mapId, Vector3 start, Vector3 goal) => false;

    /// <summary>Whether <see cref="Straight"/> can say yes now: the beep's straight aim is on (#2457). While it isn't, the
    /// beacon's route is followed with no straight walks at all, as before them.</summary>
    bool StraightAim => false;

    /// <summary>What <paramref name="at"/> on map <paramref name="mapId"/> stands on, by the cells this planner plans on
    /// (#2498, <see cref="LeftOutGround"/>). Called on the game's thread, so it never waits. A planner that can't tell says
    /// <see cref="Footing.Unknown"/>, and a route left is planned again at once, as before.</summary>
    Footing Under(int? mapId, Vector3 at) => Footing.Unknown;
}
