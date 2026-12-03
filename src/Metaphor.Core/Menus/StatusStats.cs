using Metaphor.Core.Battle;

namespace Metaphor.Core.Menus;

/// <summary>The St to Lk the camp Status page shows (#156): each base stat plus every equipped item's bonus to it,
/// clamped 1 to 99.</summary>
/// <remarks>On build 548ddc95… (Steam build 18330018) the page's stat panel (<c>0xba9860</c>) draws each stat's
/// number from <c>0x3e67d0</c> with flag 4, and its base from <c>UnitStat</c> (<c>0x3e6630</c>) beside it. With flag 4,
/// <c>0x3e67d0</c> is the base byte plus <c>0x3bc940</c>'s bonus for each of the four item IDs at unit <c>+0x1628</c>,
/// scaled by a constant when condition bit <c>0x2</c> is set, then clamped 1 to 99
/// (docs/findings/status-page-stats-with-equipment-static.md). That constant isn't read, so with that bit set, or
/// with an item the tables don't hold, this gives none rather than a wrong number.</remarks>
public static class StatusStats
{
    /// <summary>The condition bit that scales the stats.</summary>
    public const int ScaledBit = 0x2;

    /// <summary>The stats <paramref name="member"/>'s Status page shows, St to Lk, or null when its base stats,
    /// conditions or equipment weren't read, a stat is scaled, or an equipped item isn't in
    /// <paramref name="items"/>.</summary>
    public static IReadOnlyList<int>? Shown(PartyMember member, IEquipmentItems? items)
    {
        ArgumentNullException.ThrowIfNull(member);
        if (member.Stats is not { Count: PartyMember.StatCount } stats || member.Conditions is not { } conditions
            || (conditions & ScaledBit) != 0 || member.Equipment is not { } equipment || items is null)
        {
            return null;
        }
        var shown = stats.ToArray();
        foreach (var id in equipment)
        {
            // Record 0 of each table is empty (docs/findings/equipment-tables-names-and-stats.md): an empty slot.
            if ((id & 0xfff) == 0)
            {
                continue;
            }
            if (items.ById(id) is not { Bonuses.Count: EquipmentTables.BonusCount } item)
            {
                return null;
            }
            for (var i = 0; i < shown.Length; i++)
            {
                shown[i] += item.Bonuses[i];
            }
        }
        return [.. shown.Select(value => Math.Clamp(value, 1, 99))];
    }
}
