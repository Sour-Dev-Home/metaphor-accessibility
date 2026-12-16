namespace Metaphor.Features.Field;

/// <summary>The part of a map a waypoint serves (#2109), a box over the ground: the waypoint is open only while the player
/// stands in it. For rooms of one map that no ground joins, such as the inn's bar and its bedrooms, which the game moves
/// the player between; how near the player is to a point says nothing there.</summary>
public sealed record WaypointRoom(float MinX, float MinZ, float MaxX, float MaxZ)
{
    /// <summary>Whether the player at <paramref name="pose"/> is in the room, its edges included.</summary>
    public bool Holds(FieldPose pose) => pose.X >= MinX && pose.X <= MaxX && pose.Z >= MinZ && pose.Z <= MaxZ;
}

/// <summary>What the beacon does with a target that serves one room (#2109).</summary>
/// <param name="Elsewhere">Given the player's pose, the target of the room they are in now, or null while that is still
/// this target's room or there is none.</param>
/// <param name="WayOn">Whether the target is only the way to the next room: the player walks on through it, so being
/// near it is no arrival.</param>
public sealed record RoomTarget(Func<FieldPose, BeaconTarget?> Elsewhere, bool WayOn);
