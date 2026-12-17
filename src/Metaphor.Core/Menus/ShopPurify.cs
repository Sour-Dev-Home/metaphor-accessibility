using System.Buffers.Binary;
using System.Globalization;

namespace Metaphor.Core.Menus;

/// <summary>Where the church shop's Purify list keeps each row's item, and where the results after an appraisal keep
/// theirs (#2124). Our reading of game build 548ddc95… (Steam build 18330018) in Ghidra 12.2, 2026-12-16
/// (docs/findings/fourteen-unnamed-screens-static.md). No session has logged either screen, so both are
/// <c>[NEEDS VERIFICATION]</c> live; the speech is a testing setting.</summary>
public static class ShopPurify
{
    /// <summary>The Purify list, by its run-time type name.</summary>
    public const string ScreenClass = "ItemShopDispelChoice@ope@ui@app";

    /// <summary>The Purify list's row count; the array is at <c>+0x4b8</c>, the Buy list's records
    /// (<see cref="ShopRows.RecordSize"/>) from <c>+0x4c8</c>, the item to purify first.</summary>
    public const int CountOffset = 0x4c0;

    private const int FirstOffset = 0x4c8;

    // 256 records end at 0x6cc8, inside the 32 KiB the hook reads; the game's table has 92.
    private const int MaxRows = 256;

    // The record's fee, which 0xe84210 reads from the row's table record.
    private const int FeeAt = 0x8;

    /// <summary>The Purify list's row's item ID.</summary>
    public static RowIntRead Item { get; } = new(CountOffset, (row, count) => RecordAt(row, count));

    /// <summary>The Purify list's row's fee: an item can be purified more than one way, each its own row.</summary>
    public static RowIntRead Fee { get; } = new(CountOffset, (row, count) => RecordAt(row, count) + FeeAt);

    private static int? RecordAt(int row, int? count) =>
        count is { } rows && rows > 0 && rows <= MaxRows && row >= 0 && row < rows
            ? FirstOffset + row * ShopRows.RecordSize : null;

    /// <summary>The results after an appraisal, <c>ShopItemShopResultAppr</c>, by its run-time type name.</summary>
    public const string ResultClass = "ShopItemShopResultAppr@ope@ui@app";

    private const int ResultCountOffset = 0x3e8;
    private const int ResultFirstOffset = 0x3f0;
    private const int ResultSize = 8;
    private const int MaxResults = 5;

    /// <summary>The results' row's item ID: the first <c>int</c> of a <c>StaticArray&lt;datItemContents_tag,5&gt;</c>'s
    /// 8-byte entries, array <c>+0x3e0</c>.</summary>
    public static RowIntRead ResultItem { get; } = new(ResultCountOffset, (row, count) =>
        count is { } rows && rows > 0 && rows <= MaxResults && row >= 0 && row < rows
            ? ResultFirstOffset + row * ResultSize : null);
}

/// <summary>An item and how many of it are needed.</summary>
public readonly record struct NeededItem(int Item, int Count);

/// <summary>What purifying an item gives and costs: the item it becomes, the fee in money and the items used.</summary>
public sealed record Purification(int Item, int Becomes, int Fee, IReadOnlyList<NeededItem> Needs);

/// <summary>The game's purify table, <c>Dispel_Data.bin</c> (#2124). On build 548ddc95… it starts with a <c>u16</c>
/// <em>n</em>, then a map to <c>+2n</c>, then <em>n</em> − 2 bytes of 18-byte records of <c>u16</c>s: the item, the fee,
/// up to three needed items each with its count, and the item it becomes
/// (docs/findings/fourteen-unnamed-screens-static.md).</summary>
public sealed class PurifyTable
{
    /// <summary>The table's path in <c>base.cpk</c>.</summary>
    public const string ArchivePath = "COMMON/shop/Dispel_Data.bin";

    /// <summary>More than the file holds (4972 bytes on build 548ddc95).</summary>
    public const int MaxSize = 0x8000;

    private const int RecordSize = 18;
    private const int MostNeeds = 3;

    private readonly Dictionary<int, List<Purification>> byItem;

    private PurifyTable(Dictionary<int, List<Purification>> byItem) => this.byItem = byItem;

    /// <summary>The table, or null when the bytes aren't its map and whole records.</summary>
    public static PurifyTable? Parse(byte[] bytes)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        if (bytes.Length < 2)
        {
            return null;
        }
        var size = BinaryPrimitives.ReadUInt16LittleEndian(bytes);
        var start = size * 2;
        if (size <= 2 || bytes.Length != start + size - 2 || (size - 2) % RecordSize != 0)
        {
            return null;
        }
        var read = new Dictionary<int, List<Purification>>();
        for (var at = start; at < bytes.Length; at += RecordSize)
        {
            int Value(int index) => BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(at + index * 2));
            var needs = Enumerable.Range(0, MostNeeds)
                .Select(need => new NeededItem(Value(2 + need * 2), Value(3 + need * 2)))
                .Where(need => need is { Item: not 0, Count: > 0 }).ToList();
            // The table's unused records are all zeros.
            if (Value(0) != 0)
            {
                var purification = new Purification(Value(0), Value(8), Value(1), needs);
                if (!read.TryAdd(Value(0), new List<Purification> { purification }))
                {
                    read[Value(0)].Add(purification);
                }
            }
        }
        return new PurifyTable(read);
    }

    /// <summary>Whether <paramref name="item"/> can be purified at all.</summary>
    public bool Has(int item) => byItem.ContainsKey(item);

    /// <summary>What purifying <paramref name="item"/> for <paramref name="fee"/> gives and costs: its one way, or the
    /// one way at that fee when it has several (16 items on build 548ddc95); null when that leaves none or more than
    /// one.</summary>
    public Purification? Of(int item, int? fee)
    {
        if (!byItem.TryGetValue(item, out var ways))
        {
            return null;
        }
        var matching = ways.Count == 1 ? ways : ways.Where(way => way.Fee == fee).Distinct().ToList();
        return matching.Count == 1 ? matching[0] : null;
    }

    /// <summary>What was read, for the log.</summary>
    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{byItem.Count} items, {byItem.Values.Sum(ways => ways.Count)} ways");
}
