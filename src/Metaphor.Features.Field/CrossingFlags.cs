using Metaphor.Core.Input;
using Metaphor.Core.Navigation;

namespace Metaphor.Features.Field;

/// <summary>The story flags the action crossings wait for (#2054, <see cref="FieldLinks.CrossingFlags"/>), read on the
/// game's thread once per <see cref="IntervalMilliseconds"/> while <paramref name="on"/> says so and kept for the route
/// plans, which run off it and read no game memory (#2040). It polls on each keys read and takes no key.</summary>
[Metaphor.Core.Settings.FeatureSetting<FieldFeature>(FieldFeature.RouteCrossings)]
public sealed class CrossingFlags(
    Func<bool> on, Func<int, bool?> flag, Func<IReadOnlyList<int>> flags, Func<long> milliseconds)
    : IInputControls
{
    /// <summary>How often the flags are read: one turns on in a scene or a fight, which takes longer.</summary>
    public const long IntervalMilliseconds = 1000;

    // Replaced whole, so a plan reads one poll's flags.
    private volatile HashSet<int> set = [];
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
            (readAt, set) = (null, []);
            return;
        }
        var now = milliseconds();
        if (readAt is { } at && now - at < IntervalMilliseconds)
        {
            return;
        }
        readAt = now;
        set = [.. flags().Where(id => flag(id) is true)];
    }

    /// <summary>Whether a crossing that waits for <paramref name="id"/> (null for none) can be used: its flag was set
    /// when last read.</summary>
    public bool Usable(int? id) => id is not { } wanted || set.Contains(wanted);
}
