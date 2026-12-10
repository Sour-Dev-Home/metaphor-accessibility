namespace Metaphor.Core;

/// <summary>A change of story flags the dev-mode story jump asks for (#1919): the flags to turn on and off, and what to
/// do once the field frame has written them (true) or couldn't (false).</summary>
public sealed record StoryFlagChange(IReadOnlyList<int> On, IReadOnlyList<int> Off, Action<bool> Done);

/// <summary>One dword of the story flag table a change touches: its index (flag <c>&gt;&gt; 5</c>), the bits to set
/// and the bits to clear (bit <c>flag &amp; 31</c>), as the game's flag test <c>0x3b0ab0</c> reads them
/// (docs/findings/story-flags-and-quests-for-the-trail-static.md, game build 548ddc95…, Steam 18330018).</summary>
public readonly record struct StoryFlagWord(int Index, int Set, int Clear)
{
    /// <summary>The dword <paramref name="old"/> with this change made.</summary>
    public int Apply(int old) => (old | Set) & ~Clear;

    /// <summary>The words <paramref name="change"/> touches, by index; a flag both on and off is turned on.</summary>
    public static IReadOnlyList<StoryFlagWord> Of(StoryFlagChange change)
    {
        ArgumentNullException.ThrowIfNull(change);
        var words = new SortedDictionary<int, (int Set, int Clear)>();
        foreach (var flag in change.Off.Where(f => f >= 0))
        {
            var (set, clear) = words.GetValueOrDefault(flag >> 5);
            words[flag >> 5] = (set, clear | (1 << (flag & 31)));
        }
        foreach (var flag in change.On.Where(f => f >= 0))
        {
            var (set, clear) = words.GetValueOrDefault(flag >> 5);
            var bit = 1 << (flag & 31);
            words[flag >> 5] = (set | bit, clear & ~bit);
        }
        return [.. words.Select(w => new StoryFlagWord(w.Key, w.Value.Set, w.Value.Clear))];
    }
}

/// <summary>What the field frame hook takes from <see cref="StoryFlagWrites"/>: a port the recording decorates
/// (ADR 0035).</summary>
public interface IStoryFlagWrites
{
    /// <inheritdoc cref="StoryFlagWrites.Take"/>
    StoryFlagChange? Take();
}

/// <summary>The dev-mode story jump's one pending change (#1919), handed from the key that asks for it to the field's
/// frame, which writes it on the game's own thread before the field updates. Made only in dev mode (ADR 0034): it
/// refuses a request otherwise, and the composition provides it to the hooks only then.</summary>
public sealed class StoryFlagWrites : IStoryFlagWrites
{
    private readonly Lock gate = new();
    private readonly DevMode devMode;
    private StoryFlagChange? pending;

    /// <summary>Requests that go through only while <paramref name="devMode"/> is on.</summary>
    public StoryFlagWrites(DevMode devMode)
    {
        ArgumentNullException.ThrowIfNull(devMode);
        this.devMode = devMode;
    }

    /// <summary>Whether a change waits for the field's frame.</summary>
    public bool Pending
    {
        get
        {
            lock (gate)
            {
                return pending is not null;
            }
        }
    }

    /// <summary>Asks for <paramref name="change"/>, replacing any that hasn't been written yet (whose
    /// <see cref="StoryFlagChange.Done"/> is then never called); false, and nothing asked, without dev mode.</summary>
    public bool Request(StoryFlagChange change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (!devMode.IsOn)
        {
            return false;
        }
        lock (gate)
        {
            pending = change;
        }
        return true;
    }

    /// <summary>The waiting change, taken so it is written once; null when none waits.</summary>
    public StoryFlagChange? Take()
    {
        lock (gate)
        {
            var taken = pending;
            pending = null;
            return taken;
        }
    }
}
