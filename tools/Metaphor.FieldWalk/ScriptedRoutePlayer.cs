using System.Globalization;

namespace Metaphor.FieldWalk;

/// <summary>The player who sees the map (#1871), for coverage: it walks the shortest route over the fake game's ground
/// (<see cref="GroundRoute"/>) to the fixture's goal, confirming at the end on a door, and hears whatever the mod says
/// on the way. It ignores the mod; what it heard is in the transcript.</summary>
public sealed class ScriptedRoutePlayer : IWalkPlayer
{
    /// <summary>How near a route point counts as passed: a frame's walk and a little more.</summary>
    public const float PassDistance = 8;

    /// <summary>How long without coming nearer to the next point means it is stuck.</summary>
    public const int StuckMilliseconds = 1000;

    public string Name => "route";

    public void Play(WalkSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        var game = session.Game;
        if (session.Goal is not { } goal)
        {
            session.GiveUp("the map has no goal");
            return;
        }
        if (game.Map.Id != goal.Map)
        {
            session.GiveUp("the goal is on another map; routes across maps wait for the world model's links");
            return;
        }
        if (GroundRoute.Find(game.Map, game.X, game.Y, game.Z, goal.X, goal.Z) is not { } route)
        {
            session.GiveUp("no route over the ground to the goal");
            return;
        }
        session.Act(string.Create(CultureInfo.InvariantCulture,
            $"walks the shortest route: {route.Count} points, {GroundRoute.Length(route):0} units"));
        foreach (var (x, z) in route)
        {
            if (!WalkTo(session, x, z))
            {
                return;
            }
        }
        if (goal.Confirm)
        {
            session.Act("at the door: confirms");
            session.Press(WalkKeys.Confirm);
        }
        if (!session.Finished)
        {
            session.GiveUp("walked the whole route, but the goal wasn't set");
        }
    }

    // Walks toward (x, z) frame by frame until within PassDistance; false when the walk ended or it got stuck.
    private static bool WalkTo(WalkSession session, float x, float z)
    {
        var game = session.Game;
        var nearest = double.MaxValue;
        var nearestAt = session.Elapsed;
        while (!session.Finished)
        {
            var dx = x - game.X;
            var dz = z - game.Z;
            var distance = Math.Sqrt((dx * dx) + (dz * dz));
            if (distance <= PassDistance)
            {
                return true;
            }
            if (distance < nearest - 1)
            {
                (nearest, nearestAt) = (distance, session.Elapsed);
            }
            else if (session.Elapsed - nearestAt > StuckMilliseconds)
            {
                session.GiveUp(string.Create(CultureInfo.InvariantCulture, $"stuck short of route point ({x:0}, {z:0})"));
                return false;
            }
            // The keys walk relative to the camera: the way to go, turned from the world into the camera's frame.
            session.Hold(VirtualField.FrameMilliseconds, WalkKeys.For(Math.Atan2(dx, dz) - game.Map.CameraHeading));
        }
        return false;
    }
}

/// <summary>The shortest walk over a map's ground (#1871): a grid of <see cref="Cell"/>-unit squares joined where the
/// fake game lets the player step (<see cref="WorldMap.GroundAt"/> within <see cref="FakeFieldGame.Climb"/>), eight
/// ways, no corner cut past a wall.</summary>
public static class GroundRoute
{
    /// <summary>The grid's square, in game units.</summary>
    public const float Cell = 25;

    // How far from the goal the route may end when the goal itself isn't on the ground, such as a door in a wall.
    private const float GoalSlack = 200;

    // How much ground a route cell needs round its centre, each way.
    private const float Margin = 10;

    private static readonly (float X, float Z)[] Corners = [(-Margin, -Margin), (-Margin, Margin), (Margin, -Margin), (Margin, Margin)];

    /// <summary>The route's points from the cell under (<paramref name="x"/>, <paramref name="z"/>) at height
    /// <paramref name="y"/> to the walkable cell nearest (<paramref name="toX"/>, <paramref name="toZ"/>), or null when
    /// none joins them.</summary>
    public static IReadOnlyList<(float X, float Z)>? Find(WorldMap map, float x, float y, float z, float toX, float toZ)
    {
        ArgumentNullException.ThrowIfNull(map);
        var start = (I: (int)MathF.Round(x / Cell), J: (int)MathF.Round(z / Cell));
        var heights = new Dictionary<(int I, int J), float> { [start] = map.GroundAt(start.I * Cell, start.J * Cell, y, FakeFieldGame.Climb) ?? y };
        var from = new Dictionary<(int I, int J), (int I, int J)>();
        var cost = new Dictionary<(int I, int J), double> { [start] = 0 };
        var open = new PriorityQueue<(int I, int J), double>();
        open.Enqueue(start, 0);
        (int I, int J)? best = null;
        var bestGap = double.MaxValue;
        while (open.TryDequeue(out var cell, out var spent))
        {
            if (spent > cost[cell])
            {
                continue;
            }
            var gap = Distance(cell.I * Cell, cell.J * Cell, toX, toZ);
            if (gap < bestGap)
            {
                (best, bestGap) = (cell, gap);
            }
            for (var di = -1; di <= 1; di++)
            {
                for (var dj = -1; dj <= 1; dj++)
                {
                    if ((di, dj) == (0, 0) ||
                        Step(map, heights, cell, (cell.I + di, cell.J + dj)) is not { } height ||
                        (di != 0 && dj != 0 && (Step(map, heights, cell, (cell.I + di, cell.J)) is null ||
                            Step(map, heights, cell, (cell.I, cell.J + dj)) is null)))
                    {
                        continue;
                    }
                    var next = (cell.I + di, cell.J + dj);
                    var through = spent + (di != 0 && dj != 0 ? Math.Sqrt(2) : 1);
                    if (!cost.TryGetValue(next, out var known) || through < known)
                    {
                        cost[next] = through;
                        from[next] = cell;
                        heights[next] = height;
                        open.Enqueue(next, through);
                    }
                }
            }
        }
        if (best is not { } end || bestGap > GoalSlack)
        {
            return null;
        }
        var route = new List<(float X, float Z)>();
        for (var cell = end; ; cell = from[cell])
        {
            route.Add((cell.I * Cell, cell.J * Cell));
            if (!from.ContainsKey(cell))
            {
                break;
            }
        }
        route.Reverse();
        return route;
    }

    /// <summary>The length of <paramref name="route"/>, in game units.</summary>
    public static double Length(IReadOnlyList<(float X, float Z)> route)
    {
        ArgumentNullException.ThrowIfNull(route);
        return route.Zip(route.Skip(1), (a, b) => Distance(a.X, a.Z, b.X, b.Z)).Sum();
    }

    // The ground height of cell `to` stepping from `from`, or null where there is none in step, or where the ground ends
    // within Margin of its centre: a cell on a wall's line would leave the eight-way keys walking into the wall.
    private static float? Step(
        WorldMap map, Dictionary<(int I, int J), float> heights, (int I, int J) from, (int I, int J) to)
    {
        var (x, z, y) = (to.I * Cell, to.J * Cell, heights[from]);
        if (map.GroundAt(x, z, y, FakeFieldGame.Climb) is not { } height)
        {
            return null;
        }
        foreach (var (dx, dz) in Corners)
        {
            if (map.GroundAt(x + dx, z + dz, height, FakeFieldGame.Climb) is null)
            {
                return null;
            }
        }
        return height;
    }

    private static double Distance(double x, double z, double toX, double toZ) =>
        Math.Sqrt(((x - toX) * (x - toX)) + ((z - toZ) * (z - toZ)));
}
