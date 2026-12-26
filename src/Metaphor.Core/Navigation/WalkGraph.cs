using System.Numerics;

namespace Metaphor.Core.Navigation;

/// <summary>One cell of a <see cref="WalkGraph"/>: a tile's index in <see cref="NavMeshFile.Tiles"/> and the cell's
/// column and row in that tile.</summary>
public readonly record struct NavCell(int Tile, int X, int Y);

/// <summary>What a bounded search found.</summary>
public enum Reachability
{
    /// <summary>A chain of linked cells joins the two.</summary>
    Reachable,

    /// <summary>Every cell linked to the start was visited and none was the goal.</summary>
    Unreachable,

    /// <summary>The search reached its cell limit first.</summary>
    GaveUp,
}

/// <summary>The walkable cells of one <see cref="NavMeshFile"/> as a graph (#179), for guidance ("is there a path",
/// which way first) and wall tones (how far to the edge along a heading). Pure and bounded: every search takes a cell
/// limit, and nothing calls the game. Directions are Recast's: 0 is −x, 1 is +z, 2 is +x, 3 is −z, and tile columns
/// run along x and rows along z (docs/raw-sources/fastlz-and-recast-layer-cells-2026-11-21.md).
/// <para>Links: a cell's own bits give its neighbours in the same tile, in its layer or (the high four) another. A
/// walkable neighbour in the next tile sets no bit upstream, so across a tile edge, and for another layer's
/// neighbour, this links the walkable cell there whose floor is nearest and within the agent's climb. That rule is
/// ours, not read from the game [NEEDS VERIFICATION: by ear, against walls the player bumps].</para>
/// <para>What the file can't hold: obstacles the game adds at run time (gates, gimmicks), so "reachable" may be wrong
/// behind a closed gate, and the cells are where an agent's centre may stand, so a ledge reads as an edge.</para>
/// </summary>
public sealed class WalkGraph
{
    /// <summary>The cell limit a search takes unless told otherwise.</summary>
    public const int DefaultMaxVisited = 200_000;

    /// <summary>The farthest <see cref="DistanceToEdge"/> looks, in world units.</summary>
    public const float MaxEdgeDistance = 100_000;

    private const int Walls = 4;
    private const byte NullArea = 0;
    private const float MaxCoordinate = 1e7f;

    private static readonly int[] OffsetX = [-1, 0, 1, 0];
    private static readonly int[] OffsetZ = [0, 1, 0, -1];

    private readonly NavMeshFile file;
    private readonly (int Column, int Row)[] tileOrigins;
    private readonly Dictionary<(int, int), List<int>> tilesAt = [];
    private readonly float climb;
    private readonly Func<NavCell, bool>? blocked;

    /// <summary>The graph of <paramref name="file"/>'s tiles. A tile whose bounds don't fit the file's grid is left out.
    /// </summary>
    public WalkGraph(NavMeshFile file)
    {
        ArgumentNullException.ThrowIfNull(file);
        this.file = file;
        climb = float.IsFinite(file.WalkableClimb) && file.WalkableClimb > file.CellHeight
            ? file.WalkableClimb
            : file.CellHeight;
        tileOrigins = new (int, int)[file.Tiles.Count];
        for (var i = 0; i < file.Tiles.Count; i++)
        {
            var tile = file.Tiles[i];
            if (Column(tile.Min.X, file.Origin.X, round: true) is not { } column ||
                Column(tile.Min.Z, file.Origin.Z, round: true) is not { } row)
            {
                tileOrigins[i] = (int.MinValue, int.MinValue);
                continue;
            }
            tileOrigins[i] = (column, row);
            var key = (FloorDiv(column, file.TileCells), FloorDiv(row, file.TileCells));
            if (!tilesAt.TryGetValue(key, out var list))
            {
                tilesAt[key] = list = [];
            }
            list.Add(i);
        }
    }

    // The same graph with the cells blocked says are not walkable too, on top of any from's own (Avoiding, Without).
    private WalkGraph(WalkGraph from, Func<NavCell, bool> blocked)
    {
        file = from.file;
        tileOrigins = from.tileOrigins;
        tilesAt = from.tilesAt;
        climb = from.climb;
        var before = from.blocked;
        this.blocked = before is null ? blocked : cell => before(cell) || blocked(cell);
    }

    /// <summary>The file this graph reads.</summary>
    public NavMeshFile File => file;

    /// <summary>This graph with every cell <paramref name="blocked"/> says not walkable, on top of the cells this one
    /// leaves out (#2189: props the file misses). The file's own cells keep their meaning. A new graph, so the area
    /// labels are made again for it; this one is unchanged.</summary>
    public WalkGraph Without(Func<NavCell, bool> blocked)
    {
        ArgumentNullException.ThrowIfNull(blocked);
        return new WalkGraph(this, blocked);
    }

    /// <summary>This graph with every cell whose centre lies within <paramref name="radius"/> (across the ground) of
    /// <paramref name="spot"/> not walkable, so a path or a corner cut goes around the spot (#1755: a blocked object the
    /// file misses). A new graph, so the area labels are made again for it; this one is unchanged.</summary>
    public WalkGraph Avoiding(Vector3 spot, float radius)
    {
        var limit = radius * radius;
        return new WalkGraph(this, cell =>
        {
            // Across the ground only, so asking never reads a floor (which asks what is walkable).
            var (column, row) = tileOrigins[cell.Tile];
            var dx = file.Origin.X + ((column + cell.X + 0.5f) * file.CellSize) - spot.X;
            var dz = file.Origin.Z + ((row + cell.Y + 0.5f) * file.CellSize) - spot.Z;
            return (dx * dx) + (dz * dz) <= limit;
        });
    }

    /// <summary>The highest step between linked cells, in world units: the file's agent climb, or one cell height when
    /// the file gives none smaller than that.</summary>
    public float Climb => climb;

    /// <summary><paramref name="cell"/>'s global column and row in the file's cell grid, counted from
    /// <see cref="NavMeshFile.Origin"/>.</summary>
    public (int Column, int Row) GridCell(NavCell cell)
    {
        var (column, row) = tileOrigins[cell.Tile];
        return (column + cell.X, row + cell.Y);
    }

    /// <summary>The walkable cell under <paramref name="position"/> whose floor is nearest its height and within
    /// <paramref name="maxVertical"/> of it, or null when there is none (off the mesh, or inside the eroded border
    /// along a wall).</summary>
    public NavCell? CellAt(Vector3 position, float maxVertical)
    {
        if (Column(position.X, file.Origin.X, round: false) is not { } column ||
            Column(position.Z, file.Origin.Z, round: false) is not { } row)
        {
            return null;
        }
        return Nearest(column, row, position.Y, maxVertical, except: -1);
    }

    /// <summary>Whether the file has a walkable cell at <paramref name="position"/>, as <see cref="CellAt"/> looks for one,
    /// but this graph leaves out every such cell (<see cref="Without"/>, <see cref="Avoiding"/>): something is known to
    /// stand there.</summary>
    internal bool BlockedAt(Vector3 position, float maxVertical) => BlockedNear(position, maxVertical, radiusCells: 0);

    /// <summary>As <see cref="BlockedAt"/>, of any column within <paramref name="radiusCells"/> of the position's.</summary>
    internal bool BlockedNear(Vector3 position, float maxVertical, int radiusCells)
    {
        if (blocked is null || Column(position.X, file.Origin.X, round: false) is not { } column ||
            Column(position.Z, file.Origin.Z, round: false) is not { } row)
        {
            return false;
        }
        for (var z = row - radiusCells; z <= row + radiusCells; z++)
        {
            for (var x = column - radiusCells; x <= column + radiusCells; x++)
            {
                if (Nearest(x, z, position.Y, maxVertical, except: -1) is null &&
                    Nearest(x, z, position.Y, maxVertical, except: -1, withBlocked: true) is not null)
                {
                    return true;
                }
            }
        }
        return false;
    }

    /// <summary>The cell <see cref="CellAt"/> gives, or failing that the nearest walkable cell within
    /// <paramref name="radiusCells"/> cells across (searched in rings outward, at most 32), or null.</summary>
    public NavCell? NearestCell(Vector3 position, float maxVertical, int radiusCells)
    {
        foreach (var cell in CellsNear(position, maxVertical, radiusCells))
        {
            return cell;
        }
        return null;
    }

    /// <summary>Every walkable cell <see cref="NearestCell"/> would look at, nearest first: ring by ring outward from
    /// <paramref name="position"/>'s column (at most <paramref name="radiusCells"/>, capped at 32), each ring's cells by
    /// their centre's distance across the ground. One cell per column, the one whose floor is nearest the position's
    /// height and within <paramref name="maxVertical"/> (pass infinity for no limit). For a goal that may sit across a
    /// wall (#918) or on another floor (#919): the caller tries them in turn.</summary>
    public IEnumerable<NavCell> CellsNear(Vector3 position, float maxVertical, int radiusCells)
    {
        if (Column(position.X, file.Origin.X, round: false) is not { } column ||
            Column(position.Z, file.Origin.Z, round: false) is not { } row)
        {
            yield break;
        }
        var flat = new Vector2(position.X, position.Z);
        for (var r = 0; r <= Math.Clamp(radiusCells, 0, 32); r++)
        {
            var ring = new List<(NavCell Cell, float Distance)>();
            for (var dz = -r; dz <= r; dz++)
            {
                for (var dx = -r; dx <= r; dx++)
                {
                    if (Math.Max(Math.Abs(dx), Math.Abs(dz)) == r &&
                        Nearest(column + dx, row + dz, position.Y, maxVertical, except: -1) is { } cell)
                    {
                        ring.Add((cell, Vector2.DistanceSquared(Flat(Centre(cell)), flat)));
                    }
                }
            }
            foreach (var (cell, _) in ring.OrderBy(c => c.Distance))
            {
                yield return cell;
            }
        }
    }

    /// <summary>The middle of <paramref name="cell"/>'s floor, in world units.</summary>
    public Vector3 Centre(NavCell cell)
    {
        var (column, row) = tileOrigins[cell.Tile];
        return new(file.Origin.X + ((column + cell.X + 0.5f) * file.CellSize), Floor(cell),
            file.Origin.Z + ((row + cell.Y + 0.5f) * file.CellSize));
    }

    /// <summary>True when <paramref name="cell"/> names a cell of this graph that can be walked on.</summary>
    public bool IsWalkable(NavCell cell) => InFile(cell) && blocked?.Invoke(cell) != true;

    // Whether the file has cell walkable, blocked or not.
    private bool InFile(NavCell cell) =>
        cell.Tile >= 0 && cell.Tile < file.Tiles.Count && tileOrigins[cell.Tile].Column != int.MinValue &&
        file.Tiles[cell.Tile].Contains(cell.X, cell.Y) && file.Tiles[cell.Tile].Area(cell.X, cell.Y) != NullArea;

    /// <summary>The cell linked to <paramref name="cell"/> in <paramref name="direction"/> (0 to 3), or null when that
    /// side is an edge.</summary>
    public NavCell? Neighbour(NavCell cell, int direction)
    {
        if (!IsWalkable(cell) || direction is < 0 or >= Walls)
        {
            return null;
        }
        var tile = file.Tiles[cell.Tile];
        var links = tile.Links(cell.X, cell.Y);
        var x = cell.X + OffsetX[direction];
        var y = cell.Y + OffsetZ[direction];
        if ((links & (1 << direction)) != 0 && tile.Contains(x, y))
        {
            var same = new NavCell(cell.Tile, x, y);
            return IsWalkable(same) ? same : null;
        }
        var inOtherLayer = (links & (0x10 << direction)) != 0;
        if (!inOtherLayer && tile.Contains(x, y))
        {
            return null;
        }
        var (column, row) = tileOrigins[cell.Tile];
        return Nearest(column + x, row + y, Floor(cell), climb, except: tile.Contains(x, y) ? cell.Tile : -1);
    }

    /// <summary>Every cell linked to <paramref name="cell"/>, with the direction it lies in.</summary>
    public IEnumerable<(int Direction, NavCell Cell)> Neighbours(NavCell cell)
    {
        for (var direction = 0; direction < Walls; direction++)
        {
            if (Neighbour(cell, direction) is { } next)
            {
                yield return (direction, next);
            }
        }
    }

    /// <summary>Whether a chain of linked cells joins <paramref name="from"/> to <paramref name="to"/>, visiting at most
    /// <paramref name="maxVisited"/> cells.</summary>
    public Reachability IsReachable(NavCell from, NavCell to, int maxVisited = DefaultMaxVisited) =>
        Search(from, to, maxVisited).Outcome;

    /// <summary>The shortest chain of linked cells from <paramref name="from"/> to <paramref name="to"/>, both included,
    /// or null when there is none or the search gave up after <paramref name="maxVisited"/> cells.</summary>
    public IReadOnlyList<NavCell>? Path(NavCell from, NavCell to, int maxVisited = DefaultMaxVisited)
    {
        var (outcome, parents) = Search(from, to, maxVisited);
        if (outcome != Reachability.Reachable)
        {
            return null;
        }
        var path = new List<NavCell> { to };
        for (var at = to; at != from; at = parents[at])
        {
            path.Add(parents[at]);
        }
        path.Reverse();
        return path;
    }

    /// <summary>The direction, as a unit vector in the ground plane (x, z), of the first step on the shortest path from
    /// <paramref name="from"/> to <paramref name="to"/>, or null when there is no path, the search gave up, or the two
    /// are the same cell.</summary>
    public Vector2? FirstStep(NavCell from, NavCell to, int maxVisited = DefaultMaxVisited) =>
        Path(from, to, maxVisited) is { Count: > 1 } path
            ? Vector2.Normalize(Flat(Centre(path[1])) - Flat(Centre(path[0])))
            : null;

    /// <summary>How far, in world units, from <paramref name="position"/> along <paramref name="heading"/> (x, z) the
    /// walk leaves the linked cells: the distance to the first side with no link. That is
    /// <paramref name="maxDistance"/> (at most <see cref="MaxEdgeDistance"/>) when no edge comes sooner, and null when
    /// the position isn't on a walkable cell within <see cref="NavMeshFile.WalkableHeight"/> or the heading is zero.
    /// The cells are shrunk by the agent's radius, so the wall itself is about <see cref="NavMeshFile.WalkableRadius"/>
    /// farther [NEEDS VERIFICATION].</summary>
    public float? DistanceToEdge(Vector3 position, Vector2 heading, float maxDistance)
    {
        var length = heading.Length();
        if (!float.IsFinite(length) || length < 1e-6f || !float.IsFinite(maxDistance) || maxDistance < 0 ||
            CellAt(position, MaxVertical()) is not { } start)
        {
            return null;
        }
        var limit = Math.Min(maxDistance, MaxEdgeDistance);
        var direction = heading / length;
        // A grid walk (Amanatides and Woo) in cell units from the position: tNext is how far along the heading, in
        // cells, the next column or row boundary is.
        var u = (position.X - file.Origin.X) / file.CellSize;
        var v = (position.Z - file.Origin.Z) / file.CellSize;
        var stepX = direction.X > 0 ? 1 : -1;
        var stepZ = direction.Y > 0 ? 1 : -1;
        var nextX = Boundary(u, direction.X);
        var nextZ = Boundary(v, direction.Y);
        var deltaX = direction.X == 0 ? float.PositiveInfinity : 1 / Math.Abs(direction.X);
        var deltaZ = direction.Y == 0 ? float.PositiveInfinity : 1 / Math.Abs(direction.Y);
        var cell = start;
        var steps = (int)Math.Ceiling(limit / file.CellSize * 2) + 2;
        for (var i = 0; i < steps; i++)
        {
            var alongX = nextX <= nextZ;
            var t = alongX ? nextX : nextZ;
            if (t * file.CellSize >= limit)
            {
                return limit;
            }
            var side = alongX ? (stepX > 0 ? 2 : 0) : (stepZ > 0 ? 1 : 3);
            if (Neighbour(cell, side) is not { } next)
            {
                return t * file.CellSize;
            }
            cell = next;
            if (alongX)
            {
                nextX += deltaX;
            }
            else
            {
                nextZ += deltaZ;
            }
        }
        return limit;
    }

    /// <summary>The cell <see cref="DistanceToWall"/> starts from: the one under <paramref name="position"/>, or failing
    /// that the nearest within the agent's radius and a cell more (<see cref="NavMeshFile.WalkableRadius"/>, or
    /// <see cref="NavRoutePlanner.StartRadiusCells"/> when the file gives none), or null. The player stands in the eroded border
    /// along every wall, where <see cref="CellAt"/> finds nothing (#830).</summary>
    public NavCell? WallStart(Vector3 position) => NearestCell(position, MaxVertical(), WallStartRadiusCells);

    /// <summary>How far, in world units, from <paramref name="position"/> along <paramref name="heading"/> (x, z) the
    /// wall is: <see cref="DistanceToEdge"/> from <see cref="WallStart"/>'s cell, plus the agent's radius that the
    /// cells are shrunk by, less how far the position stands past that cell's centre along the heading. At most
    /// <paramref name="maxDistance"/> and never below 0; null when there is no start cell or the heading is zero. That
    /// the wall is one radius past the edge is Recast's erosion, not measured in game [NEEDS VERIFICATION: by ear].
    /// </summary>
    public float? DistanceToWall(Vector3 position, Vector2 heading, float maxDistance)
    {
        var length = heading.Length();
        if (!float.IsFinite(length) || length < 1e-6f || !float.IsFinite(maxDistance) || maxDistance < 0)
        {
            return null;
        }
        if (CellAt(position, MaxVertical()) is not null)
        {
            return DistanceToEdge(position, heading, maxDistance) is { } edge
                ? Math.Min(edge + Radius(), Math.Min(maxDistance, MaxEdgeDistance))
                : null;
        }
        if (WallStart(position) is not { } start)
        {
            return null;
        }
        var centre = Centre(start);
        var past = Vector2.Dot(new(position.X - centre.X, position.Z - centre.Z), heading / length);
        var limit = Math.Min(maxDistance, MaxEdgeDistance);
        return DistanceToEdge(centre, heading, limit + Math.Max(past, 0)) is { } far
            ? Math.Clamp(far + Radius() - past, 0, limit)
            : null;
    }

    private float Radius() => float.IsFinite(file.WalkableRadius) && file.WalkableRadius > 0 ? file.WalkableRadius : 0;

    /// <summary>How many cells round a position <see cref="WallStart"/> looks: as far as a wall's border reaches.</summary>
    internal int WallStartRadiusCells => Radius() > 0 && file.CellSize > 0
        ? (int)Math.Min(Math.Ceiling((double)Radius() / file.CellSize) + 1, 32)
        : NavRoutePlanner.StartRadiusCells;

    private (Reachability Outcome, Dictionary<NavCell, NavCell> Parents) Search(NavCell from, NavCell to, int maxVisited)
    {
        var parents = new Dictionary<NavCell, NavCell>();
        if (!IsWalkable(from) || !IsWalkable(to))
        {
            return (Reachability.Unreachable, parents);
        }
        parents[from] = from;
        var queue = new Queue<NavCell>();
        queue.Enqueue(from);
        while (queue.TryDequeue(out var cell))
        {
            if (cell == to)
            {
                return (Reachability.Reachable, parents);
            }
            foreach (var (_, next) in Neighbours(cell))
            {
                if (parents.ContainsKey(next))
                {
                    continue;
                }
                if (parents.Count >= maxVisited)
                {
                    return (Reachability.GaveUp, parents);
                }
                parents[next] = cell;
                queue.Enqueue(next);
            }
        }
        return (Reachability.Unreachable, parents);
    }

    // The walkable cell at global column and row whose floor is nearest height and within maxVertical, skipping tile
    // except (the cell's own layer, when looking for another); withBlocked counts the cells this graph blocks too.
    private NavCell? Nearest(int column, int row, float height, float maxVertical, int except, bool withBlocked = false)
    {
        if (!tilesAt.TryGetValue((FloorDiv(column, file.TileCells), FloorDiv(row, file.TileCells)), out var list))
        {
            return null;
        }
        NavCell? best = null;
        var bestGap = maxVertical;
        foreach (var index in list)
        {
            var (originColumn, originRow) = tileOrigins[index];
            var cell = new NavCell(index, column - originColumn, row - originRow);
            if (index == except || !(withBlocked ? InFile(cell) : IsWalkable(cell)))
            {
                continue;
            }
            var gap = Math.Abs(Floor(cell) - height);
            if (gap <= bestGap)
            {
                (best, bestGap) = (cell, gap);
            }
        }
        return best;
    }

    private float Floor(NavCell cell)
    {
        var tile = file.Tiles[cell.Tile];
        return tile.Min.Y + (tile.FloorHeight(cell.X, cell.Y) * file.CellHeight);
    }

    private float MaxVertical() => float.IsFinite(file.WalkableHeight) && file.WalkableHeight > 0
        ? file.WalkableHeight
        : file.CellHeight;

    // How far along the heading, in cells, the next boundary after coordinate c lies.
    private static float Boundary(float c, float d) => d switch
    {
        > 0 => (MathF.Floor(c) + 1 - c) / d,
        < 0 => (c - MathF.Floor(c)) / -d,
        _ => float.PositiveInfinity,
    };

    // The global cell column of coordinate value against origin, or null when it is out of range.
    private int? Column(float value, float origin, bool round)
    {
        var cells = (value - origin) / file.CellSize;
        if (!float.IsFinite(cells) || Math.Abs(cells) > MaxCoordinate)
        {
            return null;
        }
        return (int)(round ? MathF.Round(cells) : MathF.Floor(cells));
    }

    private static int FloorDiv(int a, int b) => (int)Math.Floor((double)a / b);

    private static Vector2 Flat(Vector3 v) => new(v.X, v.Z);
}
