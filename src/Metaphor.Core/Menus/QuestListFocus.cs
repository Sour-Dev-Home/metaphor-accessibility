namespace Metaphor.Core.Menus;

/// <summary>The quest the game's quest list highlights (#2240): its number, <c>data/quests/quests.json</c>'s id, and its
/// name in the game's own text, or null when that isn't known.</summary>
/// <param name="Quest">The quest's number.</param>
/// <param name="Name">Its name as the list fetched it, cleaned for speech; null when unknown.</param>
public readonly record struct FocusedQuest(int Quest, string? Name);

/// <summary>The quest list's highlighted row (#2240), for the field's "follow this quest" key: the menus module provides
/// it, the field module asks it on each press.</summary>
public interface IQuestListFocus
{
    /// <summary>The highlighted quest while the quest list is open and its row is known, else null.</summary>
    FocusedQuest? Focused();

    /// <summary>Says <paramref name="text"/>, a key's answer about the highlighted quest, through the menus' speech: the
    /// list speaks on its own screen, the field module never does there (rule 19).</summary>
    void Answer(string text);
}
