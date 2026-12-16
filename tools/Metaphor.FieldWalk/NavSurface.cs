using System.Numerics;
using Metaphor.Core.Navigation;
using Metaphor.FieldGeometry;

namespace Metaphor.FieldWalk;

/// <summary>A map's ground read from its <c>.NAV</c> file, loaded on first use. A point is ground where a walkable cell
/// lies under it within the climb (<see cref="WalkGraph.CellAt"/>), at that cell's floor. The climb is the larger of the
/// walk's and the mesh's own (<see cref="WalkGraph.Climb"/>), since the mesh's floors step by its cell height.
/// <para>The cells stop short of each wall, so a doorway can be 100 units of cells in 300 of floor, and a narrow path has
/// none (#2037; docs/findings/navmesh-gaps-island-stairs-edge-static.md, maps 164 and 176, game build 548ddc95). So
/// where no cell lies at the player's height, the file's triangle mesh counts too (<see cref="NavSourceMesh"/>): its floor within the same
/// climb, where the player's body (<see cref="FakeFieldGame.BodyRadius"/>) clears every wall and has room above. That the
/// game lets the player stand on all of it, and the body's real radius, are [NEEDS VERIFICATION].</para></summary>
public sealed class NavSurface(Func<WalkGraph?> load, Func<NavSourceMesh?>? loadMesh = null) : IWalkSurface
{
    // How many ways round the body a wall is looked for.
    private const int Ways = 8;

    // How far above the step a wall is looked for first: a riser no higher than the climb is a step, not a wall.
    private const float OverStep = 1;

    // At how many heights a wall is looked for, from just over a step to the agent's head.
    private const int WallHeights = 4;

    // How far apart two triangles of one floor may lie. A higher one is a floor over this one, such as a ramp's over the
    // ground it is built on.
    private const float SameFloor = 1;

    private static readonly Vector3[] Around =
    [
        .. Enumerable.Range(0, Ways).Select(way => way * 2 * MathF.PI / Ways)
            .Select(turn => new Vector3(MathF.Sin(turn), 0, MathF.Cos(turn)) * FakeFieldGame.BodyRadius),
    ];

    private readonly Lazy<WalkGraph?> graph = new(load);
    private readonly Lazy<NavSourceMesh?> mesh = new(loadMesh ?? (() => null));

    /// <summary>The map's walk graph, or null when it has no navmesh or it didn't read.</summary>
    public WalkGraph? Graph => graph.Value;

    public float? GroundAt(float x, float z, float fromY, float climb)
    {
        if (Graph is not { } walk)
        {
            return null;
        }
        var step = Math.Max(climb, walk.Climb);
        var cell = walk.CellAt(new Vector3(x, fromY, z), step) is { } under ? walk.Centre(under).Y : (float?)null;
        // A cell at the player's height, give or take its rounding, is the floor the mesh has there too.
        if (cell is { } y && MathF.Abs(y - fromY) <= 2 * walk.File.CellHeight)
        {
            return y;
        }
        // A cell a step away may be another floor than the one the player is on: the nearer counts.
        return MeshFloor(walk, x, z, fromY, step) is { } floor &&
            (cell is not { } other || MathF.Abs(floor - fromY) < MathF.Abs(other - fromY))
            ? floor
            : cell;
    }

    public bool IsOpenHole(float x, float y, float z, float climb) =>
        Graph is { } walk && mesh.Value is { } source &&
        !source.WalkableHeights(x, z).Any(floor => MathF.Abs(floor - y) <= Math.Max(climb, walk.Climb)) &&
        Clear(source, new Vector3(x, y, z), walk);

    // The mesh's floor under (x, z) nearest fromY and within step of it, or null where there is none, a wall is nearer
    // than the body's radius, or another floor over it leaves less than the agent's height.
    private float? MeshFloor(WalkGraph walk, float x, float z, float fromY, float step)
    {
        if (mesh.Value is not { } source)
        {
            return null;
        }
        var heights = source.WalkableHeights(x, z).ToList();
        foreach (var y in heights.Where(y => MathF.Abs(y - fromY) <= step).OrderBy(y => MathF.Abs(y - fromY)))
        {
            if (!heights.Any(over => over > y + SameFloor && over < y + walk.File.WalkableHeight) &&
                Clear(source, new Vector3(x, y, z), walk))
            {
                return y;
            }
        }
        return null;
    }

    // Whether no wall stands within the body's radius of at, from over a step's height to the agent's head.
    private static bool Clear(NavSourceMesh source, Vector3 at, WalkGraph walk)
    {
        var low = walk.Climb + OverStep;
        var high = Math.Max(walk.File.WalkableHeight, low);
        return !Enumerable.Range(0, WallHeights)
            .Select(i => at + new Vector3(0, low + ((high - low) * i / (WallHeights - 1)), 0))
            .Any(height => Around.Any(way => source.WallCrosses(height, height + way)));
    }
}
