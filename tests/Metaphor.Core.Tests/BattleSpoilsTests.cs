using Metaphor.Core.Battle;

namespace Metaphor.Core.Tests;

/// <summary>#166: the results screen's items in its rewards record, at the offsets
/// docs/findings/battle-results-screen-spoils-static.md gives. Made-up item IDs.</summary>
[Trait("Category", "Unit")]
public sealed class BattleSpoilsTests
{
    // The setup's array: every unused entry is 0xffff, filled entries are an ID's int and a count byte.
    private static byte[] Record(uint count, params (int Id, byte Count)[] items)
    {
        var record = new byte[BattleSpoils.Length];
        BitConverter.GetBytes(count).CopyTo(record, BattleSpoils.CountOffset);
        for (var index = 0; index < BattleSpoils.Max; index++)
        {
            var at = BattleSpoils.FirstOffset + (index * BattleSpoils.EntrySize);
            var (id, number) = index < items.Length ? items[index] : (BattleSpoils.Unused, (byte)0);
            BitConverter.GetBytes(id).CopyTo(record, at);
            record[at + 4] = number;
        }
        return record;
    }

    [Fact]
    public void TheCountedEntriesAreReadInOrder()
    {
        var record = Record(2, (0x4003, 1), (0x6010, 3));

        Assert.Equal([new BattleSpoil(0x4003, 1), new BattleSpoil(0x6010, 3)], BattleSpoils.Read(record));
    }

    [Fact]
    public void NoItemsReadNone() => Assert.Empty(BattleSpoils.Read(Record(0)));

    [Fact]
    public void UnusedAndZeroEntriesAreSkipped()
    {
        var record = Record(3, (0x4003, 1), (0, 1), (BattleSpoils.Unused, 1));

        Assert.Equal([new BattleSpoil(0x4003, 1)], BattleSpoils.Read(record));
    }

    [Fact]
    public void ACountPastTheArraysCapacityReadsNone() =>
        Assert.Empty(BattleSpoils.Read(Record(BattleSpoils.Max + 1, (0x4003, 1))));

    [Fact]
    public void AShortRecordReadsNone() =>
        Assert.Empty(BattleSpoils.Read(Record(1, (0x4003, 1)).AsSpan(..^1)));

    // The array sits after the four kinds' twelve ints (docs/findings/battle-results-screen-spoils-static.md).
    [Fact]
    public void TheArrayFollowsTheFourKinds() => Assert.True(BattleSpoils.CountOffset >= BattleResultNumbers.Length);
}
