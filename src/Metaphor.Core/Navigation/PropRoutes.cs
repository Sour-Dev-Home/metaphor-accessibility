using System.Numerics;
using System.Runtime.CompilerServices;

namespace Metaphor.Core.Navigation;

/// <summary>Maps' walk graphs with their props blocked (#2189): each made once from the plain graph
/// <c>load</c> gives (as <see cref="NavMeshSource.Load"/>), with <c>footprints</c>' boxes (as
/// <see cref="PropFootprints.For"/>) grown by the file's agent radius, and with the spots <c>bumpSpots</c> gives for the
/// file (#2198, <see cref="BumpSpots"/>) blocked by <see cref="BumpSpots.BlockRadius"/>; none when it isn't given.</summary>
public sealed class PropGraphs(
    Func<int, int, Task<WalkGraph?>?> load, Func<int, int, IReadOnlyList<GroundBox>> footprints,
    Func<int, int, IReadOnlyList<Vector3>>? bumpSpots = null)
{
    // A read still going: the planner says "loading" and asks again, rather than plan on the plain graph meanwhile.
    private static readonly Task<WalkGraph?> Pending = new TaskCompletionSource<WalkGraph?>().Task;

    private readonly ConditionalWeakTable<Task<WalkGraph?>, Task<WalkGraph?>> made = [];
    private readonly Lock gate = new();
    // Each file's graph with its bump spots blocked, made again only when its spots' list (a new one per change) or its
    // plain graph is another.
    private readonly Dictionary<(int, int), (Task<WalkGraph?> Base, IReadOnlyList<Vector3> Spots, Task<WalkGraph?> Result)> spotted = [];

    /// <summary>Map file <c>f_&lt;a&gt;_&lt;b&gt;</c>'s graph with its props blocked, in the shape of
    /// <see cref="NavMeshSource.Load"/>: null when the numbers are out of range, an unfinished task while the plain
    /// graph loads, and a finished one with null when it couldn't be read.</summary>
    public Task<WalkGraph?>? Load(int a, int b)
    {
        if (load(a, b) is not { } read)
        {
            return null;
        }
        if (!read.IsCompleted)
        {
            return Pending;
        }
        var props = made.GetValue(read, done => Task.FromResult(done is { IsCompletedSuccessfully: true, Result: { } graph }
            ? PropFootprints.Blocking(graph, footprints(a, b), graph.File.WalkableRadius)
            : null));
        var spots = bumpSpots?.Invoke(a, b) ?? [];
        if (spots.Count == 0 || props is not { IsCompletedSuccessfully: true, Result: { } plain })
        {
            return props;
        }
        lock (gate)
        {
            if (spotted.TryGetValue((a, b), out var last) && ReferenceEquals(last.Base, props) &&
                ReferenceEquals(last.Spots, spots))
            {
                return last.Result;
            }
            var result = Task.FromResult<WalkGraph?>(BumpSpots.Blocking(plain, spots, BumpSpots.BlockRadius));
            spotted[(a, b)] = (props, spots, result);
            return result;
        }
    }
}

/// <summary>Routes that go round props (#2189) while <c>on</c> says so: planned with <c>aroundProps</c> (a planner over
/// <see cref="PropGraphs"/>), and when that finds none, because a prop's grown footprint covers the player or the
/// target or closes the way, with <c>plain</c> over the file's cells alone, so the props never cost a route.</summary>
public sealed class PropRoutePlanner(IRoutePlanner aroundProps, IRoutePlanner plain, Func<bool> on) : IRoutePlanner
{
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
        var around = aroundProps.Plan(mapId, start, target, avoid, floorKnown, floor);
        if (around.Outcome is RouteOutcome.Found or RouteOutcome.Loading)
        {
            return around with { Detail = around.Detail + " props" };
        }
        var cells = plain.Plan(mapId, start, target, avoid, floorKnown, floor);
        return cells with { Detail = cells.Detail + " props-none" };
    }
}
