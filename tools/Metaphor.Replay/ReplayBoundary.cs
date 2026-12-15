using Metaphor.Core.Recording;

namespace Metaphor.Replay;

/// <summary>A read a replay can't answer: the recording has no value for it, or kept it as unrecordable. The read
/// throws this and never gets an invented value; the replay counts it and goes on (#1872, #1983).</summary>
public sealed class UnrecordedReadException : Exception
{
    public UnrecordedReadException()
    {
    }

    public UnrecordedReadException(string message)
        : base(message)
    {
    }

    public UnrecordedReadException(string message, Exception inner)
        : base(message, inner)
    {
    }

    /// <summary>The read and its arguments, as the recording names them.</summary>
    public string Read { get; init; } = "";
}

/// <summary>The read boundary in a replay (#1872, ADR 0035): each read answered from the values the recording holds
/// at this point, never from the game. A read with no value throws, and is kept for <see cref="TakeMissing"/>, since a
/// feature may catch the throw: the replayer takes them after each entry and counts them (#1983).</summary>
public sealed class ReplayBoundary : IReadBoundary
{
    private readonly Lock gate = new();
    private readonly Dictionary<string, string?> values = new(StringComparer.Ordinal);
    private readonly HashSet<string> unrecordable = new(StringComparer.Ordinal);

    private readonly List<string> missing = [];

    /// <summary>The reads that had no value since the last call, in the order they were asked, repeats included.
    /// </summary>
    public IReadOnlyList<string> TakeMissing()
    {
        lock (gate)
        {
            var taken = missing.ToArray();
            missing.Clear();
            return taken;
        }
    }

    /// <summary>Takes <paramref name="entry"/>'s value as its read's from now on.</summary>
    public void Set(RecordEntry entry)
    {
        lock (gate)
        {
            if (entry.Kind == RecordKind.Unrecordable)
            {
                unrecordable.Add(entry.Key);
                values.Remove(entry.Key);
            }
            else
            {
                unrecordable.Remove(entry.Key);
                values[entry.Key] = entry.Value;
            }
        }
    }

    /// <inheritdoc/>
    public T Read<T>(string name, string? args, Func<T> live)
    {
        var key = args is null ? name : name + args;
        string? json;
        lock (gate)
        {
            // A value is JSON text, "null" included; no text at all is no value.
            if (!values.TryGetValue(key, out json) || json is null)
            {
                var read = unrecordable.Contains(key) ? key + " (recorded as unrecordable)" : key;
                missing.Add(read);
                throw new UnrecordedReadException("unrecorded read: " + read) { Read = read };
            }
        }
        return RecordJson.Read<T>(json)!;
    }

    /// <inheritdoc/>
    public T ReadPrivate<T>(string name, string? args, Func<T> live, Func<T, T> standIn) => Read(name, args, live);
}
