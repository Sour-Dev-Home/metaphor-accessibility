using System.Buffers.Binary;

namespace Metaphor.Core.Tests;

/// <summary>The session probes' reads (#1061): #937's battle item rows through fake memory reads, and #935's archetype
/// wrapper. Made-up addresses and values.</summary>
[Trait("Category", "Unit")]
public sealed class CaptureReadsTests
{
    private const long Choice = 0x5000;
    private readonly Dictionary<long, long> pointers = [];
    private readonly List<(long At, int Length)> byteReads = [];

    private long? Pointer(long at) => pointers.TryGetValue(at, out var value) ? value : null;

    private bool Bytes(long at, byte[] into)
    {
        byteReads.Add((at, into.Length));
        BinaryPrimitives.WriteInt32LittleEndian(into, 0x4001);
        BinaryPrimitives.WriteInt32LittleEndian(into.AsSpan(4), 2);
        return true;
    }

    [Fact]
    public void BattleItemsReadsTheRowsBetweenTheTwoWords()
    {
        pointers[Choice + CaptureLines.BattleItemRowsOffset] = 0x9000;
        pointers[Choice + CaptureLines.BattleItemRowsEndOffset] = 0x9010;

        var line = CaptureReads.BattleItems(Choice, 0, Pointer, Bytes);

        Assert.Equal([(0x9000L, 16)], byteReads);
        Assert.StartsWith("battle-items choice=0x5000 focus=0 begin=0x9000 end=0x9010 rows=0x4001:2,0x0:0", line);
    }

    [Fact]
    public void BattleItemsReadsNoRowsWhenTheWordsGiveNoCount()
    {
        pointers[Choice + CaptureLines.BattleItemRowsOffset] = 0x9000;
        pointers[Choice + CaptureLines.BattleItemRowsEndOffset] = 0x9000 + 1000 * 8;

        Assert.EndsWith("rows=? focused=?", CaptureReads.BattleItems(Choice, 0, Pointer, Bytes));
        Assert.Empty(byteReads);
    }

    [Fact]
    public void BattleItemsGivesNoLineWhenAWordIsUnreadable()
    {
        pointers[Choice + CaptureLines.BattleItemRowsOffset] = 0x9000;

        Assert.Null(CaptureReads.BattleItems(Choice, 0, Pointer, Bytes));
    }

    [Fact]
    public void ArchetypeCapturePassesTheReadThroughAndLogsEachUnitOnlyWhenItChanged()
    {
        var units = new Units();
        var logged = new List<string>();
        var capture = new ArchetypeCapture(units, logged.Add);

        var first = capture.Read(3);
        capture.Read(3);
        units.Bytes[0] = 9;
        capture.Read(3);
        capture.Read(4);

        Assert.Same(units.Bytes, first);
        Assert.Equal(units.LastUnit, capture.LastUnit);
        Assert.Equal(
            ["archetype-rank unit=3 current=0 rank=? used=-", "archetype-rank unit=3 current=9 rank=? used=-",
                "archetype-rank unit=4 bytes=?"],
            logged);
    }

    private sealed class Units : IUnitArchetypes
    {
        public byte[] Bytes { get; } = new byte[ArchetypeRank.Length];

        public int LastUnit => 11;

        public byte[]? Read(int unit) => unit == 3 ? Bytes : null;
    }
}
