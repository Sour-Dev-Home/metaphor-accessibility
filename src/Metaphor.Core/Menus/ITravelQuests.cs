namespace Metaphor.Core.Menus;

/// <summary>What a quest wants at a travel destination (#2242), in the order it is said.</summary>
public enum TravelQuestState
{
    HandIn,
    InProgress,
    Take,
}

/// <summary>Quest or bounty <paramref name="Quest"/> at a travel destination.</summary>
public sealed record TravelQuest(int Quest, TravelQuestState State);

/// <summary>Which quests a travel destination holds now (#2242).</summary>
public interface ITravelQuests
{
    /// <summary>The quests at the destination whose name's message label is <paramref name="nameLabel"/> (such as
    /// <c>Map_Grand_SPOT_NAME_07</c>), by state then number; empty for a label that is no destination's.</summary>
    IReadOnlyList<TravelQuest> At(string nameLabel);
}
