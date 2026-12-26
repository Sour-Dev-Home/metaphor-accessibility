using System.Numerics;

namespace Metaphor.Core.Navigation;

/// <summary>What a position stands on, going by a map's walkable cells (<see cref="LeftOutGround.Under"/>).</summary>
public enum Footing
{
    /// <summary>Can't tell: no graph of the map yet, or a planner that doesn't know.</summary>
    Unknown,

    /// <summary>On a walkable cell.</summary>
    Cells,

    /// <summary>Off the cells but near one: beside a wall as likely as not, since the cells are eroded along walls by
    /// the agent's radius.</summary>
    Border,

    /// <summary>Farther from any cell than a wall's border reaches: on ground the walking map leaves out, though the
    /// player can walk it.</summary>
    LeftOut,
}

/// <summary>Ground the player can walk and the walking map leaves out (#2498): on a slope of f_0150_001 a patch about
/// 1,100 units across, where each plan started at the nearest cell, first at the edge come in by, then at the far one,
/// and the beacon swung back and forth (offline replay of the logged positions over the game's own file, game build
/// 548ddc95). Within the agent's radius and a cell more of a cell the map can't tell such a patch from a wall's border,
/// so the start is chosen there as before. Farther in it is no wall's border, but the cells still don't say whether a
/// wall stands between the player and a cell across the patch [NEEDS VERIFICATION by ear]: only a cell about level with
/// the player counts, never one past other cells or past ground a prop, a ledge or a pushed spot blocks, and the ground
/// between costs <see cref="WalkCost"/> times its length.</summary>
public static class LeftOutGround
{
    /// <summary>How far, in cells, the edge across a patch is looked for: 1,280 units of 20-unit cells, so the far edge
    /// of the patch of #2498 is seen on coming onto it, not only the near one.</summary>
    public const int ReachCells = 64;

    /// <summary>How many times its length a walk over left-out ground costs beside one over cells, as nothing says it
    /// is clear: the mod's own choice.</summary>
    public const float WalkCost = 2;

    /// <summary>How much shorter, in cells, the way from another cell must be for it to be taken over the nearest: the
    /// mod's own choice, so near the edge the start doesn't slide along it from plan to plan.</summary>
    public const float NearestLead = 5;

    /// <summary>The steepest rise or fall to a cell across, over the distance, beside the climb: more is a drop or
    /// another floor. The climb logged over the patch of #2498 rose 205 over 943 units, 0.22; the mod's own
    /// choice.</summary>
    public const float MaxGrade = 1 / 3f;

    private const int Directions = 64;

    /// <summary>What <paramref name="position"/> stands on. An island of at most <see cref="NavGaps.MaxStartIsland"/>
    /// cells counts as none (#1580); near a cell the graph blocks (a prop, a ledge's margin) is a border as near any
    /// other: past a ledge the drop itself is.</summary>
    public static Footing Under(WalkGraph graph, Vector3 position)
    {
        ArgumentNullException.ThrowIfNull(graph);
        var vertical = RouteSearch.Vertical(graph.File);
        var islands = new HashSet<NavCell>();
        if (graph.CellAt(position, vertical) is { } under && !OnIsland(graph, under, islands))
        {
            return Footing.Cells;
        }
        return graph.BlockedNear(position, vertical, graph.WallStartRadiusCells) ||
            graph.CellsNear(position, vertical, graph.WallStartRadiusCells).Any(cell => !OnIsland(graph, cell, islands))
            ? Footing.Border
            : Footing.LeftOut;
    }

    /// <summary>The way to <paramref name="goal"/> from <paramref name="start"/> on left-out ground: over it to the
    /// cell from which the whole walk is shortest, then the path from there, its first cell. Null when no cell of the
    /// goal's area is seen across it within <see cref="NavGaps.BridgeCells"/> (any farther and nothing says the area is
    /// the player's).</summary>
    internal static IReadOnlyList<NavCell>? Path(WalkGraph graph, Vector3 start, NavCell goal, ref int searched)
    {
        var size = graph.File.CellSize;
        var across = Across(graph, start, AreaLabels.For(graph).Of(goal))
            .Select(cell => (Cell: cell, Cells: Ground(graph.Centre(cell), start) / size))
            .OrderBy(cell => cell.Cells).ToList();
        if (across.Count == 0 || across[0].Cells > NavGaps.BridgeCells)
        {
            return null;
        }
        // The nearest cell is favoured by NearestLead.
        var starts = across.Select((cell, i) => (cell.Cell, (cell.Cells * WalkCost) - (i == 0 ? NearestLead : 0))).ToList();
        var path = PathFinder.Find(graph, starts, goal, out var closed);
        searched += closed;
        return path;
    }

    // The first cell of area met in each direction from start, where it is about level with it. One too far above or
    // below leaves out the area's others about its height too: the same ground seen slantwise, farther off, only looks
    // less steep.
    private static IEnumerable<NavCell> Across(WalkGraph graph, Vector3 start, int area)
    {
        var areas = AreaLabels.For(graph);
        var met = FirstMet(graph, start).Where(cell => areas.Of(cell) == area).Distinct()
            .Select(cell => (Cell: cell, Centre: graph.Centre(cell))).ToList();
        var steep = met.Where(cell => MathF.Abs(cell.Centre.Y - start.Y) >
            Math.Max(graph.Climb, Ground(cell.Centre, start) * MaxGrade)).Select(cell => cell.Centre.Y).ToList();
        return met.Where(cell => !steep.Exists(height => MathF.Abs(height - cell.Centre.Y) <= graph.Climb)).Select(cell => cell.Cell);
    }

    // The first cell met in each direction from start, over islands, up to ground the graph blocks. At any height: a floor
    // far below is a drop the map shows, and a slope may rise more than the agent's height on the way.
    private static IEnumerable<NavCell> FirstMet(WalkGraph graph, Vector3 start)
    {
        const float AnyHeight = float.PositiveInfinity;
        var size = graph.File.CellSize;
        var islands = new HashSet<NavCell>();
        for (var i = 0; i < Directions; i++)
        {
            var (sin, cos) = MathF.SinCos(i * MathF.Tau / Directions);
            for (var step = 1; step <= ReachCells; step++)
            {
                var at = start + (new Vector3(sin, 0, cos) * (step * size));
                if (graph.CellAt(at, AnyHeight) is not { } cell)
                {
                    if (graph.BlockedAt(at, AnyHeight))
                    {
                        break;
                    }
                    continue;
                }
                if (OnIsland(graph, cell, islands))
                {
                    continue;
                }
                yield return cell;
                break;
            }
        }
    }

    // Whether cell is on an island the mesh left; islands holds the cells of those met.
    private static bool OnIsland(WalkGraph graph, NavCell cell, HashSet<NavCell> islands)
    {
        if (islands.Contains(cell))
        {
            return true;
        }
        if (NavGaps.Area(graph, cell, NavGaps.MaxStartIsland) is not { } island)
        {
            return false;
        }
        islands.UnionWith(island);
        return true;
    }

    private static float Ground(Vector3 a, Vector3 b) => Vector2.Distance(new(a.X, a.Z), new(b.X, b.Z));
}
