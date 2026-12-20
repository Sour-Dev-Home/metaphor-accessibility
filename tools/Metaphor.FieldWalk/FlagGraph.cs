using Metaphor.Features.Field;

namespace Metaphor.FieldWalk;

/// <summary>How the player sets off a thing's story effects.</summary>
public enum TriggerKind
{
    /// <summary>By walking into it.</summary>
    WalkIn,

    /// <summary>By pressing the game's confirm on it.</summary>
    Interact,

    /// <summary>By arriving on its map (the thing id is <see cref="FakeFieldGame.EntryThing"/>).</summary>
    Entry,
}

/// <summary>One story flag set or cleared.</summary>
public sealed record FlagChange(int Flag, bool Set);

/// <summary>The story flags' effects a virtual walk applies (#1871): what each thing on each map sets or clears when
/// the player triggers it, and the flags a new walk starts with. In memory for now; the flag graph of #1870 fills one
/// from its event records once their format is final.</summary>
public interface IFlagGraph
{
    /// <summary>The flags set at the walk's start.</summary>
    IReadOnlyCollection<int> Start { get; }

    /// <summary>What triggering <paramref name="thing"/> on map <paramref name="map"/> by <paramref name="trigger"/>
    /// changes, while the flags read as <paramref name="flags"/> says; empty for nothing.</summary>
    IReadOnlyList<FlagChange> Effects(int map, string thing, TriggerKind trigger, Func<int, bool> flags);

    /// <summary>Whether confirming on door <paramref name="door"/> of map <paramref name="map"/> has already had its
    /// effects, as the <paramref name="flags"/> say, so the door stands open; false unless the graph knows.</summary>
    bool Used(int map, string door, Func<int, bool> flags) => false;

    /// <summary>Where map <paramref name="map"/>'s entry script sets the player down on arrival while the flags read as
    /// <paramref name="flags"/> says (<see cref="EntryPlacement"/>), or null to stay at the arrival.</summary>
    Arrival? PlacedOnEntry(int map, Func<int, bool> flags) => null;

    /// <summary>The map and arrival position map <paramref name="map"/>'s entry script loads on arrival while the flags
    /// read as <paramref name="flags"/> says (#2377: map 568's moves the player to map 566), or null to stay.</summary>
    MapCall? MovedOnEntry(int map, Func<int, bool> flags) => null;
}

/// <summary>One event's record: on <paramref name="Map"/>'s <paramref name="Thing"/>, by <paramref name="Trigger"/>,
/// while every flag of <paramref name="Requires"/> is set, apply <paramref name="Changes"/>.</summary>
public sealed record FlagEvent(
    int Map, string Thing, TriggerKind Trigger, IReadOnlyList<FlagChange> Changes, IReadOnlyList<int>? Requires = null);

/// <summary>A flag graph held in memory, for hand-built test maps.</summary>
public sealed class InMemoryFlagGraph(IReadOnlyCollection<int> start, params FlagEvent[] events) : IFlagGraph
{
    /// <summary>No flags and no events.</summary>
    public static InMemoryFlagGraph Empty { get; } = new([]);

    public IReadOnlyCollection<int> Start { get; } = start;

    public IReadOnlyList<FlagChange> Effects(int map, string thing, TriggerKind trigger, Func<int, bool> flags) =>
        [.. events
            .Where(e => e.Map == map && e.Thing == thing && e.Trigger == trigger && (e.Requires ?? []).All(flags))
            .SelectMany(e => e.Changes)];
}
