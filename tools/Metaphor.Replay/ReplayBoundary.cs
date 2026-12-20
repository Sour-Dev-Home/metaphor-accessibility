using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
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
    private readonly HashSet<string> filled = new(StringComparer.Ordinal);

    // The text last read back for each read, already looked through for lacked members: most reads repeat their value.
    private readonly Dictionary<string, string> lookedAt = new(StringComparer.Ordinal);

    [ThreadStatic]
    private static bool readingBack;

    /// <summary>Whether this thread is in <see cref="ReadBack"/>, whose exceptions are the recording's, not a feature's.
    /// </summary>
    internal static bool IsReadingBack
    {
        get => readingBack;
        private set => readingBack = value;
    }

    // The reads of the entry being handled not yet reached, in the recording's order, split where the live run spoke.
    private readonly Queue<IReadOnlyList<RecordEntry>> ahead = new();

    /// <summary>A read an older recording has none of, by name: the mod's own answer over the replay is given, and the
    /// read is still counted as one the recording lacks.</summary>
    public string? WorkedOut { get; init; }

    /// <summary>The shape of the recording's asks, so a member added since to a read's arguments doesn't hide its answer
    /// (#2100); null to take each ask as it is.</summary>
    public RecordedAsks? Asks { get; init; }

    /// <summary>The names of the reads another build's recording holds, valued or not; null, as for this build's own, to
    /// hold it to every read. A read named in none was added after it was made (#2309): one of a nullable value type is
    /// given null, as a member added since is (#2100), and told in <see cref="TakeFilled"/> as
    /// <c>the read Name, never made in the recording</c>. A read it holds but has no value for here still throws.</summary>
    public IReadOnlySet<string>? Recorded { get; init; }

    /// <summary>Takes the reads the next entry's handling made, in stretches split at each line the live run said: a
    /// value read after a line isn't there before it (#1991: the backend read "not speaking", the mod spoke, and it read
    /// "speaking"; a replay given the last value first held the line back and dropped it). The first stretch is taken now,
    /// each next one at <see cref="Spoke"/>. A read with no value until a later stretch gets its first one there, the
    /// others staying where they are.</summary>
    public void Arrange(IEnumerable<IReadOnlyList<RecordEntry>> stretches)
    {
        ArgumentNullException.ThrowIfNull(stretches);
        lock (gate)
        {
            foreach (var stretch in stretches)
            {
                ahead.Enqueue(stretch);
            }
            Next();
        }
    }

    /// <summary>The replayed mod said a line: the reads the live run made after its own are taken.</summary>
    public void Spoke()
    {
        lock (gate)
        {
            Next();
        }
    }

    /// <summary>The entry is handled: every read it has left is taken, said lines or not.</summary>
    public void Handled()
    {
        lock (gate)
        {
            while (Next())
            {
            }
        }
    }

    // Under the gate: the next stretch's reads, or false when none is left.
    private bool Next()
    {
        if (!ahead.TryDequeue(out var stretch))
        {
            return false;
        }
        foreach (var entry in stretch)
        {
            Set(entry);
        }
        return true;
    }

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

    /// <summary>The members the recording lacks that were taken as unread since the last call (#2100), each once, as
    /// <c>FieldUnit.Door in Field.Read</c>. The mod got the type's own value for an unread member, so what it did with
    /// it is unproven.</summary>
    public IReadOnlyList<string> TakeFilled()
    {
        lock (gate)
        {
            var taken = filled.Order(StringComparer.Ordinal).ToArray();
            filled.Clear();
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
        List<string> cut = [];
        var asked = args is null ? null : Asks?.Cut(name, args, cut) ?? args;
        var key = name + asked;
        string? json;
        var worked = false;
        lock (gate)
        {
            // A read the live run first made later in this entry is taken from there.
            if (!values.ContainsKey(key) && !unrecordable.Contains(key)
                && ahead.SelectMany(stretch => stretch).Where(entry => entry.Key == key).Take(1).ToList() is [var first])
            {
                Set(first);
            }
            // A value is JSON text, "null" included; no text at all is no value.
            if (!values.TryGetValue(key, out json) || json is null)
            {
                var read = unrecordable.Contains(key) ? key + " (recorded as unrecordable)" : key;
                if (name == WorkedOut)
                {
                    missing.Add(read + " (older recording: worked out, can be wrong)");
                    worked = true;
                }
                else if (Recorded is { } recorded && !recorded.Contains(name)
                    && Nullable.GetUnderlyingType(typeof(T)) is not null)
                {
                    filled.Add($"the read {name}, never made in the recording");
                    return default!;
                }
                else
                {
                    missing.Add(read);
                    throw new UnrecordedReadException("unrecorded read: " + read) { Read = read };
                }
            }
            else
            {
                filled.UnionWith(cut.Select(member => $"{member} in what {name} asks"));
            }
        }
        if (worked)
        {
            return live();
        }
        return ReadBack<T>(json!, key)!;
    }

    /// <summary>The recorded <paramref name="json"/> as <typeparamref name="T"/>. One that can't be read back, such as bytes
    /// the scrubber cut a piece from (#1991) or a value an older recording wrote without its state (#2008), is counted by
    /// <paramref name="name"/> as a read the recording lacks, and throws as one. So is one lacking a member added since
    /// whose type has no value for unread; a lacked member that has one is given it, and told in <see cref="TakeFilled"/>
    /// (#2100).</summary>
    public T? ReadBack<T>(string json, string name) => (T?)ReadBack(typeof(T), json, name);

    /// <summary><see cref="ReadBack{T}"/> for a <paramref name="type"/> known only as the replay runs.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "Whatever reading back throws, the recording lacks the value.")]
    public object? ReadBack(Type type, string json, string name)
    {
        ArgumentNullException.ThrowIfNull(json);
        ArgumentNullException.ThrowIfNull(name);
        IsReadingBack = true;
        try
        {
            var value = JsonSerializer.Deserialize(json, type, RecordJson.Options);
            if (Lacked(type, json, name) is { } lacked)
            {
                throw new JsonException($"made before {lacked} was recorded");
            }
            return value;
        }
        catch (Exception damaged)
        {
            var read = name + (damaged is JsonException { Path: null } lacks ? $" ({lacks.Message})"
                : (damaged as JsonException)?.Path is { Length: > 1 } path ? $" (can't be read back: {path})"
                : " (can't be read back)");
            lock (gate)
            {
                missing.Add(read);
            }
            throw new UnrecordedReadException("unrecorded read: " + read, damaged) { Read = read };
        }
        finally
        {
            IsReadingBack = false;
        }
    }

    /// <summary>Counts <paramref name="read"/> as one the recording lacks, and gives the exception to throw for it.</summary>
    internal UnrecordedReadException Lacks(string read)
    {
        lock (gate)
        {
            missing.Add(read);
        }
        return new UnrecordedReadException("unrecorded read: " + read) { Read = read };
    }

    // The first member json lacks that has no unread value, or null; the others are kept as filled in.
    private string? Lacked(Type type, string json, string name)
    {
        if (!json.Contains('{', StringComparison.Ordinal))
        {
            return null;
        }
        lock (gate)
        {
            if (lookedAt.TryGetValue(name, out var before) && ReferenceEquals(before, json))
            {
                return null;
            }
        }
        var lacked = LackedMembers.In(type, json);
        if (lacked.FirstOrDefault(member => !member.HasUnread).Name is { } unknown)
        {
            return unknown;
        }
        lock (gate)
        {
            lookedAt[name] = json;
            filled.UnionWith(lacked.Select(member => $"{member.Name} in {WithoutArguments(name)}"));
        }
        return null;
    }

    private static string WithoutArguments(string name) => name.Split('[', 2)[0];

    /// <inheritdoc/>
    public T ReadPrivate<T>(string name, string? args, Func<T> live, Func<T, T> standIn) => Read(name, args, live);
}
