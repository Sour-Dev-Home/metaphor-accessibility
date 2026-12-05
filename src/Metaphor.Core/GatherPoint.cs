namespace Metaphor.Core;

/// <summary>A pickup's row, link, taken bit and taken state, each null when unread.</summary>
public readonly record struct GatherState(int? Row, int? Link, int? Bit, bool? Taken);

/// <summary>A pickup's (<c>fldGmcGather</c>) taken state (#949, #950), read as <c>0x69b5c0</c> sets it on game build
/// 548ddc95… (Steam build 18330018): for link <c>int +0x28c4</c> = -1, row <c>int +0x28c0</c> of the field database's
/// table at <c>fldDatabase+0x107d0</c> (<c>[[table+0x8] + n×8]</c>, or <c>[table+0x58]</c> for -1, <c>0x58e2f0</c>)
/// holds bit <c>u32 row+0xc</c> of the bytes at <c>[[flag banks+0x1f8]+0xa0]</c>, the flag banks
/// <c>[game data+0xac368]</c> (docs/findings/field-gather-points-and-taken-state-static.md: the chain through the row
/// table and bank read in memory on 2026-11-29; the default row and the linked case <c>[NEEDS VERIFICATION]</c>).
/// </summary>
public static class GatherPoint
{
    /// <summary>The pickup's row in the gather table.</summary>
    public const int RowOffset = 0x28c0;
    /// <summary>The pickup's link to a <c>fldGmcObject</c>, -1 for none.</summary>
    public const int LinkOffset = 0x28c4;
    /// <summary>The gather table in the field database.</summary>
    public const int TableOffset = 0x107d0;
    /// <summary>The table's row pointer array.</summary>
    public const int TableRows = 0x8;
    /// <summary>The table's default row, for row -1.</summary>
    public const int TableDefault = 0x58;
    /// <summary>A row's bit index in the bank.</summary>
    public const int RowBit = 0xc;
    /// <summary>The gather bank in the flag banks.</summary>
    public const int BankOffset = 0x1f8;
    /// <summary>A bank's byte array.</summary>
    public const int BankBytes = 0xa0;
    // Bounds that keep a bad read from becoming a far read; not the game's own sizes.
    private const int MaxRow = 0xffff;
    private const int MaxBit = 0x100000;

    /// <summary>The pickup at <paramref name="unit"/>'s state, through the field database at
    /// <paramref name="database"/> and the flag banks at <paramref name="flagBanks"/>; a linked pickup has no bit.
    /// </summary>
    public static GatherState Read(long unit, long? database, long? flagBanks, Func<long, long?> readPointer,
        Func<long, int?> readInt32, Func<long, byte?> readByte)
    {
        ArgumentNullException.ThrowIfNull(readPointer);
        ArgumentNullException.ThrowIfNull(readInt32);
        ArgumentNullException.ThrowIfNull(readByte);
        var row = readInt32(unit + RowOffset);
        var link = readInt32(unit + LinkOffset);
        if (link != -1 || row is not { } index || index is < -1 or > MaxRow || database is not { } db)
        {
            return new GatherState(row, link, null, null);
        }
        var table = db + TableOffset;
        var rowAddress = index == -1
            ? readPointer(table + TableDefault)
            : readPointer(table + TableRows) is { } rows && rows != 0 ? readPointer(rows + index * 8L) : null;
        if (rowAddress is not { } address || address == 0 || readInt32(address + RowBit) is not { } bit)
        {
            return new GatherState(row, link, null, null);
        }
        return new GatherState(row, link, bit, Taken(bit, flagBanks, readPointer, readByte));
    }

    /// <summary>Whether gather bit <paramref name="bit"/> is set in the flag banks at <paramref name="flagBanks"/>, or
    /// null when unread (#1584). The bit is a row's <c>+0xc</c>, the number the chapter 1 data carries per pickup: the
    /// 11 pickups read live on one chapter 1 trail had the same bit (docs/findings/field-items-chapter1-static.md §3;
    /// other chapters [NEEDS VERIFICATION]). The bank is reached through the pointer at <c>G+0xac368</c>, not the story
    /// flags inline at <c>G+0x22c5c</c> (docs/findings/story-flags-and-quests-for-the-trail-static.md).</summary>
    public static bool? Taken(int bit, long? flagBanks, Func<long, long?> readPointer, Func<long, byte?> readByte)
    {
        ArgumentNullException.ThrowIfNull(readPointer);
        ArgumentNullException.ThrowIfNull(readByte);
        return bit is >= 0 and <= MaxBit && flagBanks is { } banks &&
            readPointer(banks + BankOffset) is { } bank && bank != 0 &&
            readPointer(bank + BankBytes) is { } bytes && bytes != 0 &&
            readByte(bytes + (bit >> 3)) is { } value
                ? BitSet(value, bit)
                : null;
    }

    /// <summary>Bit <paramref name="bit"/> mod 8 of a flag bank byte, as the game's bank set and test (<c>0x70cf20</c>,
    /// <c>0x70d3f0</c>) address it: byte <c>n &gt;&gt; 3</c>, bit <c>n &amp; 7</c>.</summary>
    public static bool BitSet(byte value, int bit) => (value >> (bit & 7) & 1) != 0;
}
