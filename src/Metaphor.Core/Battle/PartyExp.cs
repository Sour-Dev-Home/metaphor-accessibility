namespace Metaphor.Core.Battle;

/// <summary>A party unit's EXP (#1092): its character EXP, the <c>int</c> at unit <see cref="CharacterOffset"/>, and
/// its current archetype slot's index and EXP (<see cref="ArchetypeRank.CurrentExp"/>), null when unread.</summary>
/// <remarks>Build 548ddc95… (Steam build 18330018): a 2026-12-01 Debug capture saw a won battle raise
/// <c>+0x24</c> by the results screen's EXP, and each member's current slot's EXP by its archetype EXP, in six units
/// (docs/raw-sources/battle-exp-capture-by-ear-2026-12-01.md, docs/findings/battle-results-rewards-static.md).</remarks>
public readonly record struct UnitExp(int Character, int? Slot, int? Archetype)
{
    /// <summary>The character EXP's offset in the unit.</summary>
    public const int CharacterOffset = 0x24;

    /// <summary>A unit's EXP from its <paramref name="character"/> EXP and its <paramref name="archetypes"/> bytes from
    /// <see cref="ArchetypeRank.Offset"/>, which may be unread.</summary>
    public static UnitExp From(int character, ReadOnlySpan<byte> archetypes) =>
        ArchetypeRank.CurrentExp(archetypes) is var (slot, exp)
            ? new UnitExp(character, slot, exp)
            : new UnitExp(character, null, null);
}

/// <summary>Reads the party units' EXP as the game data block holds it (#1092).</summary>
public interface IPartyExp
{
    /// <summary>The highest unit number read; units run from 1.</summary>
    int LastUnit { get; }

    /// <summary>Unit <paramref name="unit"/>'s EXP, or null when unreadable.</summary>
    UnitExp? Read(int unit);
}

/// <summary>A won battle's awarded EXP from the party units' EXP before and after it (#1092).</summary>
public static class PartyExp
{
    /// <summary>Every readable unit's EXP, by unit number.</summary>
    public static Dictionary<int, UnitExp> Read(IPartyExp party)
    {
        ArgumentNullException.ThrowIfNull(party);
        var units = new Dictionary<int, UnitExp>();
        for (var unit = 1; unit <= party.LastUnit; unit++)
        {
            if (party.Read(unit) is { } exp)
            {
                units[unit] = exp;
            }
        }
        return units;
    }

    /// <summary>The EXP and archetype EXP awarded between <paramref name="before"/> and <paramref name="after"/>: the
    /// largest rise in any unit read both times, since every member gains the screen's one number and one who gains
    /// none (at a cap, say) shouldn't lower it. An archetype's rise counts only in the same slot both times.</summary>
    public static (int Exp, int ArchetypeExp) Awarded(
        IReadOnlyDictionary<int, UnitExp> before, IReadOnlyDictionary<int, UnitExp> after)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);
        var (exp, archetypeExp) = (0, 0);
        foreach (var (unit, now) in after)
        {
            if (!before.TryGetValue(unit, out var then))
            {
                continue;
            }
            exp = Math.Max(exp, now.Character - then.Character);
            if (now.Slot is { } slot && slot == then.Slot && now.Archetype - then.Archetype is { } rise)
            {
                archetypeExp = Math.Max(archetypeExp, rise);
            }
        }
        return (exp, archetypeExp);
    }
}
