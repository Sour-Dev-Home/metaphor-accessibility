namespace Metaphor.Features.Menus;

/// <summary>What the Equipment item list says when LB or RB changes its sort: "Sorted by Hit". The labels are the
/// mod's own English words for the list's sort position (cursor record <c>mode=</c>, owner <c>+0x420</c>,
/// <c>ScreenModes.EquipItemSortOffset</c>), read by ear by the maintainer on 2026-12-04 on game build 548ddc95 (Steam
/// 18330018): weapons 0 Atk, 1 Hit, 2 Newest, 3 Rarity; armour 0 Def, 1 EVA, 2 Newest, 3 Rarity
/// (docs/findings/equipment-item-list-sort-fields-static.md). The game's own label serial for the sort button is
/// unknown, so none is resolved. The accessory list's labels, the gear (boots) list's and any other position are
/// <c>[NEEDS VERIFICATION]</c>: they say nothing.</summary>
public static class EquipmentSortLabels
{
    // The slot rows the item list is opened from (EquipmentFocus): 1 weapon, 2 armour.
    private const int WeaponRow = 1;
    private const int ArmourRow = 2;

    private static readonly string[] Weapons = ["Atk", "Hit", "Newest", "Rarity"];
    private static readonly string[] Armour = ["Def", "EVA", "Newest", "Rarity"];

    /// <summary>The line for the list of <paramref name="slotRow"/> at sort position <paramref name="mode"/>, or null
    /// when the list or position isn't verified.</summary>
    public static string? Say(int slotRow, int mode)
    {
        var labels = slotRow == WeaponRow ? Weapons : slotRow == ArmourRow ? Armour : null;
        return labels is not null && mode >= 0 && mode < labels.Length ? $"Sorted by {labels[mode]}" : null;
    }
}
