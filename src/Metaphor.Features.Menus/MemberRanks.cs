using Metaphor.Core;

namespace Metaphor.Features.Menus;

/// <summary>A party member's archetype rank by the name a menu row says (#935). Nothing pins which unit an Equipment
/// character row is, so the row's name is matched to the unit whose character goes by it: unit <c>n</c> is character
/// <c>n</c>, as <c>CharaGetEquip</c> passes its character to the unit getter <c>0x3b0eb0</c>
/// (docs/findings/menu-values-party-unit-static.md). A name no unit or two units go by gives no rank, so a wrong match
/// says nothing rather than another member's rank. The protagonist's row says the name he was given, not his
/// character's, so it reads unit 1: the 2026-11-29 capture found the six other members at units 2 to 6 and 8
/// (docs/findings/archetype-rank-slot-and-max-static.md). <c>[NEEDS VERIFICATION]</c> by ear.</summary>
public sealed class MemberRanks(IUnitArchetypes units, Func<int, string?> nameOf)
{
    /// <summary>The protagonist's unit.</summary>
    public const int ProtagonistUnit = 1;

    /// <summary>The protagonist's rank, or null when unknown.</summary>
    public int? OfProtagonist() => units.Read(ProtagonistUnit) is { } bytes ? ArchetypeRank.Of(bytes) : null;

    /// <summary>The rank of the member who goes by <paramref name="name"/>, or null when unknown.</summary>
    public int? Of(string name) =>
        UnitOf(name) is { } match && units.Read(match) is { } bytes ? ArchetypeRank.Of(bytes) : null;

    /// <summary>The unit of the member who goes by <paramref name="name"/>, or null when no unit or two go by it
    /// (#159).</summary>
    public int? UnitOf(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        int? found = null;
        for (var unit = 1; unit <= units.LastUnit; unit++)
        {
            if (string.Equals(nameOf(unit)?.Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                if (found is not null)
                {
                    return null;
                }
                found = unit;
            }
        }
        return found;
    }
}
