using Metaphor.Features.Field;

namespace Metaphor.FieldWalk;

/// <summary>A story whose one added effect marks a quest loop's goal reached (#2424): triggering thing
/// <paramref name="goalThing"/> on map <paramref name="goalMap"/>, by a walk-in or a confirm, sets <see cref="Flag"/>. The side
/// dungeons' quest steps set no flag the walk could judge by (their talks and doors set quest flags in no chain,
/// docs/findings/optional-side-dungeons-static.md), so the walk judges its legs by this one. Everything else is
/// <paramref name="story"/>'s.</summary>
public sealed class QuestGoalGraph(IFlagGraph story, int goalMap, string goalThing) : IFlagGraph
{
    /// <summary>The goal's flag: past every 16-bit number, the size the fake mission table stores a row's flag in
    /// (<see cref="FakeFieldGame"/>), so no row or story event names it.</summary>
    public const int Flag = 0x1_0000;

    /// <inheritdoc/>
    public IReadOnlyCollection<int> Start => story.Start;

    /// <inheritdoc/>
    public IReadOnlyList<FlagChange> Effects(int map, string thing, TriggerKind trigger, Func<int, bool> flags)
    {
        var changes = story.Effects(map, thing, trigger, flags);
        return map == goalMap && thing == goalThing && trigger != TriggerKind.Entry ? [.. changes, new FlagChange(Flag, true)] : changes;
    }

    /// <inheritdoc/>
    public bool Used(int map, string door, Func<int, bool> flags) => story.Used(map, door, flags);

    /// <inheritdoc/>
    public Arrival? PlacedOnEntry(int map, Func<int, bool> flags) => story.PlacedOnEntry(map, flags);

    /// <inheritdoc/>
    public MapCall? MovedOnEntry(int map, Func<int, bool> flags) => story.MovedOnEntry(map, flags);
}
