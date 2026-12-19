using System.Numerics;
using Metaphor.Core.Navigation;

namespace Metaphor.Features.Field;

/// <summary>Records the blocked bumps that mean something (#2198), in dev mode only: a bump counts when the walking map
/// says the player's spot is walkable (a bump against a wall stands in the map's own border, which it leaves out) and no
/// known prop footprint, grown by the file's agent radius, covers it (a bump against a known prop is no news). Each goes
/// to <see cref="BumpObstacles"/> under its map's field file. Does nothing while the map's file or walk graph isn't
/// loaded yet, or when it can't be read.</summary>
/// <param name="store">Where bumps go.</param>
/// <param name="fileOf">A map's field file numbers, as <see cref="NavMapFiles.FromArchive"/>.</param>
/// <param name="graphs">A file's plain walk graph, as <see cref="NavMeshSource.Load"/>.</param>
/// <param name="footprints">A file's known prop footprints, as <see cref="PropFootprints.For"/>.</param>
/// <param name="devMode">Whether dev mode is on.</param>
/// <param name="unixSeconds">The time now, in Unix seconds.</param>
public sealed class BumpRecorder(
    BumpObstacles store, Func<int, (int A, int B)?> fileOf, Func<int, int, Task<WalkGraph?>?> graphs,
    Func<int, int, IReadOnlyList<GroundBox>> footprints, Func<bool> devMode, Func<long> unixSeconds)
{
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
        store.Add(BumpLogFile.FieldName(file.A, file.B), new Bump(pose.X, pose.Y, pose.Z, pose.Heading, unixSeconds()));
        return true;
    }
}
