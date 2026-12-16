using System.Runtime.ExceptionServices;

namespace Metaphor.Replay;

/// <summary>The exceptions thrown on the replay's thread that aren't about a read the recording lacks (#1991). The mod's
/// events guard each observer and log nothing in a replay, so a feature's fault is seen only as it is thrown. A file that isn't there is an answer
/// features handle, and <see cref="ReplayInputs"/> reports missing data itself, so file errors don't count.</summary>
internal sealed class ReplayFaults : IDisposable
{
    private readonly int thread = Environment.CurrentManagedThreadId;
    private readonly Dictionary<string, UnmatchedRead> found = new(StringComparer.Ordinal);

    // One exception rethrown on its way up is raised each time.
    private Exception? last;

    public ReplayFaults() => AppDomain.CurrentDomain.FirstChanceException += Thrown;

    /// <summary>The entry being handled.</summary>
    public int At { get; set; }

    /// <summary>Each fault by its type and the method that threw it.</summary>
    public IReadOnlyList<UnmatchedRead> Found => [.. found.Values];

    public void Dispose() => AppDomain.CurrentDomain.FirstChanceException -= Thrown;

    private void Thrown(object? sender, FirstChanceExceptionEventArgs thrown)
    {
        if (Environment.CurrentManagedThreadId != thread || ReferenceEquals(last, thrown.Exception)
            || thrown.Exception is IOException || ReplayBoundary.IsReadingBack
            || Replayer.IsFromAMissingRead(thrown.Exception))
        {
            return;
        }
        last = thrown.Exception;
        var method = thrown.Exception.TargetSite;
        var name = $"{thrown.Exception.GetType().Name} in {method?.DeclaringType?.Name}.{method?.Name}";
        found[name] = found.TryGetValue(name, out var before)
            ? before with { Count = before.Count + 1 }
            : new(name, At, 1);
    }
}
