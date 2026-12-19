namespace Metaphor.Core.Menus;

/// <summary>The field's answer to "where is this person now" (#2246), asked on the details key of the Followers list
/// and the quest list; the field module provides it. Each answer is a short line, or null when the data can't tell.
/// </summary>
public interface IPeopleWhereNow
{
    /// <summary>Where follower <paramref name="follower"/> (a follower ID, as <see cref="FollowerRanks"/> numbers them)
    /// stands now, or null.</summary>
    string? Follower(int follower);

    /// <summary>Where quest <paramref name="quest"/>'s giver stands now, or null.</summary>
    string? QuestGiver(int quest);

    /// <summary>Starts reading the data off the caller's thread, so the first press doesn't wait for it.</summary>
    void Warm();
}
