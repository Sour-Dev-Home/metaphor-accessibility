using System.Globalization;
using Metaphor.Core.Battle;

namespace Metaphor.Features.Battle;

/// <summary>What a battle unit's ailments say, for the party member keys (#1719, #1734) and the enemy keys (#164): its
/// buffs and debuffs with their turns when given (<see cref="UnitBuffs.Says"/>), then each set condition bit but the
/// knock-out's (<see cref="KnockedOutBit"/>), low bit first, by the game's word or "condition n". Party and enemy units
/// share the record these come from (docs/findings/battle-enemy-unit-record-shares-the-party-layout-static.md).
/// </summary>
public static class UnitStatusWords
{
    /// <summary>The knock-out bit of the condition word, said by the HP rather than as an ailment.</summary>
    public const int KnockedOutBit = 0x80000;

    /// <summary>The words for <paramref name="conditions"/> and <paramref name="buffs"/>, joined by commas, or null for
    /// none or unread; <paramref name="name"/> gives a single bit's word, or null to say its number.</summary>
    public static string? Of(int? conditions, UnitBuffs? buffs, Func<int, string?> name)
    {
        ArgumentNullException.ThrowIfNull(name);
        IEnumerable<string> said = buffs?.Says() ?? [];
        if (conditions is { } bits && (bits & ~KnockedOutBit) != 0)
        {
            said = said.Concat(Enumerable.Range(0, 32)
                .Where(bit => (bits & ~KnockedOutBit & (1 << bit)) != 0)
                .Select(bit => name(1 << bit) ?? string.Create(CultureInfo.InvariantCulture, $"condition {bit}")));
        }
        var line = string.Join(", ", said);
        return line.Length == 0 ? null : line;
    }
}
