using System.Buffers.Binary;
using System.Globalization;

namespace Metaphor.Core.Menus;

/// <summary>A shop list row's record (#197): its item, the count the row shows (taken as owned) and its price.</summary>
public sealed record ShopRow(int ItemId, int Owned, int Price)
{
    /// <summary>"120 money, owned 3"; on the Exchange tab's "Sell All" row, which has no item, its total:
    /// "total 535 money" (#2133).</summary>
    public string Spoken => ItemId == ShopRows.NoItem
        ? string.Create(CultureInfo.InvariantCulture, $"total {Price} money")
        : string.Create(CultureInfo.InvariantCulture, $"{Price} money, owned {Owned}");

    /// <summary>The "Sell All" row's total for the details key, "Total 535 money" (#2133); null on an item's row.
    /// </summary>
    public string? SellAllTotal => ItemId == ShopRows.NoItem
        ? string.Create(CultureInfo.InvariantCulture, $"Total {Price} money")
        : null;
}

/// <summary>The shop's quantity box's count and unit price (#197), as its choice holds them, either -1 when unreadable.
/// </summary>
public sealed record ShopQuantity(int Count, int UnitPrice);

/// <summary>Where the shop's Buy list and Sell tabs keep each row's price and count (#197), and what the quantity step
/// says. Our reading of game build 548ddc95… (Steam build 18330018) in Ghidra 12.2, 2026-12-01
/// (docs/findings/shop-row-price-and-owned-static.md): <c>ItemShopChoice</c> keeps a
/// <c>StaticArray</c> of <see cref="RecordSize"/>-byte rows at <c>+0x64d0</c> (count <see cref="CountOffset"/>, rows
/// from <see cref="FirstOffset"/>), rebuilt in cursor order by the buy builder <c>0xe77370</c>; the sell row builder
/// <c>0xe77110</c> fills the same records, in cursor order on each Sell tab <c>[NEEDS VERIFICATION]</c>: the item ID at <c>+0x0</c>, a per-category count (<c>0xf2d350</c>, a byte) at
/// <see cref="OwnedOffset"/> and the price at <see cref="PriceOffset"/> (<c>0xf31100</c> on Buy, <c>0xf31740</c> on
/// Sell). Live values <c>[NEEDS VERIFICATION]</c>, so the speech is a testing setting.</summary>
public static class ShopRows
{
    /// <summary>The list's choice, by its run-time type name.</summary>
    public const string ScreenClass = "ItemShopChoice@ope@ui@app";

    /// <summary>The quantity box's choice, by its run-time type name.</summary>
    public const string QuantityClass = "PurchaseNumSelectChoice@ope@ui@app";

    /// <summary>The two-row confirm after a purchase's quantity, by its run-time type name on build 548ddc95
    /// (docs/findings/shop-rows-quantity-and-rank-up-notice-static.md).</summary>
    public const string ConfirmClass = "ItemShopConfirmChoice@ope@ui@app";

    /// <summary>The quantity choice's count (<c>int</c>), the same field the step hook reads
    /// (docs/findings/shop-rows-quantity-and-rank-up-notice-static.md; by ear 2026-12-01d).</summary>
    public const int QuantityCountOffset = 0x418;

    /// <summary>The quantity choice's unit price (<c>int</c>).</summary>
    public const int QuantityPriceOffset = 0x424;

    /// <summary>The row array's count, from the choice.</summary>
    public const int CountOffset = 0x64d8;

    /// <summary>The first row's record, from the choice.</summary>
    public const int FirstOffset = 0x64e0;

    /// <summary>One row's record: <c>0x1a</c> <c>int</c>s (<c>0xe6def0</c>).</summary>
    public const int RecordSize = 0x68;

    /// <summary>The array's capacity: its rows end at <c>+0x2d4e0</c>, where the builder's next array starts.</summary>
    public const int Capacity = 1536;

    /// <summary>The row's count, stored zero-extended from a byte.</summary>
    public const int OwnedOffset = 0x4;

    /// <summary>The row's unit price.</summary>
    public const int PriceOffset = 0x8;

    /// <summary>How many bytes of a record <see cref="Parse"/> reads.</summary>
    public const int ReadLength = 0xc;

    /// <summary>The item ID of the "Sell All" row the sell builder adds (<c>0xe77110</c>). Its price is the total
    /// <c>0xe85ff0</c> returns: the sum of each category-6 item's count × its sell price (<c>0xf31740</c>, the Sell
    /// rows' price helper), clamped to 0 to 9999999 (docs/findings/shop-row-price-and-owned-static.md, #2133). That it
    /// is the total the screen draws is <c>[NEEDS VERIFICATION]</c> by ear.</summary>
    public const int NoItem = 0xffff;

    /// <summary>Where row <paramref name="row"/>'s record is, from the choice, when the array's
    /// <paramref name="count"/> holds it; null when the count is unknown or out of range, or the row past it.</summary>
    public static int? RecordOffset(int row, int? count) =>
        count is { } rows && rows > 0 && rows <= Capacity && row >= 0 && row < rows
            ? FirstOffset + row * RecordSize
            : null;

    /// <summary>The row in a record's first <see cref="ReadLength"/> bytes; null when too short, or its count isn't a
    /// byte or its price is negative (not a row record).</summary>
    public static ShopRow? Parse(ReadOnlySpan<byte> record)
    {
        if (record.Length < ReadLength)
        {
            return null;
        }
        var owned = BinaryPrimitives.ReadInt32LittleEndian(record[OwnedOffset..]);
        var price = BinaryPrimitives.ReadInt32LittleEndian(record[PriceOffset..]);
        return owned is < 0 or > byte.MaxValue || price < 0
            ? null
            : new ShopRow(BinaryPrimitives.ReadInt32LittleEndian(record), owned, price);
    }

    /// <summary>The quantity step after a press: "3, total 360 money" for <paramref name="count"/> at
    /// <paramref name="unitPrice"/> each (<c>PurchaseNumSelectChoice</c> <c>+0x418</c> and <c>+0x424</c>,
    /// docs/findings/shop-rows-quantity-and-rank-up-notice-static.md); null when either is negative.</summary>
    public static string? Quantity(int count, int unitPrice) =>
        count < 0 || unitPrice < 0
            ? null
            : string.Create(CultureInfo.InvariantCulture, $"{count}, total {(long)count * unitPrice} money");

    /// <summary>A purchase's or sale's result: "Total 360 money, 1140 money left" from the money
    /// <paramref name="before"/> and <paramref name="after"/> it (the maintainer's wording, #197, 2026-11-22; a sale
    /// mirrors it); null when the money didn't change.</summary>
    public static string? Result(int before, int after) =>
        before == after
            ? null
            : string.Create(
                CultureInfo.InvariantCulture, $"Total {Math.Abs((long)after - before)} money, {after} money left");
}
