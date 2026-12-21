using System.Runtime.CompilerServices;

namespace Metaphor.Core.Navigation;

/// <summary>Maps' walk graphs with their jump-off spots blocked (#2394): each made once from the graph <c>load</c> gives
/// (as <see cref="NavMeshSource.Load"/>), with <c>jumpOffs</c>' boxes (as <see cref="FieldLinks.JumpOffs"/>) grown by the
/// file's agent radius, so no route steps into a volume the game jumps the player off the ledge from (map 223's
/// <c>o_j</c> spots; docs/findings/field-action-spot-kind-6-jumps-on-entry-static.md, game build 548ddc95). The margin is
/// the agent's radius, as for props (<see cref="PropGraphs"/>): the game tests the player against the volume, and a
/// body that size may reach it from a cell centre. Always on, since walking in is not a taste but a fall; the
/// <c>j</c> spots, which land on a walkable area, stay open.</summary>
public sealed class JumpOffGraphs(Func<int, int, Task<WalkGraph?>?> load, Func<int, int, IReadOnlyList<GroundBox>> jumpOffs)
{
    private readonly ConditionalWeakTable<Task<WalkGraph?>, Task<WalkGraph?>> made = [];

    /// <summary>Map file <c>f_&lt;a&gt;_&lt;b&gt;</c>'s graph with its jump-off spots blocked, in the shape of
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
            ? PropFootprints.Blocking(graph, jumpOffs(a, b), graph.File.WalkableRadius)
            : null));
    }
}
