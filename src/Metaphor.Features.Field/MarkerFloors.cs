using System.Numerics;
using Metaphor.Core.Navigation;

namespace Metaphor.Features.Field;

/// <summary>Where a marker leads the player (#2048).</summary>
/// <param name="X">World <c>x</c>.</param>
/// <param name="Y">The height of its floor, or null for the player's own: the marker's floor isn't known.</param>
/// <param name="Z">World <c>z</c>.</param>
/// <param name="NoPath">What to say instead of leading there, or null to lead.</param>
/// <param name="OnGround">Whether <paramref name="Y"/> is walkable ground's there, so no other floor is the way to it.</param>
/// <param name="Floor">The marker's floor, when there is no walkable ground at it to give a height (#2102).</param>
internal readonly record struct MarkerPlace(float X, float? Y, float Z, string? NoPath = null, bool OnGround = false, FloorSpan? Floor = null);

/// <summary>Which floor a marker is on (#2048). An icon point has no height of its own, but the number of the file it is
/// in (<see cref="MapIconPoint.Variant"/>) is the slot of its floor in the map's <c>MiniMap_SetData.bin</c> row, read
/// from the game's data on game build 548ddc95… (Steam build 18330018;
/// docs/findings/map-icon-point-variant-is-the-minimap-floor-static.md). That the game draws it only on that floor is
/// [NEEDS VERIFICATION]. A map with one floor, or whose floors have different frames
/// (<see cref="MiniMapFrames.FloorsDiffer"/>), keeps the player's height.</summary>
internal sealed class MarkerFloors(IMapToWorld toWorld, Func<int, int, WalkGraph?>? mesh)
{
    // How far above a map's top floor's height its ground is looked for, nearer first: most is within the first span.
    private static readonly float[] TopSpans = [1000, 4000, 100_000];

    /// <summary>Where <paramref name="marker"/>, at <paramref name="at"/> on the ground of map <paramref name="map"/>
    /// (field <paramref name="file"/>), leads the player at <paramref name="pose"/>. With walkable ground at it on its own
    /// floor, there at that ground's height. With ground there on other floors only, nowhere, and it says so. With no
    /// ground there at all, or no navmesh, to the marker itself, on its floor.</summary>
    public MarkerPlace Place(int map, (int A, int B) file, MapIconPoint marker, (float X, float Z) at, FieldPose pose)
    {
        var floors = toWorld.Floors(map);
        if (floors.Count < 2 || !floors.Any(floor => floor.Slot == marker.Variant) ||
            floors.Any(floor => !MiniMapFrames.SameValues(floor.Frame, floors[0].Frame)))
        {
            return new(at.X, null, at.Z);
        }
        var own = floors.First(floor => floor.Slot == marker.Variant);
        var onIt = MiniMapFrames.FloorAt(floors, pose.Y).Slot == own.Slot;
        if (mesh?.Invoke(file.A, file.B) is { } graph)
        {
            if (Ground(graph, floors, own, at) is { } ground)
            {
                // Ground further off than arriving counts is the target itself, or the player could never reach it.
                var far = Vector2.Distance(new(ground.X, ground.Z), new(at.X, at.Z)) > Beacon.ArrivalDistance;
                return far ? new(ground.X, ground.Y, ground.Z, OnGround: true) : new(at.X, ground.Y, at.Z, OnGround: true);
            }
            if (graph.NearestCell(new(at.X, pose.Y, at.Z), float.PositiveInfinity, NavRoutePlanner.GoalRadiusCells) is not null)
            {
                return new(at.X, null, at.Z, onIt ? ObjectiveGuide.NoPathText
                    : own.Height > pose.Y ? ObjectiveGuide.AboveText : ObjectiveGuide.BelowText);
            }
        }
        // Always a height, so that walking under the marker later isn't arriving. The floor's own is where it starts: its
        // ground may be too far above that for arriving to count, until a press with the navmesh loaded.
        return new(at.X, onIt ? pose.Y : own.Height, at.Z, Floor: Span(floors, own));
    }

    // The heights of floor own: from its own up to the next floor's, and all below too for the lowest (MiniMapFrames.FloorAt).
    private static FloorSpan Span(IReadOnlyList<MiniMapFloor> floors, MiniMapFloor own) => new(
        floors.Any(floor => floor.Height < own.Height) ? own.Height : float.NegativeInfinity,
        floors.Where(floor => floor.Height > own.Height).Select(floor => floor.Height).DefaultIfEmpty(float.PositiveInfinity).Min());

    // The nearest walkable ground of floor own to the marker, as far as a route looks for a cell at its target. The graph
    // gives one cell a column, the nearest to the height asked for, so it is asked within the floor's own heights: from
    // its height up to the next floor's; the lowest floor also has what lies below its height (MiniMapFrames.FloorAt).
    private static Vector3? Ground(
        WalkGraph graph, IReadOnlyList<MiniMapFloor> floors, MiniMapFloor own, (float X, float Z) at)
    {
        var higher = floors.Where(floor => floor.Height > own.Height).Select(floor => floor.Height - own.Height).ToList();
        foreach (var span in higher.Count > 0 ? [higher.Min()] : TopSpans)
        {
            var middle = new Vector3(at.X, own.Height + (span / 2), at.Z);
            if (graph.NearestCell(middle, span / 2, NavRoutePlanner.GoalRadiusCells) is { } cell)
            {
                return graph.Centre(cell);
            }
        }
        if (floors.All(floor => floor.Height >= own.Height) && graph.NearestCell(
            new(at.X, own.Height - TopSpans[0], at.Z), TopSpans[0], NavRoutePlanner.GoalRadiusCells) is { } lower)
        {
            return graph.Centre(lower);
        }
        return null;
    }
}
