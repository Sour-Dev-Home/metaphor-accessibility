namespace Metaphor.Core.Battle;

/// <summary>One item a won battle's results screen shows (#166): its item ID and the number beside it.</summary>
public readonly record struct BattleSpoil(int ItemId, int Count);

/// <summary>The items in the results screen's rewards record (#166), after <see cref="BattleResultNumbers"/>' four
/// kinds: a <c>fw::StaticArray&lt;ResultLayout::InfoItem::ItemInfo,5&gt;</c> whose count is at
/// <see cref="CountOffset"/> and whose entries, <see cref="EntrySize"/> bytes each, start at <see cref="FirstOffset"/>:
/// the item ID's <c>int</c>, then a byte the line fill passes to the row as its number.</summary>
/// <remarks>Build 548ddc95… (Steam build 18330018), static only
/// (docs/findings/battle-results-screen-spoils-static.md): the results setup <c>0xf1de90</c> appends each non-zero item
/// of its input, up to <see cref="Max"/>, and the line fill <c>0xb257b0</c> gives each one of five item rows in that
/// order. That the number is the item's count is <c>[NEEDS VERIFICATION]</c> by ear.</remarks>
public static class BattleSpoils
{
    /// <summary>The array's count, a <c>uint</c>.</summary>
    public const int CountOffset = 0x38;

    /// <summary>The first entry.</summary>
    public const int FirstOffset = 0x40;

    /// <summary>One entry's size: the ID's <c>int</c>, the number's byte, then three zero bytes.</summary>
    public const int EntrySize = 8;

    /// <summary>The array's capacity, and the screen's item rows.</summary>
    public const int Max = 5;

    /// <summary>How many bytes of the record are read: through the last entry.</summary>
    public const int Length = FirstOffset + (Max * EntrySize);

    /// <summary>The ID an unused entry holds.</summary>
    public const int Unused = 0xffff;

    /// <summary>The items in <paramref name="record"/>, in the screen's order; none when it is shorter than
    /// <see cref="Length"/> or its count is out of range.</summary>
    public static IReadOnlyList<BattleSpoil> Read(ReadOnlySpan<byte> record)
    {
        if (record.Length < Length)
        {
            return [];
        }
        var count = BitConverter.ToUInt32(record[CountOffset..]);
        if (count > Max)
        {
            return [];
        }
        var spoils = new List<BattleSpoil>();
        for (var index = 0; index < (int)count; index++)
        {
            var entry = record[(FirstOffset + (index * EntrySize))..];
            var id = BitConverter.ToInt32(entry);
            if (id is > 0 and not Unused)
            {
                spoils.Add(new BattleSpoil(id, entry[4]));
            }
        }
        return spoils;
    }
}
