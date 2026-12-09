using Metaphor.Core.Battle;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Battle;

/// <summary>An enemy's buffs, debuffs and ailments now (#164), for the enemy keys and the look key
/// (<see cref="BattleEnemyHp.Conditions"/>): read from its unit record (<see cref="IBattleUnits.Conditions"/>,
/// <see cref="IBattleUnits.Buffs"/>) as each key is pressed, and worded as the party member keys word a member's
/// (<see cref="UnitStatusWords"/>), "Defence down, 2 turns, Poison". Party members and enemies share the record's layout
/// on build 548ddc95… (docs/findings/battle-enemy-unit-record-shares-the-party-layout-static.md); that the words match
/// what the game shows for an enemy is <c>[NEEDS VERIFICATION]</c> by ear.</summary>
[FeatureSetting<BattleFeature>(BattleFeature.BattleEnemyConditions)]
public sealed class EnemyStatus(IBattleUnits units, Func<int, string?> name)
{
    /// <summary>Whether it says anything (<see cref="BattleFeature.BattleEnemyConditions"/>); off when unset.</summary>
    public Func<bool> On { get; init; } = () => false;

    /// <summary>What <paramref name="enemy"/> has now, or null when off, unread or nothing.</summary>
    public string? Says(ListedEnemy enemy)
    {
        ArgumentNullException.ThrowIfNull(enemy);
        return On() ? UnitStatusWords.Of(units.Conditions(enemy.Target), units.Buffs(enemy.Target), name) : null;
    }
}
