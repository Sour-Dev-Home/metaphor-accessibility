using System.Globalization;
using System.Numerics;

namespace Metaphor.Core.Navigation;

/// <summary>What using a crossing does, by its row's number in the game's action table: the executable starts the act beside
/// its class <c>fldCharaAct_JumpUp</c>, the one beside <c>fldCharaAct_JumpDown</c>, the dash jump, or, on stepping in, the
/// act beside <c>fldCharaAct_DashJump</c> (game build 548ddc95, docs/findings/field-action-spots-join-areas-static.md,
/// docs/findings/field-action-spot-kind-6-jumps-on-entry-static.md).</summary>
public enum CrossingKind
{
    /// <summary>A jump up to a higher floor.</summary>
    JumpUp = 1,

    /// <summary>A jump down to a lower floor.</summary>
    JumpDown = 2,

    /// <summary>A dash jump over a break.</summary>
    DashJump = 3,

    /// <summary>A jump the game starts by itself once the player is inside the spot, with no prompt, no press and no
    /// flag (#2387): map 223's climb (docs/findings/field-action-spot-kind-6-jumps-on-entry-static.md).</summary>
    AutoJump = 6,

    /// <summary>A climb up or down a ladder (#2224): not a row of the action table but the mod's own number for one of the
    /// ladder table's ladders, between its two ends (docs/findings/ladders-join-the-warship-decks-static.md).</summary>
    Ladder = 256,

    /// <summary>A walk-in volume whose script sets the player down at one of the map's own arrivals (#2438): not a row of
    /// the action table but the mod's own number for the side dungeons' stairs and warps, each with one back
    /// (docs/findings/optional-side-dungeons-static.md). No press, as <see cref="AutoJump"/>.</summary>
    Move = 257,
}

/// <summary>One of the game's own ways over a break in a field's floor (#2054): using the action spot at
/// <see cref="At"/> lands the player at <see cref="Land"/>. It goes one way. <see cref="Reach"/> is how far across the
/// ground from the centre the spot's volume reaches; <see cref="Flag"/> is the story flag it waits for, null for none;
/// <see cref="Shut"/> the one that shuts it once set, null for none (a ladder's, #2224). From <c>data/fields/maps/</c>,
/// game build 548ddc95 (docs/findings/field-action-spots-join-areas-static.md,
/// docs/findings/ladders-join-the-warship-decks-static.md).</summary>
public readonly record struct ActionCrossing(Vector3 At, Vector3 Land, float Reach, int? Flag, CrossingKind Kind, int? Shut = null);

/// <summary>A crossing on a planned route: <see cref="Corner"/> is the index in <see cref="RoutePlan.Corners"/> of its
/// spot, and the next corner is its landing. <see cref="Reach"/> and <see cref="Kind"/> as <see cref="ActionCrossing"/>'s.</summary>
public readonly record struct RouteCrossing(int Corner, float Reach, CrossingKind Kind = CrossingKind.DashJump);

/// <summary>Routes between a map's walkable areas over its action crossings, and its decoded gaps between them (#2054):
/// map 143's floor breaks twice on the way to the objective, with a dash jump over each break. Tried only when nothing
/// else finds a route. The fewest crossings win, then the shortest way.
/// <para>That a floor's islands are joined by the game's action pairs, fewest actions first, is an idea of Unseen
/// Desire's, the Persona 5 Royal access mod (github.com/AquaRose7/unseen-desire, GPL-3.0, commit
/// a849efc9baa7fd12f665f66d782ebe139b64c199, p5r.accessibility/Components/Navigation/RoutePlanner.cs lines 5-38 and
/// database/tools/action_hits.py lines 2-9). Reimplemented; no code copied.</para></summary>
internal static class ActionCrossings
{
    /// <summary>How far, in cells, the walkable cells may stop short of a spot or a landing: map 143's first spot is 226
    /// units (11 cells) past its area's edge.</summary>
    public const int SnapCells = 15;

    /// <summary>How far, in cells, from a target on an island the floor round it is looked for: 25, 500 units; map 159's
    /// lies 18 cells away.</summary>
    public const int IslandCells = 25;

    /// <summary>What a crossing costs beside the walking, in game units: far more than any map is wide, so that fewer
    /// crossings always win. The mod's own choice.</summary>
    public const float Cost = 1_000_000;

    // A way from one area into another: walk to From, then over a gap, or by Spot's action, to To.
    private readonly record struct Edge(NavCell From, int FromArea, NavCell To, int ToArea, ActionCrossing? Spot);

    /// <summary>One area's walk on a route, and the crossing that leads to it (null for the first and over a gap).
    /// </summary>
    public readonly record struct Leg(ActionCrossing? By, IReadOnlyList<NavCell> Path);

    /// <summary>The legs from <paramref name="start"/> to <paramref name="goal"/>, or null when no chain of
    /// <paramref name="crossings"/> and <paramref name="gaps"/> joins their areas or a leg's search fails.
    /// <paramref name="searched"/> gains the cells searched.</summary>
    public static IReadOnlyList<Leg>? Route(
        WalkGraph graph, NavCell start, NavCell goal, IReadOnlyList<ActionCrossing> crossings, IReadOnlyList<NavLink> gaps,
        float vertical, ref int searched)
    {
        var areas = AreaLabels.For(graph);
        if (Chain(graph, start, areas.Of(start), goal, areas.Of(goal), Edges(graph, areas, crossings, gaps, vertical)) is not { } chain)
        {
            return null;
        }
        var legs = new List<Leg>();
        var from = start;
        ActionCrossing? by = null;
        foreach (var (to, next) in chain.Select(edge => (edge.From, (Edge?)edge)).Append((goal, null)))
        {
            var path = PathFinder.Find(graph, from, to, out var closed);
            searched += closed;
            if (path is null)
            {
                return null;
            }
            legs.Add(new(by, path));
            if (next is { } edge)
            {
                (from, by) = (edge.To, edge.Spot);
            }
        }
        return legs;
    }

    /// <summary>The gaps and holes <paramref name="legs"/> walk over, for the route's log line: the first spot past each,
    /// or nothing when there are none.</summary>
    public static string Walked(WalkGraph graph, IReadOnlyList<Leg> legs)
    {
        var over = legs.Skip(1).Where(leg => leg.By is null).Select(leg => graph.Centre(leg.Path[0]))
            .Select(to => string.Create(CultureInfo.InvariantCulture, $"({to.X:0},{to.Z:0})")).ToList();
        return over.Count == 0 ? "" : " over=" + string.Join(";", over);
    }

    /// <summary>The walkable cell of a player off the cells at a crossing's spot or landing, which lie past the cells'
    /// edge, or over one of <paramref name="holes"/> (#1580), whose nearer side counts; null when they're at none.</summary>
    public static NavCell? StartAt(
        WalkGraph graph, Vector3 player, IReadOnlyList<ActionCrossing> crossings, IReadOnlyList<NavLink> holes, float vertical)
    {
        var areas = AreaLabels.For(graph);
        return crossings
            .SelectMany(c => new[] { (Near: c.At, Far: c.Land), (Near: c.Land, Far: c.At) }, (c, side) => (side.Near, side.Far, c.Reach))
            .Where(side => Ground(player, side.Near) <= Math.Max(side.Reach, RouteFollower.OffPathDistance) &&
                MathF.Abs(player.Y - side.Near.Y) <= vertical)
            .OrderBy(side => Ground(player, side.Near))
            .SelectMany(side => Sides(graph, areas, side.Near, side.Far, vertical))
            .Select(cell => (NavCell?)cell).FirstOrDefault() ?? holes
            .SelectMany(hole => new[] { (Near: hole.Start, Far: hole.End), (Near: hole.End, Far: hole.Start) })
            .Where(side => Ground(player, side.Near) <= Ground(side.Near, side.Far) && MathF.Abs(player.Y - side.Near.Y) <= vertical)
            .OrderBy(side => Ground(player, side.Near))
            .Select(side => graph.NearestCell(side.Near, vertical, NavAreas.SnapCells)).FirstOrDefault(cell => cell is not null);
    }

    /// <summary>The cells to head for instead when the target's own, <paramref name="goal"/>, is on an island the mesh left
    /// (<see cref="NavGaps.MaxStartIsland"/> cells or fewer), which no crossing joins: the nearest to
    /// <paramref name="target"/> of each bigger area on its floor, nearest first, within <see cref="IslandCells"/>. Map
    /// 159's marker stands on a single cell, 367 units from the floor its crossing lands on.</summary>
    public static IEnumerable<NavCell> BesideIsland(WalkGraph graph, NavCell goal, Vector3 target, float vertical)
    {
        if (NavGaps.Area(graph, goal, NavGaps.MaxStartIsland) is null)
        {
            return [];
        }
        var areas = AreaLabels.For(graph);
        var seen = new HashSet<int>();
        return graph.CellsNear(target, vertical, IslandCells)
            .OrderBy(cell => Ground(graph.Centre(cell), target))
            .Where(cell => seen.Add(areas.Of(cell)) && NavGaps.Area(graph, cell, NavGaps.MaxStartIsland) is null);
    }

    // Every way between areas: a gap both ways, a crossing from each area beside its spot to the one at its landing.
    private static List<Edge> Edges(
        WalkGraph graph, AreaLabels areas, IReadOnlyList<ActionCrossing> crossings, IReadOnlyList<NavLink> gaps, float vertical)
    {
        var edges = new List<Edge>();
        foreach (var gap in gaps)
        {
            if (graph.NearestCell(gap.Start, vertical, NavAreas.SnapCells) is { } a &&
                graph.NearestCell(gap.End, vertical, NavAreas.SnapCells) is { } b)
            {
                edges.Add(new(a, areas.Of(a), b, areas.Of(b), null));
                edges.Add(new(b, areas.Of(b), a, areas.Of(a), null));
            }
        }
        foreach (var crossing in crossings)
        {
            foreach (var to in Sides(graph, areas, crossing.Land, crossing.At, vertical).Take(1))
            {
                foreach (var from in Sides(graph, areas, crossing.At, crossing.Land, vertical).Where(c => areas.Of(c) != areas.Of(to)))
                {
                    edges.Add(new(from, areas.Of(from), to, areas.Of(to), crossing));
                }
            }
        }
        return edges;
    }

    // The nearest cell to `at` of each area beside it, nearest first: on its own side of the break, so nearer to it than
    // to the crossing's `other` end.
    private static List<NavCell> Sides(WalkGraph graph, AreaLabels areas, Vector3 at, Vector3 other, float vertical)
    {
        var seen = new HashSet<int>();
        return [.. graph.CellsNear(at, vertical, SnapCells)
            .Where(cell => Vector3.DistanceSquared(graph.Centre(cell), at) < Vector3.DistanceSquared(graph.Centre(cell), other))
            .OrderBy(cell => Ground(graph.Centre(cell), at))
            .Where(cell => seen.Add(areas.Of(cell)))];
    }

    // Dijkstra over the edges: those taken, in order (none when both ends are in one area), or null when none joins.
    private static List<Edge>? Chain(WalkGraph graph, NavCell start, int startArea, NavCell goal, int goalArea, List<Edge> edges)
    {
        const int Start = -1;
        var cost = new Dictionary<int, float> { [Start] = 0 };
        var parent = new Dictionary<int, int>();
        var closed = new HashSet<int>();
        var open = new PriorityQueue<int, float>();
        open.Enqueue(Start, 0);
        (int Edge, float Cost)? best = null;
        while (open.TryDequeue(out var node, out var soFar))
        {
            if (best is { } done && done.Cost <= soFar)
            {
                break;
            }
            if (!closed.Add(node))
            {
                continue;
            }
            var (cell, area) = node == Start ? (start, startArea) : (edges[node].To, edges[node].ToArea);
            var here = graph.Centre(cell);
            if (area == goalArea && soFar + Ground(here, graph.Centre(goal)) is var total && (best is null || total < best.Value.Cost))
            {
                best = (node, total);
            }
            for (var next = 0; next < edges.Count; next++)
            {
                if (edges[next].FromArea != area || closed.Contains(next))
                {
                    continue;
                }
                var there = graph.Centre(edges[next].From);
                var reached = soFar + Ground(here, there) + Ground(there, graph.Centre(edges[next].To)) +
                    (edges[next].Spot is null ? 0 : Cost);
                if (!cost.TryGetValue(next, out var known) || reached < known)
                {
                    cost[next] = reached;
                    parent[next] = node;
                    open.Enqueue(next, reached);
                }
            }
        }
        if (best is not { } found)
        {
            return null;
        }
        var chain = new List<Edge>();
        for (var at = found.Edge; at != Start; at = parent[at])
        {
            chain.Add(edges[at]);
        }
        chain.Reverse();
        return chain;
    }

    private static float Ground(Vector3 a, Vector3 b) => Vector2.Distance(new(a.X, a.Z), new(b.X, b.Z));
}
