namespace Metaphor.Core.Menus;

/// <summary>The shop's pick of who equips a piece of gear (#1917): <c>ShopCharaSelChoice</c>, layout
/// <c>ItemShopEquipCharacterSelectLayout</c>. Our reading of game build 548ddc95… (Steam build 18330018) in Ghidra 12.2,
/// 2026-12-10 (docs/findings/shop-appraisal-and-equip-pick-rows-static.md): its rows are character IDs in the same
/// <c>fw::StaticArray&lt;datCharacterID,19&gt;</c> at <c>+0x498</c> as the Equipment swap's
/// (<see cref="EquipSwapMembers"/>, whose offsets it reads), and the gear is the item ID at <see cref="ItemOffset"/>,
/// which <c>0xf2bd70</c> sorts into a category by its ID range. That a row's ID is the unit numbering the mod names, and
/// where the IDs start, are <c>[NEEDS VERIFICATION]</c> as on the swap.</summary>
public static class ShopEquipPick
{
    /// <summary>The pick's choice, by its run-time type name.</summary>
    public const string ScreenClass = "ShopCharaSelChoice@ope@ui@app";

    /// <summary>The gear's item ID (<c>int</c>), from the choice; the constructor sets it to <c>0xffff</c>, none.</summary>
    public const int ItemOffset = 0x638;

    /// <summary>The item ID that names no gear.</summary>
    public const int NoItem = 0xffff;
}
