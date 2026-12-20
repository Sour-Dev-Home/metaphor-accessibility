using Metaphor.Core.Input;
using Metaphor.Core.Navigation;

namespace Metaphor.Features.Field;

/// <summary>The story flags the action crossings wait for (#2054, <see cref="FieldLinks.CrossingFlags"/>), read on the
/// game's thread once per <see cref="IntervalMilliseconds"/> while <paramref name="on"/> says so and kept for the route
/// plans, which run off it and read no game memory (#2040). It polls on each keys read and takes no key.</summary>
[Metaphor.Core.Settings.FeatureSetting<WalkFeature>(WalkFeature.RouteCrossings)]
public sealed class CrossingFlags(
    Func<bool> on, Func<int, bool?> flag, Func<IReadOnlyList<int>> flags, Func<long> milliseconds, Func<bool>? ladders = null)
    : IInputControls
{
    /// <summary>How often the flags are read: one turns on in a scene or a fight, which takes longer.</summary>
    public const long IntervalMilliseconds = 1000;

    // Replaced whole, so a plan reads one poll's flags: those read set and those read off.
    private volatile Read read = new([], []);
    private long? readAt;

    /// <inheritdoc/>
    public int Pad(int pad, int buttons, bool made) => buttons;

    /// <inheritdoc/>
    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        Poll();
        return keys;
    }

    /// <summary>Reads the flags when due; none is set while off.</summary>
    public void Poll()
    {
        if (!on())
        {
            (readAt, read) = (null, new([], []));
            return;
        }
        var now = milliseconds();
        if (readAt is { } at && now - at < IntervalMilliseconds)
        {
            return;
        }
        readAt = now;
        var values = flags().Select(id => (Id: id, Set: flag(id))).ToList();
        read = new([.. values.Where(f => f.Set is true).Select(f => f.Id)], [.. values.Where(f => f.Set is false).Select(f => f.Id)]);
    }

    /// <summary>Whether a crossing that waits for <paramref name="id"/> (null for none) can be used: its flag was set
    /// when last read.</summary>
    public bool Usable(int? id) => id is not { } wanted || read.Set.Contains(wanted);

    /// <summary>Whether <paramref name="id"/>, a flag that shuts a ladder (#2224, <see cref="ActionCrossing.Shut"/>), read
    /// off when last read: one unread, or not read while off, counts as on, so the ladder isn't used.</summary>
    public bool Off(int id) => read.Unset.Contains(id);

    /// <summary>Whether a ladder shut by <paramref name="shut"/> (null for none) can be used, for
    /// <see cref="NavRoutePlanner"/>: only while the constructor's <c>ladders</c> says so (<c>field.routeLadders</c>,
    /// #2224; never when omitted) and that flag reads <see cref="Off"/>.</summary>
    public bool Ladders(int? shut) => ladders?.Invoke() is true && (shut is not { } id || Off(id));

    private sealed record Read(HashSet<int> Set, HashSet<int> Unset);
}
