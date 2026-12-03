using System.Buffers.Binary;
using Metaphor.Core.Battle;

namespace Metaphor.Core.Tests;

/// <summary>Finding the battle's enemy records on the stack of the thread fetching an enemy name (#253). Made-up
/// addresses only.</summary>
[Trait("Category", "Unit")]
public sealed class StackUnitsTests
{
    private const int RecordBytes = 0x100;
    private static readonly long[] Records = [0x2000_0000, 0x2000_1000, 0x2000_2000];

    private static byte[] Stack(params long[] words)
    {
        var bytes = new byte[words.Length * 8];
        for (var i = 0; i < words.Length; i++)
        {
            BinaryPrimitives.WriteInt64LittleEndian(bytes.AsSpan(i * 8), words[i]);
        }
        return bytes;
    }

    [Fact]
    public void EachWordPointingAtOrIntoARecordIsFoundInStackOrder()
    {
        var stack = Stack(0x7ff0_0000, Records[2] + 0x10, 0, Records[0], 0x1234);

        Assert.Equal(
            [new StackUnit(2, 8, 0x10), new StackUnit(0, 24, 0)],
            StackUnits.Find(stack, Records, RecordBytes));
    }

    [Fact]
    public void WordsPastARecordOrBeforeItAreNotUnits()
    {
        var stack = Stack(Records[1] + RecordBytes, Records[1] - 8, 0);

        Assert.Empty(StackUnits.Find(stack, Records, RecordBytes));
    }

    [Fact]
    public void NoRecordsOrAnEmptySlotFindNothing()
    {
        Assert.Empty(StackUnits.Find(Stack(Records[0]), [], RecordBytes));
        Assert.Empty(StackUnits.Find(Stack(0, 8), [0, 0], RecordBytes));
    }

    [Fact]
    public void AWordInTwoRecordsRangesIsTheOneItPointsNearestTheStartOf()
    {
        long[] close = [0x2000_0000, 0x2000_0080];

        Assert.Equal([new StackUnit(1, 0, 0x10)], StackUnits.Find(Stack(close[1] + 0x10), close, RecordBytes));
    }

    [Fact]
    public void TheLatestListIsKeptAndHandedOn()
    {
        var next = new Recorded();
        var latest = new LatestEnemyRecords(next);
        Assert.Empty(latest.Records);

        latest.Enemies(0x10, Records);
        latest.Enemies(0x10, [Records[1]]);

        Assert.Equal([Records[1]], latest.Records);
        Assert.Equal(2, next.Lists);
    }

    private sealed class Recorded : IBattleEnemyObserver
    {
        public int Lists { get; private set; }

        public void Enemies(long package, IReadOnlyList<long> records) => Lists++;
    }

    [Fact]
    public void AtMostTheCapIsGiven()
    {
        var stack = Stack([.. Enumerable.Repeat(Records[0], StackUnits.MaxFound + 3)]);

        Assert.Equal(StackUnits.MaxFound, StackUnits.Find(stack, Records, RecordBytes).Count);
    }
}
