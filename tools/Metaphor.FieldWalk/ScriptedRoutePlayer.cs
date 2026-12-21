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

    /// <summary>How long without coming nearer, by a closed door, before it opens the door.</summary>
    public const int OpenMilliseconds = 200;

    /// <summary>The most maps a route crosses before it gives up.</summary>
    public const int MaxCrossings = 12;

    // How long it walks on toward a door or into an exit at its route's end.
    private const int ApproachMilliseconds = 1500;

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
        var hops = game.Map.Id == goal.Map ? null : MapLinks.Hops(game.World, goal.Map);
        for (var crossed = 0; game.Map.Id != goal.Map; crossed++)
        {
            if (session.Finished)
            {
                return;
            }
            if (crossed >= MaxCrossings)
            {
                session.GiveUp(string.Create(CultureInfo.InvariantCulture, $"crossed {MaxCrossings} maps without reaching map {goal.Map}"));
                return;
            }
            if (!Cross(session, hops!))
            {
                return;
            }
            session.Hold(FakeFieldGame.MapChangeMilliseconds);
        }
        if (GroundRoute.Find(game.Map, game.X, game.Y, game.Z, goal.X, goal.Z, goal.Y, OtherWays(game, goal.X, goal.Z)) is not { } route)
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
            if (!session.Finished && game.Map.Id != goal.Map)
            {
                session.GiveUp(string.Create(CultureInfo.InvariantCulture, $"walked into a way to map {game.Map.Id} on the route"));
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

    // Takes the first door, exit or trigger on this map with a route over the ground that leads nearer the goal's map
    // (MapLinks), and goes through it; false, having given up, when none does.
    private static bool Cross(WalkSession session, IReadOnlyDictionary<int, int> hops)
    {
        var game = session.Game;
        var from = game.Map.Id;
        // A gated exit (its flag not yet set, or retired) leads nowhere now.
        var onward = MapLinks.Onward(game.Map, hops, game.X, game.Z).Where(link => link.Active(game.Has)).ToList();
        if (onward.Count == 0)
        {
            session.GiveUp(string.Create(CultureInfo.InvariantCulture, $"no door or exit leads on from map {from} toward map {session.Goal!.Map}"));
            return false;
        }
        foreach (var link in onward)
        {
            if (GroundRoute.Find(game.Map, game.X, game.Y, game.Z, link.X, link.Z, link.Y, OtherWays(game, link.X, link.Z)) is not { } route)
            {
                continue;
            }
            session.Act(string.Create(CultureInfo.InvariantCulture,
                $"heads for {link.Kind.ToString().ToLowerInvariant()} {link.Id} to map {link.Leads!.Map}: {route.Count} points"));
            foreach (var (x, z) in route)
            {
                if (!WalkTo(session, x, z))
                {
                    return false;
                }
                if (game.Map.Id != from)
                {
                    // Into an exit on the way.
                    return true;
                }
            }
            GoThrough(session, link);
            if (game.Map.Id != from || session.Finished)
            {
                return !session.Finished || session.Reached;
            }
            session.GiveUp($"{link.Kind.ToString().ToLowerInvariant()} {link.Id} on map {from} didn't lead on");
            return false;
        }
        session.GiveUp(string.Create(CultureInfo.InvariantCulture,
            $"no route over the ground to any of the {onward.Count} ways on from map {from}"));
        return false;
    }

    // The points a route keeps off: inside a working trigger that leads somewhere, or by a door that does, unless the
    // target (x, z) is there. From beside such a door the route only leads away from it. And inside a jump-off spot (map
    // 223's o_j, #2394), whose jump drops the player off the ledge.
    private static Func<float, float, bool>? OtherWays(FakeFieldGame game, float x, float z)
    {
        var ways = game.Map.Things
            .Where(thing => thing is { Kind: ThingKind.Trigger or ThingKind.Exit, Leads: not null } &&
                thing.Active(game.Has) && !thing.Holds(x, z))
            .ToList();
        const float OffDoor = FakeFieldGame.ClosedDoor + GroundRoute.Cell;
        var doors = game.Map.Things
            .Where(thing => thing is { Kind: ThingKind.Door, Leads: not null } && thing.OnFloor(game.Y) &&
                Apart(thing, x, z) >= OffDoor)
            .Select(door => (Door: door, Keep: Math.Min(OffDoor, Apart(door, game.X, game.Z))))
            .ToList();
        // Wide of the body's reach, and of the corners the eight-way keys cut between route points.
        var jumpOffs = game.Map.Things.Where(thing => thing is { Kind: ThingKind.Crossing, JumpsOff: true } && !thing.Holds(x, z)).ToList();
        return ways.Count + doors.Count + jumpOffs.Count == 0 ? null : (px, pz) =>
            jumpOffs.Any(way => way.Holds(px, pz, FakeFieldGame.BodyRadius + GroundRoute.Cell)) ||
            ways.Any(way => way.Holds(px, pz, FakeFieldGame.BodyRadius + GroundRoute.Cell)) ||
            doors.Any(way => Apart(way.Door, px, pz) < way.Keep);

        static double Apart(PlacedThing thing, float x, float z) =>
            Math.Sqrt(((x - thing.X) * (x - thing.X)) + ((z - thing.Z) * (z - thing.Z)));
    }

    // At the route's end by a door: steps toward it and confirms. By an exit or trigger: walks on into it.
    private static void GoThrough(WalkSession session, PlacedThing link)
    {
        var game = session.Game;
        var map = game.Map.Id;
        for (var waited = 0; waited < ApproachMilliseconds && game.Map.Id == map && !session.Finished; waited += VirtualField.FrameMilliseconds)
        {
            var (dx, dz) = (link.X - game.X, link.Z - game.Z);
            if (link.Kind == ThingKind.Door && Math.Sqrt((dx * dx) + (dz * dz)) <= FakeFieldGame.ClosedDoor + PassDistance)
            {
                break;
            }
            session.Hold(VirtualField.FrameMilliseconds, WalkKeys.For(Math.Atan2(dx, dz) - game.Map.CameraHeading));
        }
        if (link.Kind == ThingKind.Door && game.Map.Id == map)
        {
            session.Act("at the door: confirms");
            session.Press(WalkKeys.Confirm);
        }
    }

    // Walks toward (x, z) frame by frame until within PassDistance; false when the walk ended or it got stuck.
    private static bool WalkTo(WalkSession session, float x, float z)
    {
        var game = session.Game;
        var map = game.Map.Id;
        var nearest = double.MaxValue;
        var nearestAt = session.Elapsed;
        while (!session.Finished && game.Map.Id == map)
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
            else if (session.Elapsed - nearestAt > OpenMilliseconds && game.ClosedDoorInReach is { } door)
            {
                session.Act($"at closed door {door.Id}: confirms");
                session.Press(WalkKeys.Confirm);
                nearestAt = session.Elapsed;
            }
            else if (session.Elapsed - nearestAt > OpenMilliseconds && game.DoorLeadingAwayHolds(x, z))
            {
                // As near the door as it lets the player: the route ends there.
                return true;
            }
            else if (session.Elapsed - nearestAt > StuckMilliseconds)
            {
                session.GiveUp(string.Create(CultureInfo.InvariantCulture, $"stuck short of route point ({x:0}, {z:0})"));
                return false;
            }
            // The keys walk relative to the camera: the way to go, turned from the world into the camera's frame.
            session.Hold(VirtualField.FrameMilliseconds, WalkKeys.For(Math.Atan2(dx, dz) - game.Map.CameraHeading));
        }
        // Through an exit on the way counts as passing; the walk's end doesn't.
        return !session.Finished;
    }
}

/// <summary>What a <see cref="GroundRoute.Search"/> found: the route's points, or null, and how many cells it looked at.
/// </summary>
public sealed record RouteSearch(IReadOnlyList<(float X, float Z)>? Route, int Visited);

/// <summary>The shortest walk over a map's ground (#1871): an A* search over a grid of <see cref="Cell"/>-unit squares
/// joined where the fake game lets the player step (<see cref="WorldMap.GroundAt"/> within
/// <see cref="FakeFieldGame.Climb"/>), eight ways, no corner cut past a wall. A square is a node once per floor, keyed
/// by its height, so floors over the same ground stay apart; the search stops at the goal or after
/// <see cref="MaxCells"/> cells (#1880's review).</summary>
public static class GroundRoute
{
    /// <summary>The grid's square, in game units.</summary>
    public const float Cell = 25;

    /// <summary>The most cells a search looks at before it settles for the nearest it found.</summary>
    public const int MaxCells = 400_000;

    // How far from the goal the route may end when the goal itself isn't on the ground, such as a door in a wall.
    private const float GoalSlack = 200;

    // How far above or below a goal given a height its floor may be.
    private const float GoalRise = 100;

    // How many more cells a search looks at, once it is within GoalSlack, for a nearer end.
    private const int Settle = 2_000;

    // How much ground a route cell needs round its centre, each way.
    private const float Margin = 10;

    private static readonly (float X, float Z)[] Corners = [(-Margin, -Margin), (-Margin, Margin), (Margin, -Margin), (Margin, Margin)];

    /// <summary>The route's points (<see cref="Search"/>), or null.</summary>
    public static IReadOnlyList<(float X, float Z)>? Find(
        WorldMap map, float x, float y, float z, float toX, float toZ, float? toY = null,
        Func<float, float, bool>? blocked = null) =>
        Search(map, x, y, z, toX, toZ, toY, blocked: blocked).Route;

    /// <summary>The route from the cell under (<paramref name="x"/>, <paramref name="z"/>) at height <paramref name="y"/>
    /// to the walkable cell nearest (<paramref name="toX"/>, <paramref name="toZ"/>), on the floor within
    /// <c>100</c> of <paramref name="toY"/> when given; no route when the nearest is over <c>200</c> away or
    /// <paramref name="maxCells"/> cells were searched without coming that near. It keeps off every point
    /// <paramref name="blocked"/> says, such as another map's exit.</summary>
    public static RouteSearch Search(
        WorldMap map, float x, float y, float z, float toX, float toZ, float? toY = null, int maxCells = MaxCells,
        Func<float, float, bool>? blocked = null)
    {
        ArgumentNullException.ThrowIfNull(map);
        var (si, sj) = ((int)MathF.Round(x / Cell), (int)MathF.Round(z / Cell));
        // A spot from the game's data stands near its floor, not on it.
        var startHeight = map.GroundAt(si * Cell, sj * Cell, y, FakeFieldGame.Climb) ??
            map.GroundAt(si * Cell, sj * Cell, y, GoalRise * 2) ?? y;
        var start = Key(si, sj, startHeight);
        var heights = new Dictionary<(int I, int J, int H), float> { [start] = startHeight };
        var from = new Dictionary<(int I, int J, int H), (int I, int J, int H)>();
        var cost = new Dictionary<(int I, int J, int H), double> { [start] = 0 };
        var open = new PriorityQueue<(int I, int J, int H), double>();
        open.Enqueue(start, Remaining(start, toX, toZ));
        (int I, int J, int H)? best = null;
        var bestGap = double.MaxValue;
        var visited = 0;
        var settling = -1;
        while (open.TryDequeue(out var cell, out var priority) && visited < maxCells && settling != 0)
        {
            var spent = cost[cell];
            if (priority > spent + Remaining(cell, toX, toZ) + 1e-6)
            {
                continue;
            }
            visited++;
            settling = settling > 0 ? settling - 1 : settling;
            var gap = Distance(cell.I * Cell, cell.J * Cell, toX, toZ);
            if (gap < bestGap && (toY is not { } goalY || Math.Abs(heights[cell] - goalY) <= GoalRise))
            {
                (best, bestGap) = (cell, gap);
                if (gap <= Cell)
                {
                    break;
                }
                if (gap <= GoalSlack && settling < 0)
                {
                    settling = Settle;
                }
            }
            for (var di = -1; di <= 1; di++)
            {
                for (var dj = -1; dj <= 1; dj++)
                {
                    if ((di, dj) == (0, 0) ||
                        Step(map, heights[cell], cell.I + di, cell.J + dj, blocked) is not { } height ||
                        (di != 0 && dj != 0 && (Step(map, heights[cell], cell.I + di, cell.J, blocked) is null ||
                            Step(map, heights[cell], cell.I, cell.J + dj, blocked) is null)))
                    {
                        continue;
                    }
                    var next = Key(cell.I + di, cell.J + dj, height);
                    var through = spent + (di != 0 && dj != 0 ? Math.Sqrt(2) : 1);
                    if (!cost.TryGetValue(next, out var known) || through < known)
                    {
                        cost[next] = through;
                        from[next] = cell;
                        heights[next] = height;
                        open.Enqueue(next, through + Remaining(next, toX, toZ));
                    }
                }
            }
        }
        if (best is not { } end || bestGap > GoalSlack)
        {
            return new(null, visited);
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
        return new(route, visited);
    }

    // A square on the floor at height: two floors over one square are two nodes.
    private static (int I, int J, int H) Key(int i, int j, float height) => (i, j, (int)MathF.Round(height));

    // The heuristic: the straight-line distance to the goal, in cells, which no route beats.
    private static double Remaining((int I, int J, int H) cell, float toX, float toZ) =>
        Distance(cell.I * Cell, cell.J * Cell, toX, toZ) / Cell;

    /// <summary>The length of <paramref name="route"/>, in game units.</summary>
    public static double Length(IReadOnlyList<(float X, float Z)> route)
    {
        ArgumentNullException.ThrowIfNull(route);
        return route.Zip(route.Skip(1), (a, b) => Distance(a.X, a.Z, b.X, b.Z)).Sum();
    }

    // The ground height of square (i, j) stepping from height y, or null where there is none in step, or where the ground
    // ends within Margin of its centre: a cell on a wall's line would leave the eight-way keys walking into the wall.
    private static float? Step(WorldMap map, float y, int i, int j, Func<float, float, bool>? blocked)
    {
        var (x, z) = (i * Cell, j * Cell);
        if (blocked?.Invoke(x, z) == true || map.GroundAt(x, z, y, FakeFieldGame.Climb) is not { } height)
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
