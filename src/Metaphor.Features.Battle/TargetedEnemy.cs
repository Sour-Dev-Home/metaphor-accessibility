using Metaphor.Core.Battle;

namespace Metaphor.Features.Battle;

/// <summary>The enemy the battle's target cursor is on (#253): the last slot the cursor hook reported in this battle,
/// mapped to the battle's enemy list by <see cref="BattleTargetSlot"/>, or the last target said by name
/// (<see cref="Named"/>, #1725), whichever came later. Each move to another slot counts, so the enemy
/// HP keys can start again from the target after the cursor moves. A slot from an earlier battle counts as none.
/// </summary>
public sealed class TargetedEnemy(HitLines hits) : IBattleTargetObserver
{
    private readonly Lock gate = new();
    private int? slot;
    private long? named;
    private long battle;
    private long moves;

    /// <summary>Told each report after this has noted it, such as the target line (#253); none when null. The cursor
    /// hook has one observer, so the battle's others hang off this one.</summary>
    public IBattleTargetObserver? Then { get; init; }

    public void Focused(long cursor, int slot)
    {
        var now = hits.Battle;
        lock (gate)
        {
            if (this.slot != slot || named is not null || battle != now)
            {
                this.slot = slot;
                named = null;
                battle = now;
                moves++;
            }
        }
        Then?.Focused(cursor, slot);
    }

    /// <summary>The target the mod said by name (#1725, <see cref="TargetNames.Targeted"/>): its zero-based place in
    /// the hit lines' order as it stood then, kept as that enemy's record so a later re-sort (#1447) still finds it.
    /// The maintainer's by-ear run 5 of 2026-12-06 heard those lines with no cursor hook report, so either source sets
    /// the target, the later one standing; that the place is the target's is <c>[NEEDS VERIFICATION]</c> by ear, as
    /// for <see cref="TargetNames.UnitPosition"/>.</summary>
    public void Named(int index)
    {
        var now = hits.Battle;
        var enemies = hits.AllEnemies();
        if (index < 0 || index >= enemies.Count)
        {
            return;
        }
        var record = enemies[index].Target;
        lock (gate)
        {
            if (named != record || battle != now)
            {
                named = record;
                slot = null;
                battle = now;
                moves++;
            }
        }
    }

    /// <summary>The targeted enemy's index among <paramref name="enemies"/> (this battle's list) and the count of
    /// moves so far, or null when neither the cursor nor a target said by name has been on one of them this battle.
    /// </summary>
    public (int Index, long Moves)? In(int enemies)
    {
        var now = hits.Battle;
        int at;
        long moved;
        long? record;
        lock (gate)
        {
            if (battle != now)
            {
                return null;
            }
            (record, moved) = (named, moves);
            at = slot ?? -1;
        }
        // Both asked outside this gate, as the hit lines take their own.
        if (record is { } said)
        {
            var list = hits.AllEnemies();
            for (var i = 0; i < list.Count && i < enemies; i++)
            {
                if (list[i].Target == said)
                {
                    return (i, moved);
                }
            }
            return null;
        }
        if (at < 0)
        {
            return null;
        }
        // The slot is a list index; where it stands in the hit lines' order, left to right with the screen order on
        // (#1447).
        return BattleTargetSlot.EnemyIndex(at, enemies) is not null && hits.PlaceAtSlot(at) is { } index &&
            index >= 0 && index < enemies
            ? (index, moved)
            : null;
    }
}
