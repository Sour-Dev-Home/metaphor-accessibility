using System.Numerics;

namespace Metaphor.Core.Navigation;

/// <summary>One blocked bump (#2198): where the player stood when the game would not let them walk on, the way they
/// faced (<paramref name="Heading"/>, radians, as <c>FieldPose.Heading</c>), and when (<paramref name="At"/>, Unix
/// seconds). Positions and numbers only.</summary>
public readonly record struct Bump(float X, float Y, float Z, double Heading, long At);

/// <summary>Bumps that lie within <see cref="BumpSpots.MergeRadius"/> of each other, as one spot: the mean of their
/// positions and the bumps themselves.</summary>
public sealed record BumpSpot(Vector3 Centre, IReadOnlyList<Bump> Bumps)
{
    /// <summary>True when two of its bumps were from facings at least <see cref="BumpSpots.MinTurnDegrees"/> apart.
    /// </summary>
    public bool Confirmed => BumpSpots.Confirmed(Bumps);
}

/// <summary>The obstacles the walk map and the prop footprints miss, learned from blocked bumps (#2198, the safety net
/// beside <see cref="PropFootprints"/>). The rule: a spot is an obstacle once it has been bumped from two facings at
/// least 60° apart. Bumped twice from the same side could be a person standing in the way or a wall's corner the
/// stick slid along; from two sides the same thing is in the way both times, which is the evidence wanted. Our own
/// choice; the numbers are not measured from the game ([NEEDS VERIFICATION] by ear).</summary>
public static class BumpSpots
{
    /// <summary>Bumps within this many units of a spot's centre belong to it: about an agent's radius, our choice
    /// ([NEEDS VERIFICATION]: the files' own radius is read per file, and no saved source gives the game's).</summary>
    public const float MergeRadius = 50;

    /// <summary>How far a confirmed spot blocks cells, as a prop's grown footprint does: 100 units (#2198).</summary>
    public const float BlockRadius = 100;

    /// <summary>The least turn between two facings that confirms a spot.</summary>
    public const double MinTurnDegrees = 60;

    /// <summary>The spots <paramref name="bumps"/> make: each bump joins the first spot whose centre is within
    /// <see cref="MergeRadius"/> across the ground and whose floor is within <see cref="PropFootprints.FloorReach"/>,
    /// else starts one. In the order the bumps came; a spot's centre is the mean of its bumps.</summary>
    public static IReadOnlyList<BumpSpot> Merge(IEnumerable<Bump> bumps)
    {
        ArgumentNullException.ThrowIfNull(bumps);
        var groups = new List<List<Bump>>();
        var centres = new List<Vector3>();
        foreach (var bump in bumps)
        {
            var here = new Vector3(bump.X, bump.Y, bump.Z);
            var found = centres.FindIndex(c => Near(c, here));
            if (found < 0)
            {
                groups.Add(new List<Bump> { bump });
                centres.Add(here);
                continue;
            }
            groups[found].Add(bump);
            centres[found] = Mean(groups[found]);
        }
        return groups.Select((g, i) => new BumpSpot(centres[i], g)).ToArray();
    }

    /// <summary>The centres of the spots <paramref name="bumps"/> confirm.</summary>
    public static IReadOnlyList<Vector3> ConfirmedCentres(IEnumerable<Bump> bumps) =>
        Merge(bumps).Where(spot => spot.Confirmed).Select(spot => spot.Centre).ToArray();

    /// <summary>Whether any two of <paramref name="bumps"/> faced at least <see cref="MinTurnDegrees"/> apart.</summary>
    public static bool Confirmed(IReadOnlyList<Bump> bumps)
    {
        ArgumentNullException.ThrowIfNull(bumps);
        for (var i = 0; i < bumps.Count; i++)
        {
            for (var j = i + 1; j < bumps.Count; j++)
            {
                if (Turn(bumps[i].Heading, bumps[j].Heading) >= MinTurnDegrees - 1e-6)
                {
                    return true;
                }
            }
        }
        return false;
    }

    /// <summary>The angle between two headings in degrees, 0 to 180, whatever whole turns they carry.</summary>
    public static double Turn(double a, double b)
    {
        var degrees = Math.Abs((a - b) * 180 / Math.PI) % 360;
        return degrees > 180 ? 360 - degrees : degrees;
    }

    /// <summary><paramref name="graph"/> with every cell within <paramref name="radius"/> (across the ground) of one of
    /// <paramref name="spots"/>, and within <see cref="PropFootprints.FloorReach"/> of its height, not walkable;
    /// <paramref name="graph"/> itself when there are no spots. Only cells are taken away.</summary>
    public static WalkGraph Blocking(WalkGraph graph, IReadOnlyList<Vector3> spots, float radius)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(spots);
        if (spots.Count == 0)
        {
            return graph;
        }
        var file = graph.File;
        var limit = radius * radius;
        return graph.Without(cell =>
        {
            var (column, row) = graph.GridCell(cell);
            var x = file.Origin.X + ((column + 0.5f) * file.CellSize);
            var z = file.Origin.Z + ((row + 0.5f) * file.CellSize);
            foreach (var spot in spots)
            {
                var dx = x - spot.X;
                var dz = z - spot.Z;
                if ((dx * dx) + (dz * dz) <= limit && MathF.Abs(graph.Centre(cell).Y - spot.Y) <= PropFootprints.FloorReach)
                {
                    return true;
                }
            }
            return false;
        });
    }

    private static bool Near(Vector3 centre, Vector3 point)
    {
        var dx = centre.X - point.X;
        var dz = centre.Z - point.Z;
        return (dx * dx) + (dz * dz) <= MergeRadius * MergeRadius &&
            MathF.Abs(centre.Y - point.Y) <= PropFootprints.FloorReach;
    }

    private static Vector3 Mean(List<Bump> bumps) =>
        new(bumps.Average(b => b.X), bumps.Average(b => b.Y), bumps.Average(b => b.Z));
}
