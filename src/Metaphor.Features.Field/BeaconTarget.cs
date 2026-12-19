using Metaphor.Core.Cues;
using Metaphor.Core.Navigation;

namespace Metaphor.Features.Field;

/// <summary>What the beacon guides to: a unit as the nearby list read it, and the door reach value read with it.</summary>
/// <param name="Unit">The target, at the position it had when picked.</param>
/// <param name="DoorReachValue">As <see cref="FieldView.DoorReachValue"/>, for the target's reach test.</param>
/// <param name="Height">The floor the target is on, when known (#1777): arriving then needs the player within
/// <see cref="WaypointRoute.ReachHeight"/> of it; null, the unit's own height isn't trusted and the ground distance
/// alone decides.</param>
/// <param name="Then">For an intermediate point of a waypoint route (#1796): given the player's pose on arrival, the
/// next target, or null when there is none. Arriving at such a target is a silent step (<see cref="Cue.Mark"/>, no
/// "Reached") and the beacon carries on to what <paramref name="Then"/> returns; null on a target that ends the
/// guidance.</param>
/// <param name="OnGround">Whether the target's height is walkable ground's, so that ground above or below it is no way
/// there (#2048): a route to it stays on its floor.</param>
/// <param name="Floor">The target's floor, when that is known and its ground's height isn't (#2102).</param>
/// <param name="Room">For a target that serves one room of the map (#2109), what to do as the player leaves it.</param>
/// <param name="Arrival">For a way on that the player must use, such as a lift (#2224), what is said on reaching it
/// instead of <see cref="ObjectiveGuide.AtExitText"/>; null for that.</param>
public sealed record BeaconTarget(
    FieldUnit Unit, int? DoorReachValue, float? Height = null, Func<FieldPose, BeaconTarget?>? Then = null,
    bool OnGround = false, FloorSpan? Floor = null, RoomTarget? Room = null, string? Arrival = null);
