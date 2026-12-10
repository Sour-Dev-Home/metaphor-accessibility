using System.Buffers.Binary;
using Metaphor.Core.Menus;

namespace Metaphor.Core.Tests.Menus;

/// <summary>The quest reward table: each quest's money reward by its record's position, in <c>QuestID.bin</c>'s layout
/// (docs/findings/bounty-counter-rows-and-tables-static.md). Made-up records and rewards only.</summary>
[Trait("Category", "Unit")]
public sealed class QuestRewardTableTests
{
    // Quest 0 pays 0xffffffff as the file's first record does; a record that pays nothing may carry another number.
    private static byte[] Records(params (int Number, uint Reward)[] records)
    {
        var bytes = new byte[QuestRewardTable.Start + (records.Length * QuestRewardTable.RecordSize)];
        "QUEST"u8.CopyTo(bytes);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(8), (uint)records.Length);
        for (var quest = 0; quest < records.Length; quest++)
        {
            var at = QuestRewardTable.Start + (quest * QuestRewardTable.RecordSize);
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(at + QuestRewardTable.NumberOffset),
                (ushort)records[quest].Number);
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(at + QuestRewardTable.RewardOffset), records[quest].Reward);
        }
        return bytes;
    }

    private static readonly byte[] Sample = Records((0, uint.MaxValue), (1, 2000), (1, 0), (3, 50000));

    [Fact]
    public void EachQuestReadsItsOwnRecordsReward()
    {
        var table = QuestRewardTable.Parse(Sample)!;

        Assert.Equal(4, table.Count);
        Assert.Equal(2000, table.Reward(1));
        Assert.Equal(50000, table.Reward(3));
    }

    [Theory]
    [InlineData(0)] // the unused first record
    [InlineData(2)] // pays nothing, and carries quest 1's number
    [InlineData(4)] // past the table
    [InlineData(-1)]
    public void AQuestThatPaysNothingOrIsntThereHasNoReward(int quest) =>
        Assert.Null(QuestRewardTable.Parse(Sample)!.Reward(quest));

    [Fact]
    public void ARecordThatPaysUnderAnotherNumberIsNotTheLayout() =>
        Assert.Null(QuestRewardTable.Parse(Records((0, 0), (2, 1000))));

    [Fact]
    public void BytesThatArentTheirCountOfRecordsAreNotTheLayout()
    {
        Assert.Null(QuestRewardTable.Parse(Sample.AsSpan(0, Sample.Length - 1)));
        Assert.Null(QuestRewardTable.Parse([.. Sample, 0]));
        var renamed = Sample.ToArray();
        renamed[0] = (byte)'X';
        Assert.Null(QuestRewardTable.Parse(renamed));
        Assert.Null(QuestRewardTable.Parse([]));
    }
}
