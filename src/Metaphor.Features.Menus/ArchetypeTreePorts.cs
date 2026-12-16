namespace Metaphor.Features.Menus;

/// <summary>What the archetype tree hook calls on <see cref="ArchetypeTreeList"/>: a port the recording decorates
/// (#1872).</summary>
public interface IArchetypeTreeList
{
    /// <inheritdoc cref="ArchetypeTreeList.Frame"/>
    void Frame(IArchetypeTreeView view);
}

/// <summary>What the tree's frames last showed (#1995), for <see cref="ArchetypeTreeFocus"/>, the list on or off.
/// </summary>
public interface IArchetypeTreeShown
{
    /// <summary>Whether the tree has shown a frame in the last <see cref="ArchetypeTreeList.UpMilliseconds"/>.</summary>
    bool IsShown { get; }

    /// <summary>Whether the last frame took the cursor's input; false once the frames stop.</summary>
    bool TakesInput { get; }

    /// <summary>The character whose tree the last frame showed; null when unread or once the frames stop.</summary>
    int? Character { get; }
}

/// <summary>What the list needs from the tree's focus speech (<see cref="ArchetypeTreeFocus"/>).</summary>
public interface IArchetypeNodeSpeech
{
    /// <summary>Class id <paramref name="id"/>'s name and its place, line and rank in it, for the order; null when it
    /// isn't a used archetype.</summary>
    ArchetypeNodeName? Name(int id);

    /// <summary>Class id <paramref name="id"/> as the tree says it: its name and the rank the character has earned in it,
    /// or "not studied" (#1995); null when it isn't a used archetype.</summary>
    string? Line(int id);

    /// <summary>The list's step says archetype <paramref name="id"/>: its next focus isn't said, and with
    /// <paramref name="others"/> (while the cursor is on its way) no other either; null clears it.</summary>
    void Quiet(int? id, bool others);

    /// <summary>Whether the details say a MAG cost, so the list asks the game for the focused archetype's (#933).
    /// </summary>
    bool WantsCost { get; }

    /// <summary>The MAG studying archetype <paramref name="id"/> costs as the tree shows it, from the game; null when
    /// the game's cost function can't be called.</summary>
    void GameCost(int id, int? mag);
}
