using System.Globalization;

namespace Metaphor.Core.Menus;

/// <summary>Where the shop's Appraise list keeps each row's item and fee (#1917). Our reading of game build 548ddc95…
/// (Steam build 18330018) in Ghidra 12.2, 2026-12-10 (docs/findings/shop-appraisal-and-equip-pick-rows-static.md):
/// <c>ItemShopAppraisalChoice</c> keeps a <c>StaticArray&lt;ItemShopLayout::ListInfoItem,1536&gt;</c> at <c>+0x3f0</c>,
/// the same <see cref="ShopRows.RecordSize"/>-byte records as the Buy list, filled in cursor order by <c>0xe76190</c>:
/// the item ID at <c>+0x0</c> and the fee, the item's <c>Shop_Apparaisal</c> entry's first value, at <c>+0x8</c>. Where
/// the records start (<see cref="FirstOffset"/>) is read inline as on the Buy list, and that <c>+0x8</c> is the fee the
/// screen shows is <c>[NEEDS VERIFICATION]</c>, so the speech is a testing setting.</summary>
public static class ShopAppraisalRows
{
    /// <summary>The Appraise list's choice, by its run-time type name.</summary>
    public const string ScreenClass = "ItemShopAppraisalChoice@ope@ui@app";

    /// <summary>The row array's count, from the choice.</summary>
    public const int CountOffset = 0x3f8;

    /// <summary>The first row's record, from the choice: the array's element base, inline at its <c>+0x10</c>.</summary>
    public const int FirstOffset = 0x400;

    /// <summary>The row's item ID in its record.</summary>
    public const int ItemOffset = 0x0;

    /// <summary>The row's fee in its record.</summary>
    public const int FeeOffset = 0x8;

    /// <summary>The most rows read: the hook reads no list owner past its first 32 KiB (<c>RowReadLimits.Lists</c>),
    /// and 256 records end at <c>+0x6c00</c>. An appraisal list that long is not expected.</summary>
    public const int MaxRows = 256;

    /// <summary>Where row <paramref name="row"/>'s item ID is, from the choice, when the array's
    /// <paramref name="count"/> holds it; null when the count is unknown or out of range, or the row past it.</summary>
    public static int? ItemAt(int row, int? count) => FieldAt(row, count, ItemOffset);

    /// <summary>Where row <paramref name="row"/>'s fee is, as <see cref="ItemAt"/>.</summary>
    public static int? FeeAt(int row, int? count) => FieldAt(row, count, FeeOffset);

    /// <summary>"300 money" for a fee; null when unknown or negative.</summary>
    public static string? Fee(int? fee) =>
        fee is { } money and >= 0 ? string.Create(CultureInfo.InvariantCulture, $"{money} money") : null;

    private static int? FieldAt(int row, int? count, int field) =>
        count is { } rows && rows > 0 && rows <= ShopRows.Capacity && row >= 0 && row < rows && row < MaxRows
            ? FirstOffset + row * ShopRows.RecordSize + field
            : null;
}
