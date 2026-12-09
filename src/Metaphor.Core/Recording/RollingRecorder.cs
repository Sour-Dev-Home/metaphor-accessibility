namespace Metaphor.Core.Recording;

/// <summary>Dev mode's recorder (#1872, ADR 0035): the last <c>window</c> of entries, or every entry for a full-scene
/// recording, capped in size. An entry that leaves the window is dropped, except that the header, settings, message
/// files and reads fold into the kept state, by key, so a replay of the window starts from what the mod knew at its
/// start. Reads are written only when their value changes. Thread-safe: hooks call it from the game's threads.
/// </summary>
public sealed class RollingRecorder : IRecorder
{
    /// <summary>Dev mode's window: the last three minutes (#1872).</summary>
    public static readonly TimeSpan RollingWindow = TimeSpan.FromMinutes(3);

    /// <summary>The window's cap, in characters: about 64 MB in memory.</summary>
    public const long DefaultWindowCap = 32L * 1024 * 1024;

    /// <summary>The kept state's cap, in characters: about 32 MB in memory.</summary>
    public const long DefaultKeptCap = 16L * 1024 * 1024;

    // A read's last value is remembered for this many keys; past it the memory starts afresh, which only writes more.
    private const int LastValueKeys = 50_000;

    private readonly Lock gate = new();
    private readonly Func<long> clock;
    private readonly long? windowMilliseconds;
    private readonly long windowCap;
    private readonly long keptCap;
    private readonly Queue<RecordEntry> window = new();
    private readonly Dictionary<string, RecordEntry> kept = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string?> lastValue = new(StringComparer.Ordinal);
    private long windowSize;
    private long keptSize;

    /// <param name="clock">Milliseconds since the mod started.</param>
    /// <param name="window">How far back the window reaches, or null to keep every entry (a full-scene recording).
    /// </param>
    /// <param name="windowCap">The window's cap in characters; the oldest entries leave first.</param>
    /// <param name="keptCap">The kept state's cap in characters; a key that doesn't fit is dropped, so a replay
    /// stops on it rather than reading a stale value.</param>
    public RollingRecorder(
        Func<long> clock, TimeSpan? window, long windowCap = DefaultWindowCap, long keptCap = DefaultKeptCap)
    {
        ArgumentNullException.ThrowIfNull(clock);
        this.clock = clock;
        windowMilliseconds = window is { } span ? (long)span.TotalMilliseconds : null;
        this.windowCap = windowCap;
        this.keptCap = keptCap;
    }

    /// <inheritdoc/>
    public bool IsOn => true;

    /// <summary>How many entries the window holds now.</summary>
    public int WindowCount
    {
        get
        {
            lock (gate)
            {
                return window.Count;
            }
        }
    }

    /// <summary>The characters held now, window and kept state together.</summary>
    public long Size
    {
        get
        {
            lock (gate)
            {
                return windowSize + keptSize;
            }
        }
    }

    /// <inheritdoc/>
    public void Add(RecordKind kind, string name, string? args, string? value)
    {
        ArgumentNullException.ThrowIfNull(name);
        var now = clock();
        var entry = new RecordEntry(now, kind, name, args, value);
        lock (gate)
        {
            if (kind == RecordKind.Read)
            {
                var key = entry.Key;
                if (lastValue.TryGetValue(key, out var last) && string.Equals(last, value, StringComparison.Ordinal))
                {
                    return;
                }
                if (lastValue.Count >= LastValueKeys)
                {
                    lastValue.Clear();
                }
                lastValue[key] = value;
            }
            window.Enqueue(entry);
            windowSize += entry.Size;
            Trim(now);
        }
    }

    /// <inheritdoc/>
    public IReadOnlyList<RecordEntry> Snapshot()
    {
        lock (gate)
        {
            return [.. kept.Values.OrderBy(entry => entry.Milliseconds), .. window];
        }
    }

    private void Trim(long now)
    {
        while (window.TryPeek(out var oldest)
            && (windowSize > windowCap || (windowMilliseconds is { } span && oldest.Milliseconds < now - span)))
        {
            window.Dequeue();
            windowSize -= oldest.Size;
            Fold(oldest);
        }
    }

    private void Fold(RecordEntry entry)
    {
        if (entry.Kind is not (RecordKind.Header or RecordKind.Settings or RecordKind.File or RecordKind.Read))
        {
            return;
        }
        var key = entry.Kind + ":" + entry.Key;
        if (kept.Remove(key, out var before))
        {
            keptSize -= before.Size;
        }
        if (keptSize + entry.Size <= keptCap)
        {
            kept[key] = entry;
            keptSize += entry.Size;
        }
    }
}
