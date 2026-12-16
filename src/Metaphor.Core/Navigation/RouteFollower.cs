using System.Numerics;

namespace Metaphor.Core.Navigation;

/// <summary>One step of <see cref="RouteFollower"/>.</summary>
/// <param name="Aim">The point to guide toward, or null when there is no route (guide straight to the target).</param>
/// <param name="Replan">Why a new route is wanted, or null when none is.</param>
public readonly record struct RouteStep(Vector3? Aim, string? Replan);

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

    private IReadOnlyList<Vector3> corners = [];
    private int index;
    private Vector2 legStart;
    private bool requested;
    private RouteOutcome? last;
    private long acceptedAt;
    private double best;
    private long bestAt;

    /// <summary>Whether a route is being followed.</summary>
    public bool HasRoute => corners.Count > 0;

    /// <summary>The index in the route of the corner aimed at.</summary>
    public int Corner => index;

    /// <summary>The corners still to walk, the one aimed at first; none without a route.</summary>
    public IReadOnlyList<Vector3> Ahead => [.. corners.Skip(index)];

    /// <summary>Forgets the route and any plan asked for, so the next <see cref="Step"/> asks for one.</summary>
    public void Reset()
    {
        corners = [];
        requested = false;
        last = null;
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
        index = 0;
        legStart = Flat(from);
        best = double.PositiveInfinity;
        bestAt = now;
    }

    /// <summary>Moves on to the player at <paramref name="player"/>: the corner to aim at, and whether to plan anew.
    /// </summary>
    public RouteStep Step(Vector3 player, long now)
    {
        var at = Flat(player);
        if (corners.Count == 0)
        {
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
        while (index < corners.Count - 1 && Vector2.Distance(at, Flat(corners[index])) <= AdvanceRadius)
        {
            legStart = Flat(corners[index]);
            index++;
            best = double.PositiveInfinity;
            bestAt = now;
        }
        var aim = corners[index];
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
        if (SegmentDistance(at, legStart, Flat(aim)) > OffPathDistance)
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
        return new(aim, why);
    }

    private static Vector2 Flat(Vector3 v) => new(v.X, v.Z);

    private static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
    {
        var ab = b - a;
        var length = ab.LengthSquared();
        var t = length < 1e-6f ? 0 : Math.Clamp(Vector2.Dot(p - a, ab) / length, 0, 1);
        return Vector2.Distance(p, a + (t * ab));
    }
}
