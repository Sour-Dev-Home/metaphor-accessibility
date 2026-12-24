using System.Numerics;

namespace Metaphor.Core.Navigation;

/// <summary>One step of <see cref="RouteFollower"/>.</summary>
/// <param name="Aim">The point to guide toward, or null when there is no route (guide straight to the target).</param>
/// <param name="Replan">Why a new route is wanted, or null when none is.</param>
/// <param name="Crossing">While the player stands in an action crossing's spot (#2054), where that spot is; the aim is
/// then straight on the way from it to its landing, the way to face. Null anywhere else.</param>
/// <param name="Kind">What using that spot does; unset without <paramref name="Crossing"/>.</param>
public readonly record struct RouteStep(Vector3? Aim, string? Replan, Vector3? Crossing = null, CrossingKind Kind = default);

/// <summary>Follows a planned route (#690): aims at the next corner, moves on within <see cref="AdvanceRadius"/>, and
/// asks for a new route when the player is more than <see cref="OffPathDistance"/> from the leg being walked or makes no
/// progress toward its corner for <see cref="StuckMilliseconds"/> (the files miss the game's run-time obstacles). With
/// no route it asks again after <see cref="RetryMilliseconds"/> (<see cref="LoadingRetryMilliseconds"/> while the
/// navmesh loads). It asks once and waits for <see cref="Accept"/>. Distances are across the ground (<c>X</c>,
/// <c>Z</c>), in the game's units; the values are ours, to tune by ear [NEEDS VERIFICATION by ear]. Not thread-safe.
/// </summary>
public sealed class RouteFollower
{
    /// <summary>How near a corner counts as passed: five 20-unit cells.</summary>
    public const double AdvanceRadius = 100;

    /// <summary>On a route walked corner by corner after a straight walk failed (#2457), how near a corner counts as
    /// passed when no straight walk from the player reaches the corner after it: <see cref="AdvanceRadius"/> early, the
    /// way on can be behind a wall's end: by <c>Metaphor.FieldWalk flag 0x3c31</c> and <c>flag 0x3c54</c> (build
    /// 548ddc95, straight aim on) the walks stuck there. The mod's own choice: 40 and 50 kept both, 70 lost them.
    /// </summary>
    public const double HeldRadius = 50;

    /// <summary>How far from the leg being walked asks for a new route: eight 20-unit cells.</summary>
    public const double OffPathDistance = 160;

    /// <summary>How near the corner a step must bring the player to count as progress: one cell.</summary>
    public const double ProgressDistance = 20;

    /// <summary>How long without progress asks for a new route.</summary>
    public const long StuckMilliseconds = 3000;

    /// <summary>How long after a plan that found no route the next is asked for; with a lead part of the way (#2021),
    /// only once the player is past it.</summary>
    public const long RetryMilliseconds = 5000;

    /// <summary>As <see cref="RetryMilliseconds"/>, while the map's navmesh loads.</summary>
    public const long LoadingRetryMilliseconds = 500;

    /// <summary>How near a crossing's landing, height included, counts as landed, when the player is nearer to it than
    /// to the spot.</summary>
    public const double LandedRadius = 200;

    /// <summary>How near a crossing's spot, across the ground, counts as in it at least: half the smallest spot's size,
    /// 140 (docs/findings/field-action-spots-join-areas-static.md).</summary>
    public const double SpotRadius = 70;

    /// <summary>How long a straight walk that reached a corner must reach none before a new route is asked for
    /// (#2457): the mod's own choice, to tune by ear.</summary>
    public const long BlockedMilliseconds = 1000;

    /// <summary>On left-out ground (#2498), how long the aim is kept without coming <see cref="ProgressDistance"/> nearer
    /// the target: the mod's own choice, to tune by ear.</summary>
    public const long LeftOutMilliseconds = 1000;

    /// <summary>How long the aim is kept beside a cell, where the map can't tell left-out ground from a wall's border
    /// (#2498): the logged run crossed the border in under 200. No longer than that needs, since along a wall it holds up
    /// the way back: by <c>Metaphor.FieldWalk</c>'s walk up map 167 (build 548ddc95) 1000 lost the way from each of five
    /// starts a few units apart, 200 to 600 kept it.</summary>
    public const long BorderMilliseconds = 300;

    /// <summary>The steepest leg a straight walk looks past, as rise over run: a steeper one is stairs, a gap or a drop
    /// the cells leave out (#652), walked only as the route goes. The mod's own choice.</summary>
    public const double MaxStraightSlope = 1;

    // How far above or below a crossing's spot the player may stand and still be at it.
    private const double SpotHeight = 150;

    private IReadOnlyList<Vector3> corners = [];
    private IReadOnlyList<RouteCrossing> crossings = [];
    private int index;
    private Vector2 legStart;
    private bool requested;
    private RouteOutcome? last;
    private long acceptedAt;
    private double best;
    private long bestAt;
    private bool straightClear;
    private long? blockedSince;
    // After a straight walk failed (blocked or stuck), the next route is walked corner by corner until the player is
    // OffPathDistance from where it was planned, so a walk the cells allow and the game doesn't never loops.
    private bool straightPaused;
    private bool pauseNext;
    private Vector2 pausedAt;
    // Off the route and off the cells (#2498), from when until back on them: null while not. leftOut once farther from any
    // cell than a wall's border reaches, leftOutPlanned once a route was asked for from there.
    private long? offCellsSince;
    private bool leftOut;
    private bool leftOutPlanned;
    private double nearestTarget;
    private long nearestTargetAt;

    /// <summary>Whether a route is being followed.</summary>
    public bool HasRoute => corners.Count > 0;

    /// <summary>The index in the route of the corner aimed at.</summary>
    public int Corner => index;

    /// <summary>Whether an action crossing lies ahead on the route: the target is on its other side (#2054).</summary>
    public bool CrossingAhead => HasRoute && crossings.Any(crossing => crossing.Corner >= index);

    /// <summary>The corners still to walk, the one aimed at first, up to the spot of the next action crossing (#2054),
    /// since nobody walks over a break; none without a route.</summary>
    public IReadOnlyList<Vector3> Ahead =>
        [.. corners.Take(1 + crossings.Where(crossing => crossing.Corner >= index)
            .Select(crossing => crossing.Corner).DefaultIfEmpty(corners.Count - 1).Min()).Skip(index)];

    /// <summary>Forgets the route and any plan asked for, so the next <see cref="Step"/> asks for one.</summary>
    public void Reset()
    {
        corners = [];
        crossings = [];
        requested = false;
        last = null;
        offCellsSince = null;
    }

    /// <summary>Takes the plan last asked for, planned from <paramref name="from"/>: its route, or its lead part of the
    /// way on <see cref="RouteOutcome.NoPath"/> (#2021), or none when it has neither.</summary>
    public void Accept(RoutePlan plan, Vector3 from, long now)
    {
        ArgumentNullException.ThrowIfNull(plan);
        requested = false;
        last = plan.Outcome;
        acceptedAt = now;
        corners = plan.Corners;
        crossings = plan.Crossings;
        index = 0;
        legStart = Flat(from);
        best = double.PositiveInfinity;
        bestAt = now;
        straightClear = false;
        blockedSince = null;
        (straightPaused, pauseNext, pausedAt) = (pauseNext, false, Flat(from));
    }

    /// <summary>Moves on to the player at <paramref name="player"/>: the corner to aim at, and whether to plan anew.
    /// With <paramref name="straight"/>, whether a straight walk joins two points (#2457), the aim is the farthest corner
    /// still to walk that a straight walk from the player reaches, up to the next action crossing's spot, and the leg
    /// walked is from the player to it: leaving the route while that walk holds is not off the path, so only no
    /// progress toward it for <see cref="StuckMilliseconds"/> asks for a new route, as does the walk ceasing to reach
    /// any corner after it did, with no progress for <see cref="BlockedMilliseconds"/> ("blocked"). Where no corner is
    /// in a straight walk it follows the route as without, and so it does after a route asked for as blocked or stuck,
    /// until the player is <see cref="OffPathDistance"/> from where it was planned; on that route a corner no straight
    /// walk goes on from is passed only within <see cref="HeldRadius"/>.
    /// <para>With <paramref name="under"/>, what a point stands on (#2498), leaving the route for ground the walking map
    /// leaves out plans once from there, then keeps the aim until back on the cells while the player comes nearer the
    /// target (<see cref="LeftOutMilliseconds"/>); the stuck rule holds as ever.</para></summary>
    public RouteStep Step(
        Vector3 player, long now, Func<Vector3, Vector3, bool>? straight = null, Func<Vector3, Footing>? under = null)
    {
        var at = Flat(player);
        if (corners.Count == 0)
        {
            offCellsSince = null;
            if (requested)
            {
                return new(null, null);
            }
            var wait = last == RouteOutcome.Loading ? LoadingRetryMilliseconds : RetryMilliseconds;
            if (last is not null && now - acceptedAt < wait)
            {
                return new(null, null);
            }
            requested = true;
            return new(null, last is null ? "start" : "retry");
        }
        var blocked = false;
        if (straightPaused && Vector2.Distance(at, pausedAt) > OffPathDistance)
        {
            straightPaused = false;
        }
        if (straight is null || straightPaused || CrossingHere() is not null)
        {
            blockedSince = null;
        }
        else
        {
            if (Straighten(player, now, straight))
            {
                (straightClear, blockedSince) = (true, null);
            }
            else if (straightClear)
            {
                // Held for BlockedMilliseconds, so a walk that flickers along a wall's border plans nothing.
                blockedSince ??= now;
                blocked = now - blockedSince >= BlockedMilliseconds;
            }
        }
        var crossing = CrossingHere();
        while (index < corners.Count - 1 && (crossing is null
            ? Passed(player, at, straight)
            : Landed(player, corners[index], corners[index + 1])))
        {
            // Over a crossing the corner walked from is its landing.
            index += crossing is null ? 0 : 1;
            legStart = Flat(corners[index]);
            index = Math.Min(index + 1, corners.Count - 1);
            best = double.PositiveInfinity;
            bestAt = now;
            crossing = CrossingHere();
        }
        var aim = corners[index];
        if (crossing is { } spot)
        {
            var land = corners[index + 1];
            if (Vector2.Distance(at, Flat(aim)) <= Math.Max(spot.Reach, SpotRadius) && Math.Abs(player.Y - aim.Y) <= SpotHeight)
            {
                bestAt = now;
                offCellsSince = null;
                // The game tests the way from the spot, not from the player, who may stand past it or beside it.
                return new(player + land - aim, null, aim, spot.Kind);
            }
            if (!requested && now - bestAt < StuckMilliseconds && Between(at, Flat(aim), Flat(land)))
            {
                offCellsSince = null;
                return new(land, null);
            }
        }
        // Told while a plan is made too, so ground come back to meanwhile ends what was left.
        var off = SegmentDistance(at, legStart, Flat(aim)) > OffPathDistance;
        var kept = under is not null && (off || offCellsSince is not null) && KeepsAim(under(player), at, now);
        if (requested)
        {
            return new(aim, null);
        }
        var distance = Vector2.Distance(at, Flat(aim));
        if (distance < best - ProgressDistance || double.IsPositiveInfinity(best))
        {
            (best, bestAt) = (distance, now);
        }
        string? why = null;
        if (blocked && now - bestAt >= BlockedMilliseconds)
        {
            // Only after one was reached, and only once the player is no longer closing in: asking each time a walk
            // along a wall's border stops reaching the corner planned 64 routes in one virtual walk and lost it.
            why = "blocked";
        }
        else if (off && !kept)
        {
            why = "off path";
        }
        else if (now - bestAt >= StuckMilliseconds)
        {
            why = "stuck";
        }
        else if (last == RouteOutcome.NoPath && index == corners.Count - 1 && now - acceptedAt >= RetryMilliseconds)
        {
            // Past a lead's end (#2021) the aim is straight on, as with no route: the player may be in the next area.
            why = "retry";
        }
        requested = why is not null;
        leftOutPlanned |= requested && leftOut;
        pauseNext = straight is not null && why is "blocked" or "stuck";
        return new(aim, why);
    }

    // Whether the aim is kept though the player at at has left the route, standing on footing (#2498): beside a cell for
    // BorderMilliseconds at most, as that may be a wall's border; on left-out ground, and on the way out of it, once a
    // route was planned there; and either way only while the player comes nearer the target.
    private bool KeepsAim(Footing footing, Vector2 at, long now)
    {
        if (footing is Footing.Cells or Footing.Unknown)
        {
            offCellsSince = null;
            return false;
        }
        var left = Vector2.Distance(at, Flat(corners[^1]));
        if (offCellsSince is null)
        {
            (offCellsSince, leftOut, leftOutPlanned) = (now, false, false);
            (nearestTarget, nearestTargetAt) = (left, now);
        }
        leftOut |= footing == Footing.LeftOut;
        if (left < nearestTarget - ProgressDistance)
        {
            (nearestTarget, nearestTargetAt) = (left, now);
        }
        var nearing = left <= nearestTarget + ProgressDistance && now - nearestTargetAt < LeftOutMilliseconds;
        return nearing && (leftOut ? leftOutPlanned : now - offCellsSince < BorderMilliseconds);
    }

    // Aims at the farthest corner up to the next crossing's spot that a straight walk from player reaches, as the leg
    // from the player, and says whether one was; leaves the route as it was when none is reached.
    private bool Straighten(Vector3 player, long now, Func<Vector3, Vector3, bool> straight)
    {
        // A lead part of the way (#2021) ends at the target past a break: its next plan waits until the player is there.
        var end = last == RouteOutcome.NoPath ? Math.Max(index, corners.Count - 2) : corners.Count - 1;
        for (var at = 0; at < crossings.Count; at++)
        {
            if (crossings[at].Corner >= index)
            {
                end = Math.Min(end, crossings[at].Corner);
            }
        }
        for (var corner = index + 1; corner <= end; corner++)
        {
            var (from, to) = (corners[corner - 1], corners[corner]);
            if (Math.Abs(to.Y - from.Y) > MaxStraightSlope * Vector2.Distance(Flat(from), Flat(to)))
            {
                end = corner - 1;
                break;
            }
        }
        for (var corner = end; corner >= index; corner--)
        {
            if (!straight(player, corners[corner]))
            {
                continue;
            }
            if (corner > index)
            {
                index = corner;
                best = double.PositiveInfinity;
                bestAt = now;
            }
            legStart = Flat(player);
            return true;
        }
        return false;
    }

    // Whether the corner aimed at counts as passed: within AdvanceRadius, and on a route walked corner by corner after
    // a straight walk failed, within HeldRadius too unless a straight walk from the player reaches the corner after it.
    private bool Passed(Vector3 player, Vector2 at, Func<Vector3, Vector3, bool>? straight)
    {
        var distance = Vector2.Distance(at, Flat(corners[index]));
        return distance <= AdvanceRadius &&
            (straight is null || !straightPaused || distance <= HeldRadius || straight(player, corners[index + 1]));
    }

    // The crossing whose spot is the corner aimed at, or null.
    private RouteCrossing? CrossingHere()
    {
        foreach (var crossing in crossings)
        {
            if (crossing.Corner == index && index < corners.Count - 1)
            {
                return crossing;
            }
        }
        return null;
    }

    private static bool Landed(Vector3 player, Vector3 spot, Vector3 land) =>
        Vector3.Distance(player, land) <= LandedRadius && Vector3.Distance(player, land) < Vector3.Distance(player, spot);

    // Whether at is past the spot on the way to the landing: on its way over.
    private static bool Between(Vector2 at, Vector2 spot, Vector2 land) =>
        Vector2.Dot(at - spot, land - spot) > 0 && SegmentDistance(at, spot, land) <= OffPathDistance;

    private static Vector2 Flat(Vector3 v) => new(v.X, v.Z);

    private static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
    {
        var ab = b - a;
        var length = ab.LengthSquared();
        var t = length < 1e-6f ? 0 : Math.Clamp(Vector2.Dot(p - a, ab) / length, 0, 1);
        return Vector2.Distance(p, a + (t * ab));
    }
}
