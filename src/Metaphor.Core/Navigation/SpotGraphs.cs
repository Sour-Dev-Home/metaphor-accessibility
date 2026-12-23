using System.Numerics;

namespace Metaphor.Core.Navigation;

/// <summary>Maps' walk graphs with the spots <c>spots</c> gives for a file blocked (#2462: where the player pushed and
/// didn't move, for the area visit), each by the file's agent radius (<see cref="NavMeshFile.WalkableRadius"/>, or
/// <see cref="NavRoutePlanner.AvoidRadius"/> when it gives none), in the shape of <see cref="NavMeshSource.Load"/>. A file
/// with no spots gives <c>load</c>'s own graph, so with none nothing downstream changes; one with spots is made again
/// only when its spots' list (a new one per change) or its graph is another. Safe from any thread.</summary>
public sealed class SpotGraphs(Func<int, int, Task<WalkGraph?>?> load, Func<int, int, IReadOnlyList<Vector3>> spots)
{
    private readonly Lock gate = new();
    private readonly Dictionary<(int, int), (Task<WalkGraph?> Base, IReadOnlyList<Vector3> Spots, Task<WalkGraph?> Result)> made = [];

    /// <summary>Map file <c>f_&lt;a&gt;_&lt;b&gt;</c>'s graph with its spots blocked.</summary>
    public Task<WalkGraph?>? Load(int a, int b)
    {
        var read = load(a, b);
        var blocked = spots(a, b);
        if (blocked.Count == 0 || read is not { IsCompletedSuccessfully: true, Result: { } graph })
        {
            return read;
        }
        lock (gate)
        {
            if (made.TryGetValue((a, b), out var last) && ReferenceEquals(last.Base, read) && ReferenceEquals(last.Spots, blocked))
            {
                return last.Result;
            }
            var radius = graph.File.WalkableRadius > 0 ? graph.File.WalkableRadius : NavRoutePlanner.AvoidRadius;
            var result = Task.FromResult<WalkGraph?>(BumpSpots.Blocking(graph, blocked, radius));
            made[(a, b)] = (read, blocked, result);
            return result;
        }
    }
}
