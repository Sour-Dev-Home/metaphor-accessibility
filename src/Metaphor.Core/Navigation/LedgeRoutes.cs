using System.Numerics;
using System.Runtime.CompilerServices;

namespace Metaphor.Core.Navigation;

/// <summary>Maps' walk graphs with a margin along their ledges blocked (#2218): each made once from the graph
/// <c>load</c> gives (as <see cref="NavMeshSource.Load"/> or <see cref="PropGraphs.Load"/>), with <c>ledges</c>' sides
/// (as <see cref="FieldLedges.For"/>) kept <see cref="FieldLedges.Margin"/> off, but near the places <c>intended</c>
/// gives (as <see cref="FieldLedges.Intended"/>), the ways down and across a route may take.</summary>
public sealed class LedgeGraphs(
    Func<int, int, Task<WalkGraph?>?> load, Func<int, int, IReadOnlyList<LedgeLine>> ledges,
    Func<int, int, IReadOnlyList<Vector3>> intended)
{
    private readonly ConditionalWeakTable<Task<WalkGraph?>, Task<WalkGraph?>> made = [];

    /// <summary>Map file <c>f_&lt;a&gt;_&lt;b&gt;</c>'s graph with its ledges' margin blocked, in the shape of
    /// <see cref="NavMeshSource.Load"/>: null when the numbers are out of range, the unfinished task while the graph
    /// loads, and a finished one with null when it couldn't be read.</summary>
    public Task<WalkGraph?>? Load(int a, int b)
    {
        if (load(a, b) is not { } read)
        {
            return null;
        }
        if (!read.IsCompleted)
        {
            return read;
        }
        return made.GetValue(read, done => Task.FromResult(done is { IsCompletedSuccessfully: true, Result: { } graph }
            ? FieldLedges.Blocking(graph, ledges(a, b), intended(a, b))
            : null));
    }
}

/// <summary>Routes that keep off ledges (#2218) while <c>on</c> says so: planned with <c>aroundLedges</c> (a planner over
/// <see cref="LedgeGraphs"/>) and with <c>plain</c>, the same planner without the margin, and the first taken only when
/// it goes the same way: found, over the same crossings (by kind and spot), gaps and bridges, and not much longer. So a narrow ledge path
/// with no wider way, or an intended drop the margin would cut off, is planned as before.</summary>
public sealed class LedgeRoutePlanner(IRoutePlanner aroundLedges, IRoutePlanner plain, Func<bool> on) : IRoutePlanner
{
    /// <summary>How many times the plain route's length the route off the ledges may be, plus
    /// <see cref="DetourSlack"/>: the mod's own choice, to tune by ear.</summary>
    public const float MaxDetour = 1.5f;

    /// <summary>The game units a route off the ledges may add beside <see cref="MaxDetour"/>, so a short route may
    /// still step round a corner: the mod's own choice.</summary>
    public const float DetourSlack = 200;

    // The planner's detail markers of a way that is more than a walk over the cells (NavRoutePlanner, RouteCrossings,
    // ActionCrossings.Walked).
    private static readonly string[] Ways = [" gaps=", " bridge=", " crossings=", " over=", " lead="];

    /// <inheritdoc/>
    public RoutePlan Plan(int? mapId, Vector3 start, Vector3 target) =>
        Plan(mapId, start, target, null, floorKnown: false, floor: null);

    /// <inheritdoc/>
    public RoutePlan Plan(int? mapId, Vector3 start, Vector3 target, Vector3? avoid) =>
        Plan(mapId, start, target, avoid, floorKnown: false, floor: null);

    /// <inheritdoc/>
    public RoutePlan Plan(int? mapId, Vector3 start, Vector3 target, Vector3? avoid, bool floorKnown) =>
        Plan(mapId, start, target, avoid, floorKnown, floor: null);

    /// <inheritdoc/>
    public RoutePlan Plan(int? mapId, Vector3 start, Vector3 target, Vector3? avoid, bool floorKnown, FloorSpan? floor)
    {
        if (!on())
        {
            return plain.Plan(mapId, start, target, avoid, floorKnown, floor);
        }
        var around = aroundLedges.Plan(mapId, start, target, avoid, floorKnown, floor);
        if (around.Outcome == RouteOutcome.Loading)
        {
            return around;
        }
        var cells = plain.Plan(mapId, start, target, avoid, floorKnown, floor);
        if (around.Outcome != RouteOutcome.Found)
        {
            return cells with { Detail = cells.Detail + " ledges-none" };
        }
        if (cells.Outcome != RouteOutcome.Found)
        {
            return around with { Detail = around.Detail + " ledges" };
        }
        if (!SameWay(around, cells))
        {
            return cells with { Detail = cells.Detail + " ledges-other" };
        }
        // Over ground the cells leave out (#2498) the plain route may cross the very ledge the other keeps off.
        return cells.Detail.Contains(NavRoutePlanner.LeftOutMark, StringComparison.Ordinal) ||
            Length(around) <= (Length(cells) * MaxDetour) + DetourSlack
            ? around with { Detail = around.Detail + " ledges" }
            : cells with { Detail = cells.Detail + " ledges-longer" };
    }

    /// <summary>The length of <paramref name="plan"/>'s corners across the ground, in game units.</summary>
    public static float Length(RoutePlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        var length = 0f;
        for (var i = 1; i < plan.Corners.Count; i++)
        {
            length += Vector2.Distance(new(plan.Corners[i - 1].X, plan.Corners[i - 1].Z), new(plan.Corners[i].X, plan.Corners[i].Z));
        }
        return length;
    }

    private static bool SameWay(RoutePlan a, RoutePlan b) =>
        a.Edge.HasValue == b.Edge.HasValue &&
        a.Crossings.Select(c => (c.Kind, a.Corners[c.Corner])).SequenceEqual(b.Crossings.Select(c => (c.Kind, b.Corners[c.Corner]))) &&
        Ways.All(way => a.Detail.Contains(way, StringComparison.Ordinal) == b.Detail.Contains(way, StringComparison.Ordinal));
}
