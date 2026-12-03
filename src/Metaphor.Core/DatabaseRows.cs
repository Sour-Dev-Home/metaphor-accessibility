namespace Metaphor.Core;

/// <summary>A row of one of the field database's tables, as <c>0x58e2f0</c> (DatabaseRow) finds it on game build
/// 548ddc95… (Steam build 18330018): <c>[[table+0x8] + n×8]</c>, or <c>[table+0x58]</c> for -1
/// (docs/findings/field-gather-points-and-taken-state-static.md).</summary>
public static class DatabaseRows
{
    private const int TableRows = 0x8;
    private const int TableDefault = 0x58;
    // A bound that keeps a bad read from becoming a far read; not the game's own size.
    private const int MaxRow = 0xffff;

    /// <summary>Row <paramref name="index"/> of the table at <paramref name="table"/>, the table's default for -1 when
    /// <paramref name="allowDefault"/>, or null when out of bounds or unread.</summary>
    public static long? Row(long table, int index, Func<long, long?> readPointer, bool allowDefault = true)
    {
        ArgumentNullException.ThrowIfNull(readPointer);
        if (index is < -1 or > MaxRow || (index == -1 && !allowDefault))
        {
            return null;
        }
        var row = index == -1
            ? readPointer(table + TableDefault)
            : readPointer(table + TableRows) is { } rows && rows != 0 ? readPointer(rows + index * 8L) : null;
        return row is { } address && address != 0 ? address : null;
    }
}
