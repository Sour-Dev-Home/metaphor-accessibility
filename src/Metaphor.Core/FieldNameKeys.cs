namespace Metaphor.Core;

/// <summary>The label hashes the game's own tables name a person and a door by (#687), on game build 548ddc95… (Steam
/// build 18330018; docs/findings/field-people-and-door-labels-static.md). A person's NpcID index is found as
/// <c>0x67a650</c> finds it: for kind 0 (<c>int +0x3630</c>) the <c>int +0x1e0</c> of row <c>int +0x3638</c> of the field
/// database's table at <c>+0x10950</c>, for kind 6 the <c>int +0x8</c> of row <c>int +0x3658</c> of the table at
/// <c>+0x10bb8</c>, for kind 7 the <c>int +0x365c</c>. Its <c>NpcID.bin</c> entry holds the MD5 of an <c>NpcName.msg</c>
/// label at <c>+0x10</c>. A door's link row (<c>int +0x28c4</c>, -1 for none) in the table at <c>+0x109b8</c> holds the
/// MD5 of an <c>AccessPointName.msg</c> or <c>MapName.msg</c> label at <c>+0x34</c>. A row is <c>[[table+0x8] + n×8]</c>,
/// or <c>[table+0x58]</c> for -1 (<c>0x58e2f0</c>). That these read so in memory is [NEEDS VERIFICATION]: the mod logs
/// them with each unit.</summary>
public static class FieldNameKeys
{
    /// <summary>An <c>NpcID.bin</c> entry's size.</summary>
    public const int NpcEntrySize = 0x20;
    /// <summary>The last NpcID index, as docs/findings/field-units-names-exits-static.md bounds the table.</summary>
    public const int NpcLast = 0x99d;
    private const int KindOffset = 0x3630;
    private const int DirectKind = 7;
    private const int DirectIndex = 0x365c;
    private const int NpcLabelAt = 0x10;
    private const int DoorLink = 0x28c4;
    private const int DoorTable = 0x109b8;
    private const int DoorLabelAt = 0x34;
    private const int LabelSize = 16;
    // The empty string's MD5: a row with no label.
    private const string NoLabel = "D41D8CD98F00B204E9800998ECF8427E";

    // Per kind read through a table: where the person keeps its row, the table in the field database, and the index.
    private static (int Row, int Table, int Index)? Source(int kind) => kind switch
    {
        0 => (0x3638, 0x10950, 0x1e0),
        6 => (0x3658, 0x10bb8, 0x8),
        _ => null,
    };

    /// <summary>The NpcID index of the person at <paramref name="unit"/>, through the field database at
    /// <paramref name="database"/>, or null when unread, out of range, or of a kind found through a call (1 and 5) or
    /// none.</summary>
    public static int? NpcIdIndex(long unit, long? database, Func<long, long?> readPointer, Func<long, int?> readInt32)
    {
        ArgumentNullException.ThrowIfNull(readPointer);
        ArgumentNullException.ThrowIfNull(readInt32);
        if (readInt32(unit + KindOffset) is not { } kind)
        {
            return null;
        }
        int? index;
        if (kind == DirectKind)
        {
            index = readInt32(unit + DirectIndex);
        }
        else if (Source(kind) is { } source && database is { } db && readInt32(unit + source.Row) is { } row &&
                 DatabaseRows.Row(db + source.Table, row, readPointer) is { } address)
        {
            index = readInt32(address + source.Index);
        }
        else
        {
            index = null;
        }
        return index is >= 0 and <= NpcLast ? index : null;
    }

    /// <summary>The <c>NpcName.msg</c> label hash in an NpcID <paramref name="entry"/>, as 32 upper-case hex digits, or
    /// null when it has none or is short.</summary>
    public static string? NpcLabel(ReadOnlySpan<byte> entry) =>
        entry.Length >= NpcLabelAt + LabelSize ? Label(entry.Slice(NpcLabelAt, LabelSize)) : null;

    /// <summary>The label hash of the door at <paramref name="door"/>'s link row, through the field database at
    /// <paramref name="database"/>, or null when it has no link, no label or is unread.</summary>
    public static string? DoorLabel(
        long door, long? database, Func<long, long?> readPointer, Func<long, int?> readInt32, Func<long, byte[], bool> readBytes)
    {
        ArgumentNullException.ThrowIfNull(readPointer);
        ArgumentNullException.ThrowIfNull(readInt32);
        ArgumentNullException.ThrowIfNull(readBytes);
        // 0x699c00 gives no row for -1, where the shared lookup would give the table's default.
        if (database is not { } db || readInt32(door + DoorLink) is not { } link || link < 0 ||
            DatabaseRows.Row(db + DoorTable, link, readPointer, allowDefault: false) is not { } row)
        {
            return null;
        }
        var label = new byte[LabelSize];
        return readBytes(row + DoorLabelAt, label) ? Label(label) : null;
    }

    private static string? Label(ReadOnlySpan<byte> hash)
    {
        var hex = Convert.ToHexString(hash);
        return hex == NoLabel || hash.IndexOfAnyExcept((byte)0) < 0 ? null : hex;
    }
}
