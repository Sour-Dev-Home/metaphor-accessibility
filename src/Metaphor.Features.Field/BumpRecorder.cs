using System.Numerics;
using Metaphor.Core.Navigation;

namespace Metaphor.Features.Field;

/// <summary>Records the blocked bumps that mean something (#2198), in dev mode only: a bump counts when the walking map
/// says the player's spot is walkable (a bump against a wall stands in the map's own border, which it leaves out) and no
/// known prop footprint, grown by the file's agent radius, covers it (a bump against a known prop is no news). Each goes
/// to <see cref="BumpObstacles"/> under its map's field file. Does nothing while the map's file or walk graph isn't
/// loaded yet, or when it can't be read. A bump within <see cref="DoorReach"/> of a door is never kept (#2365): a door
/// shut when bumped from two sides would otherwise stay an obstacle for good after it opens, so routes would go round
/// it or find none. Doors are read live (<see cref="DoorAhead"/>), so nothing is lost; that a gate is a door unit is [NEEDS VERIFICATION]. The idea, and no code, is
/// Unseen Desire's, which fixed stale door states after a rest room (github.com/AquaRose7/unseen-desire, GPL-3.0,
/// commit a849efc9baa7fd12f665f66d782ebe139b64c199, <c>p5r.accessibility/Components/Navigation/DoorStates.cs</c>
/// line 140, as the issue cites it; no saved copy, [NEEDS VERIFICATION]); credited in CREDITS.md.</summary>
/// <param name="store">Where bumps go.</param>
/// <param name="fileOf">A map's field file numbers, as <see cref="NavMapFiles.FromArchive"/>.</param>
/// <param name="graphs">A file's plain walk graph, as <see cref="NavMeshSource.Load"/>.</param>
/// <param name="footprints">A file's known prop footprints, as <see cref="PropFootprints.For"/>.</param>
/// <param name="devMode">Whether dev mode is on.</param>
/// <param name="unixSeconds">The time now, in Unix seconds.</param>
/// <param name="view">The field around the player, as <see cref="IFieldReads.Read"/>; null when it can't be read.</param>
public sealed class BumpRecorder(
    BumpObstacles store, Func<int, (int A, int B)?> fileOf, Func<int, int, Task<WalkGraph?>?> graphs,
    Func<int, int, IReadOnlyList<GroundBox>> footprints, Func<bool> devMode, Func<long> unixSeconds,
    Func<FieldView?> view)
{
    /// <summary>How near a door a bump must be to be left out: 150 units, our choice, wider than a door's frame and
    /// <see cref="BumpSpots.MergeRadius"/> together ([NEEDS VERIFICATION] by ear; no saved source gives a door's size).
    /// </summary>
    public const float DoorReach = 150;

    /// <summary><see cref="Record"/> with its answer dropped, for the blocked bump's callback.</summary>
    public void Observe(int? map, FieldPose pose) => Record(map, pose);

    /// <summary>Records the bump of <paramref name="pose"/> on map <paramref name="map"/> when it is news; true when it
    /// was recorded.</summary>
    public bool Record(int? map, FieldPose pose)
    {
        if (!devMode() || map is not { } id || fileOf(id) is not { } file ||
            graphs(file.A, file.B) is not { IsCompletedSuccessfully: true, Result: { } graph })
        {
            return false;
        }
        var at = new Vector3(pose.X, pose.Y, pose.Z);
        if (graph.CellAt(at, PropFootprints.FloorReach) is null)
        {
            return false;
        }
        var radius = graph.File.WalkableRadius;
        if (footprints(file.A, file.B).Any(box =>
            MathF.Abs(box.Base - pose.Y) <= PropFootprints.FloorReach && box.Covers(pose.X, pose.Z, radius + (BumpSpots.MergeRadius / 2))))
        {
            return false;
        }
        // An unread view could hide a door, so it records nothing, as the map's graph not being loaded does.
        if (view() is not { } seen || seen.Units.Any(unit => unit.Kind == FieldKind.Door &&
            MathF.Abs(unit.Y - pose.Y) <= PropFootprints.FloorReach &&
            Vector2.Distance(new(unit.X, unit.Z), new(pose.X, pose.Z)) <= DoorReach))
        {
            return false;
        }
        store.Add(BumpLogFile.FieldName(file.A, file.B), new Bump(pose.X, pose.Y, pose.Z, pose.Heading, unixSeconds()));
        return true;
    }
}
