namespace Metaphor.Core.Menus;

/// <summary>The Equipment item list's rows (#923), the replacements for a slot: its choice keeps each row's item ID in
/// a <c>fw::StaticArray&lt;datItemID,1536&gt;</c> at <c>+0x2458</c>, a 32-bit count at <c>+0x2460</c> and 32-bit IDs
/// from <c>+0x2468</c>, row 0 first, filled in the order of the layout's rows. A static reading of game build 548ddc95…
/// (Steam build 18330018), with <c>[NEEDS VERIFICATION]</c> on where the IDs start and on the row order, until a
/// session's owner-state log shows them (docs/findings/equipment-tables-names-and-stats.md).</summary>
public static class EquipMenuItems
{
    /// <summary>The item list's choice, by its run-time type name.</summary>
    public const string ScreenClass = "EquipMenuItemList@ope@ui@app";

    /// <summary>The rows' count, from the choice.</summary>
    public const int CountOffset = 0x2460;

    /// <summary>The first row's item ID, from the choice; each next row 4 bytes on.</summary>
    public const int IdsOffset = 0x2468;

    /// <summary>The array's capacity.</summary>
    public const int MaxRows = 1536;

    /// <summary>Where row <paramref name="row"/>'s item ID is, from the choice, when the list's
    /// <paramref name="count"/> holds it; null when the count is unknown or out of range, or the row past it.</summary>
    public static int? IdOffset(int row, int? count) =>
        count is { } rows && rows > 0 && rows <= MaxRows && row >= 0 && row < rows ? IdsOffset + (row * 4) : null;
}
