using Metaphor.Core.Battle;

namespace Metaphor.Features.Battle;

/// <summary>The enemies a battle knows and their order, for <see cref="HitLines"/>.</summary>
public sealed partial class HitLines
{
    /// <summary>The enemies this battle has hit, in the order first hit (left to right with
    /// <see cref="ScreenOrderOn"/>): for the status and details keys.</summary>
    public IReadOnlyList<KnownEnemy> KnownEnemies()
    {
        lock (gate)
        {
            return [.. Ordered().Where(enemyHp.ContainsKey)
                .Select(enemy => new KnownEnemy(EnemyLabel(enemy), enemyHp[enemy].Hp, enemyHp[enemy].HpMax, enemy))];
        }
    }

    /// <summary>Every enemy this battle knows, hit or not, in its order (the list's with <see cref="ListOn"/>, left to
    /// right on screen with <see cref="ScreenOrderOn"/>), each with the HP its last hit left, null before one (#750).
    /// </summary>
    public IReadOnlyList<ListedEnemy> AllEnemies()
    {
        lock (gate)
        {
            return [.. Ordered().Select(enemy => enemyHp.TryGetValue(enemy, out var hp)
                ? new ListedEnemy(EnemyLabel(enemy), enemy, hp.Hp, hp.HpMax)
                : new ListedEnemy(EnemyLabel(enemy), enemy, null, null))];
        }
    }

    /// <summary>The name the target cursor gave the enemy whose record is <paramref name="enemy"/> this battle, or null
    /// when it gave none, or another enemy of the battle shares it (<see cref="EnemyNames.NameOf"/>).</summary>
    public string? NameOf(long enemy) => enemyNames.NameOf(enemy);

    /// <summary>Where the enemy at target cursor <paramref name="slot"/> stands in <see cref="AllEnemies"/> (#1447):
    /// the slot is a list index (<see cref="BattleTargetSlot"/>), so with the screen order the two differ. Null when
    /// the slot is past the list.</summary>
    public int? PlaceAtSlot(int slot)
    {
        lock (gate)
        {
            return BattleTargetSlot.EnemyIndex(slot, enemies.Count) is { } index ? OrderOf(enemies[index]) : null;
        }
    }

    /// <summary>Whether enemies are numbered left to right on screen (#1447, <see cref="BattleFeature.BattleScreenOrder"/>)
    /// when the enemy list brought their places; the list order stands otherwise. Off when unset.</summary>
    public Func<bool> ScreenOrderOn { get; init; } = () => false;

    // Called under the gate: the enemies left to right with ScreenOrderOn and places read, any without one after them
    // in list order; else the list's own order.
    private List<long> Ordered() => screenPlaces.Count > 0 && ScreenOrderOn()
        ? [.. enemies.OrderBy(enemy => screenPlaces.TryGetValue(enemy, out var place) ? place : int.MaxValue)]
        : enemies;

    // Called under the gate: whether the battle is won (#1668), every enemy of the enemy list at 0 HP after a hit. Only
    // the list knows the enemies not hit yet, so without one (ListOn off, or no list this battle) it is never.
    private bool EveryEnemyDefeated() => ListOn() && listBattle == battle && enemies.Count > 0 &&
        enemies.TrueForAll(enemy => enemyHp.TryGetValue(enemy, out var hp) && hp.Hp == 0);

    // Called under the gate: the enemy's zero-based number, -1 when unknown.
    private int OrderOf(long enemy) => Ordered().IndexOf(enemy);

    /// <summary>Whether this battle has hit an enemy it still remembers.</summary>
    public bool RemembersEnemies
    {
        get
        {
            lock (gate)
            {
                return enemies.Count > 0;
            }
        }
    }

    /// <summary>The battle is over (#750): its enemies are forgotten, so the next battle numbers its own from the
    /// first. The last action's line is said first, while its enemies are still named.</summary>
    public void BattleOver()
    {
        Actions.Ended();
        lock (gate)
        {
            enemies.Clear();
            enemyHp.Clear();
            screenPlaces.Clear();
            battle++;
        }
    }

    /// <summary>Which battle the known enemies belong to: a number that changes each time a battle's enemies are
    /// forgotten, so a key that remembers an enemy (#767) can tell a record address reused by the next battle.
    /// </summary>
    public long Battle
    {
        get
        {
            lock (gate)
            {
                return battle;
            }
        }
    }
}
