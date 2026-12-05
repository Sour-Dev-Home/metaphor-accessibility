using System.Buffers.Binary;

namespace Metaphor.Core;

/// <summary>The label hashes the game's own tables name a person and a door by (#687), on game build 548ddc95… (Steam
/// build 18330018; docs/findings/field-people-and-door-labels-static.md). A person's NpcID index is found as
/// <c>0x67a650</c> finds it: for kind 0 (<c>int +0x3630</c>) the <c>int +0x1e0</c> of row <c>int +0x3638</c> of the field
/// database's table at <c>+0x10950</c>, for kind 6 the <c>int +0x8</c> of row <c>int +0x3658</c> of the table at
/// <c>+0x10bb8</c>, for kind 7 the <c>int +0x365c</c>, for kind 5 the <c>int +0xc</c> of the follower row
/// (docs/findings/field-follower-layout-names-kind-5-static.md, #1404), for kind 1 the <c>int +0x10</c> of the quest
/// NPC row (docs/findings/field-quest-npc-layout-names-kind-1-static.md). Its <c>NpcID.bin</c> entry holds the MD5 of an <c>NpcName.msg</c>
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
    // The entry's CharaID index, a u16 at +0x4 (0xffff for none), which FieldUnitReads names kind 7 by.
    private const int NpcCharacterAt = 0x4;
    private const int NoCharacter = 0xffff;
    // Kind 5 (#1404): the follower group's key at +0x3650 and its row's position at +0x3654, which 0x539640 looks up in
    // fldFollowerLayout's unordered_map<int, vector<row*>*> at +0x20 (docs/findings/field-follower-layout-names-kind-5-static.md).
    private const int FollowerKind = 5;
    private const int FollowerGroup = 0x3650;
    private const int FollowerRow = 0x3654;
    private const int LayoutMap = 0x20;
    private const int MapHead = 0x8;
    private const int MapSize = 0x10;
    private const int NodeKey = 0x10;
    private const int NodeRows = 0x18;
    private const int FollowerIndex = 0xc;
    // Kind 1 (#687): the quest group's key at +0x363c and its row's position at +0x3640, which 0x55d360 looks up in
    // fldQuestNpcLayout's map of the same shape at +0x20; the row's NpcID index is its int at +0x10
    // (docs/findings/field-quest-npc-layout-names-kind-1-static.md).
    private const int QuestKind = 1;
    private const int QuestGroup = 0x363c;
    private const int QuestRow = 0x3640;
    private const int QuestIndex = 0x10;
    // A bound on the walk, so a list read mid-change can't loop: well above the groups one map holds [NEEDS
    // VERIFICATION].
    private const int MaxGroups = 4096;
    private const int MaxRows = 4096;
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
    /// <paramref name="database"/>, for kind 5 the follower layout at <paramref name="followers"/> or for kind 1 the
    /// quest NPC layout at <paramref name="quests"/>, or null when unread, out of range, or of a kind with none.</summary>
    public static int? NpcIdIndex(
        long unit, long? database, long? followers, long? quests, Func<long, long?> readPointer,
        Func<long, int?> readInt32)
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
        else if (kind == FollowerKind)
        {
            index = followers is { } layout && readInt32(unit + FollowerGroup) is { } group &&
                    readInt32(unit + FollowerRow) is { } position &&
                    LayoutRowAt(layout, group, position, readPointer, readInt32) is { } row
                ? readInt32(row + FollowerIndex)
                : null;
        }
        else if (kind == QuestKind)
        {
            index = quests is { } layout && readInt32(unit + QuestGroup) is { } group &&
                    readInt32(unit + QuestRow) is { } position &&
                    LayoutRowAt(layout, group, position, readPointer, readInt32) is { } row
                ? readInt32(row + QuestIndex)
                : null;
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

    /// <summary>The label hash a person with NpcID <paramref name="entry"/> is named by: the entry's own, or else the
    /// <c>CharaName.msg</c> label <paramref name="characterLabel"/> gives its CharaID (#1404: entry 1922, the Paripus
    /// Woman, has the empty string's hash and CharaID 41;
    /// docs/findings/field-follower-layout-names-kind-5-static.md); null when it has neither.</summary>
    public static string? PersonKey(ReadOnlySpan<byte> entry, Func<int, string?> characterLabel)
    {
        ArgumentNullException.ThrowIfNull(characterLabel);
        if (NpcLabel(entry) is { } label)
        {
            return label;
        }
        return entry.Length >= NpcCharacterAt + 2 &&
               BinaryPrimitives.ReadUInt16LittleEndian(entry[NpcCharacterAt..]) is var character and not NoCharacter
            ? characterLabel(character)
            : null;
    }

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

    // The row 0x539640 (followers) or 0x55d360 (quest people) returns: the group's node found by walking the map's list
    // (keys are unique, so the walk finds what the game's bucket lookup finds, without inserting a missing key as the
    // game's operator[] does), then the row at <position> of its vector, bounds-checked where the game isn't.
    private static long? LayoutRowAt(
        long layout, int group, int position, Func<long, long?> readPointer, Func<long, int?> readInt32)
    {
        var map = layout + LayoutMap;
        if (readPointer(map + MapHead) is not { } head || head == 0 || readPointer(map + MapSize) is not { } size)
        {
            return null;
        }
        var node = readPointer(head);
        for (long seen = 0; seen < Math.Min(size, MaxGroups) && node is { } at && at != 0 && at != head; seen++)
        {
            if (readInt32(at + NodeKey) == group)
            {
                if (readPointer(at + NodeRows) is not { } rows || rows == 0 || readPointer(rows) is not { } begin ||
                    readPointer(rows + 0x8) is not { } end)
                {
                    return null;
                }
                var count = (end - begin) / 8;
                return position >= 0 && count is > 0 and <= MaxRows && position < count &&
                       readPointer(begin + position * 8L) is { } row && row != 0 ? row : null;
            }
            node = readPointer(at);
        }
        return null;
    }

    private static string? Label(ReadOnlySpan<byte> hash)
    {
        var hex = Convert.ToHexString(hash);
        return hex == NoLabel || hash.IndexOfAnyExcept((byte)0) < 0 ? null : hex;
    }
}
