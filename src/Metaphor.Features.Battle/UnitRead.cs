using Metaphor.Core.Battle;

namespace Metaphor.Features.Battle;

/// <summary>One unit's ailments and buffs as read now, for the lines that compare two reads, such as
/// <see cref="WearOffLines"/> and <see cref="StatChangeLines"/>: a party member or a listed enemy.</summary>
/// <param name="Key">Which unit: a member's unit number, or an enemy's record.</param>
/// <param name="Conditions">Its condition word, or null when unread.</param>
/// <param name="Buffs">Its buff stages and turns, or null when unread.</param>
/// <param name="Says">Names the unit before what is said of it: "Strohl attack up", "Second enemy, attack up".</param>
internal sealed record UnitRead(
    (bool Ally, long Id) Key, int? Conditions, UnitBuffs? Buffs, Func<string, string> Says)
{
    /// <summary>Whether the unit is knocked out, which clears every buff and ailment (<c>0x3e82f0</c>,
    /// docs/findings/battle-unit-buffs-and-debuffs-static.md).</summary>
    public bool KnockedOut => Conditions is { } bits && (bits & UnitStatusWords.KnockedOutBit) != 0;

    /// <summary>Every party member, then every enemy <paramref name="hits"/> lists, read now.</summary>
    public static IEnumerable<UnitRead> All(IBattleParty party, IBattleUnits units, HitLines hits)
    {
        foreach (var member in party.Members())
        {
            yield return new((true, member.Unit), member.Conditions, member.Buffs,
                rest => hits.MemberSays(member.Slot, member.Unit, rest));
        }
        foreach (var enemy in hits.AllEnemies())
        {
            yield return new((false, enemy.Target), units.Conditions(enemy.Target), units.Buffs(enemy.Target),
                rest => $"{enemy.Label}, {rest}");
        }
    }
}
