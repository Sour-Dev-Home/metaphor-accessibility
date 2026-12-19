using System.Buffers.Binary;

namespace Metaphor.FieldGeometry;

/// <summary>An item id as the quest table stores it (12-bit id, 4-bit kind, as <c>Reward.bt</c> lays them out) and
/// how many.</summary>
public readonly record struct QuestItem(int Id, int Count);

/// <summary>One quest's row of <c>QuestID.bin</c>: the giver's <c>NpcID.bin</c> index or follower number, its type,
/// deadline, destination map, money, the targets to defeat and their counts, the needed item, the reward items and
/// the royal virtue reward. Null fields are <c>0xffff</c> in the table.</summary>
public sealed record QuestRecord(int Id, int? Npc, int? Follower, int Type, int? LimitDays, int? Month, int? Day,
    int? Map, long Money, IReadOnlyList<QuestItem> Targets, QuestItem? Needs, IReadOnlyList<QuestItem> Rewards,
    int? Virtue, int? VirtuePoints, int Counted);

/// <summary>Reads <c>COMMON/init/data/QuestID.bin</c>: <c>QUEST</c>, a count at <c>+0x8</c>, then
/// <see cref="RowSize"/>-byte rows from <c>+0x10</c>, row <c>n</c> quest <c>n</c> (<c>0x3ca570</c> returns
/// <c>0x10 + id × 0xe0</c>). The offsets are the game's reads (docs/findings/quests-and-bounties-static.md):
/// <c>+0xa</c> to <c>+0xe</c> the day limit and deadline (<c>0x3ca2d0</c>), <c>+0x6</c> the type (<c>0x3c9a80</c>),
/// <c>+0x14</c> the destination map (<c>0x3c9c90</c>), <c>+0x20</c> the money (<c>0x3cce80</c>), <c>+0x30</c> two
/// targets with counts at <c>+0x34</c> (<c>0x3ca690</c>, <c>0x3ca780</c>), <c>+0x38</c> the needed item with its
/// count at <c>+0x3c</c> (<c>0x3ca3e0</c>), <c>+0x40</c> two reward items with counts in the low bytes at
/// <c>+0x44</c> (<c>0x3cce80</c>); the giver at <c>+0x0</c> and <c>+0x2</c> and the virtue at <c>+0x48</c> and
/// <c>+0x4c</c> are read from the data and the 010 template only. On game build 548ddc95… (Steam build 18330018).</summary>
public static class QuestTable
{
    /// <summary>Where the table is in the archive.</summary>
    public const string Path = "COMMON/init/data/QuestID.bin";

    /// <summary>One row's bytes.</summary>
    public const int RowSize = 0xe0;

    private const int HeaderSize = 0x10;
    private const ushort None = 0xffff;
    private static ReadOnlySpan<byte> Magic => "QUEST"u8;

    /// <summary>The quests the table defines (a row whose <c>+0x1a</c> holds its own number, quest 0 left out), in
    /// number order; null when the bytes aren't the table.</summary>
    public static IReadOnlyList<QuestRecord>? Parse(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < HeaderSize || !bytes.StartsWith(Magic))
        {
            return null;
        }
        var count = BinaryPrimitives.ReadUInt32LittleEndian(bytes[8..]);
        if ((ulong)count * RowSize > (ulong)(bytes.Length - HeaderSize))
        {
            return null;
        }
        var quests = new List<QuestRecord>();
        for (var id = 1; id < count; id++)
        {
            var row = bytes.Slice(HeaderSize + (id * RowSize), RowSize);
            if (BinaryPrimitives.ReadUInt16LittleEndian(row[0x1a..]) != id)
            {
                continue;
            }
            quests.Add(new(id, U16(row, 0x0), U16(row, 0x2), BinaryPrimitives.ReadUInt16LittleEndian(row[0x6..]),
                U16(row, 0xa), U16(row, 0xc), U16(row, 0xe), U16(row, 0x14) is { } map && map != 0 ? map : null,
                BinaryPrimitives.ReadUInt32LittleEndian(row[0x20..]), Items(row, 0x30, 0x34, false),
                U16(row, 0x38) is { } needed ? new QuestItem(needed, BinaryPrimitives.ReadUInt16LittleEndian(row[0x3c..])) : null,
                Items(row, 0x40, 0x44, true), U16(row, 0x48), U16(row, 0x4c), BinaryPrimitives.ReadUInt16LittleEndian(row[0x1e..])));
        }
        return quests;
    }

    // Two ids from idAt with their counts from countAt (a byte each for the rewards, as 0x3cce80 adds them).
    private static List<QuestItem> Items(ReadOnlySpan<byte> row, int idAt, int countAt, bool byteCounts)
    {
        var items = new List<QuestItem>();
        for (var i = 0; i < 2; i++)
        {
            if (U16(row, idAt + (2 * i)) is { } id)
            {
                var count = BinaryPrimitives.ReadUInt16LittleEndian(row[(countAt + (2 * i))..]);
                items.Add(new(id, byteCounts ? count & 0xff : count));
            }
        }
        return items;
    }

    private static int? U16(ReadOnlySpan<byte> row, int at) =>
        BinaryPrimitives.ReadUInt16LittleEndian(row[at..]) is var v && v != None ? v : null;
}

/// <summary>One bounty counter row: its record number, its quest and the story flag it needs to be listed (null for
/// none).</summary>
public readonly record struct BountyRow(int Row, int Quest, int? Flag);

/// <summary>Reads <c>COMMON/init/data/BountyCounter.bin</c>: <c>BOUNTYC</c>, a count at <c>+0x8</c>, then
/// <see cref="RowSize"/>-byte rows from <c>+0x10</c>, each a quest number (<c>u16 +0x0</c>, <c>0xffff</c> for an
/// empty row) and the flag <c>0xe5e990</c> tests before listing it (<c>u16 +0x2</c>)
/// (docs/findings/bounty-counter-rows-and-tables-static.md). On game build 548ddc95… (Steam build 18330018).</summary>
public static class BountyCounterTable
{
    /// <summary>Where the table is in the archive.</summary>
    public const string Path = "COMMON/init/data/BountyCounter.bin";

    /// <summary>One row's bytes.</summary>
    public const int RowSize = 0x40;

    private const int HeaderSize = 0x10;
    private static ReadOnlySpan<byte> Magic => "BOUNTYC"u8;

    /// <summary>The filled rows, in order; null when the bytes aren't the table.</summary>
    public static IReadOnlyList<BountyRow>? Parse(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < HeaderSize || !bytes.StartsWith(Magic))
        {
            return null;
        }
        var count = BinaryPrimitives.ReadUInt32LittleEndian(bytes[8..]);
        if ((ulong)count * RowSize > (ulong)(bytes.Length - HeaderSize))
        {
            return null;
        }
        var rows = new List<BountyRow>();
        for (var i = 0; i < count; i++)
        {
            var row = bytes.Slice(HeaderSize + (i * RowSize), RowSize);
            var quest = BinaryPrimitives.ReadUInt16LittleEndian(row);
            var flag = BinaryPrimitives.ReadUInt16LittleEndian(row[2..]);
            if (quest != 0xffff)
            {
                rows.Add(new(i, quest, flag == 0xffff ? null : flag));
            }
        }
        return rows;
    }
}
