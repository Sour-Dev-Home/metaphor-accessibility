namespace Metaphor.Core;

/// <summary>A chest's row, opened bit and opened state, each null when unread.</summary>
public readonly record struct TreasureState(int? Row, int? Bit, bool? Opened);

/// <summary>A chest's (<c>fldGmcTreasure</c>) opened state (#1306), read as <c>FldTboxGetUseState</c> (<c>0x8e9980</c>,
/// through <c>0x6a1a60</c>) tests it on game build 548ddc95… (Steam build 18330018): row <c>int +0x28c0</c> of the field
/// database's table at <c>fldDatabase+0x10770</c> (<c>[[table+0x8] + n×8]</c>) holds bit <c>u32 row+0xc</c> of the bytes
/// at <c>[[flag banks+0x1c0]+0xa0]</c> (<c>0x7172e0</c>); row -1 is never opened. The same scheme as a pickup's
/// (<see cref="GatherPoint"/>) with another table and bank. Static, plus the row read in memory on 2026-12-01; the bit
/// flipping when a chest opens is <c>[NEEDS VERIFICATION]</c>
/// (docs/findings/field-chest-opened-bit-static.md).</summary>
public static class TreasureBox
{
    /// <summary>The chest's row in the treasure table.</summary>
    public const int RowOffset = 0x28c0;
    /// <summary>The treasure table in the field database.</summary>
    public const int TableOffset = 0x10770;
    /// <summary>The treasure bank in the flag banks.</summary>
    public const int BankOffset = 0x1c0;
    // Bounds that keep a bad read from becoming a far read; not the game's own sizes.
    private const int MaxRow = 0xffff;
    private const int MaxBit = 0x100000;

    /// <summary>The chest at <paramref name="unit"/>'s state, through the field database at <paramref name="database"/>
    /// and the flag banks at <paramref name="flagBanks"/>.</summary>
    public static TreasureState Read(long unit, long? database, long? flagBanks, Func<long, long?> readPointer,
        Func<long, int?> readInt32, Func<long, byte?> readByte)
    {
        ArgumentNullException.ThrowIfNull(readPointer);
        ArgumentNullException.ThrowIfNull(readInt32);
        ArgumentNullException.ThrowIfNull(readByte);
        var row = readInt32(unit + RowOffset);
        if (row == -1)
        {
            // The game's own answer for a chest with no row (0x6a1a60 returns 0 before any table read).
            return new TreasureState(row, null, false);
        }
        if (row is not { } index || index is < 0 or > MaxRow || database is not { } db ||
            readPointer(db + TableOffset + GatherPoint.TableRows) is not { } rows || rows == 0 ||
            readPointer(rows + index * 8L) is not { } address || address == 0 ||
            readInt32(address + GatherPoint.RowBit) is not { } bit)
        {
            return new TreasureState(row, null, null);
        }
        if (bit is < 0 or > MaxBit || flagBanks is not { } banks ||
            readPointer(banks + BankOffset) is not { } bank || bank == 0 ||
            readPointer(bank + GatherPoint.BankBytes) is not { } bytes || bytes == 0 ||
            readByte(bytes + (bit >> 3)) is not { } value)
        {
            return new TreasureState(row, bit, null);
        }
        return new TreasureState(row, bit, GatherPoint.BitSet(value, bit));
    }
}
