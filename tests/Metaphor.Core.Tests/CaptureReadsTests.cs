using System.Buffers.Binary;

namespace Metaphor.Core.Tests;

/// <summary>The session probes' reads (#1061): #937's battle item rows through fake memory reads, and #935's archetype
/// wrapper. Made-up addresses and values.</summary>
[Trait("Category", "Unit")]
public sealed class CaptureReadsTests
{
    private const long Choice = 0x5000;

    // The choice from +0x23e8 as docs/findings/battle-item-list-rows-hold-item-ids-static.md lays it out: the
    // StaticArray<datItemContents_tag,511>'s vtable, its uint count at +0x23f0, 4 bytes the array doesn't use, then the
    // 8-byte rows inline from +0x23f8. The unused bytes hold the high half of the 2026-11-29 capture's end=0x430220110000000b.
    private readonly byte[] memory = new byte[0x10 + CaptureLines.BattleItemCapacity * CaptureLines.BattleItemRowSize];
    private readonly List<(long At, int Length)> byteReads = [];
    private bool headerReadable = true;

    public CaptureReadsTests()
    {
        BinaryPrimitives.WriteInt64LittleEndian(memory, 0x1421cb5e0);
        BinaryPrimitives.WriteUInt32LittleEndian(memory.AsSpan(8), 2);
        BinaryPrimitives.WriteUInt32LittleEndian(memory.AsSpan(12), 0x43022011);
        WriteRow(0, 0x4001, 3);
        WriteRow(1, 0x4002, 1);
    }

    private void WriteRow(int index, int id, int quantity)
    {
        var at = 0x10 + index * CaptureLines.BattleItemRowSize;
        BinaryPrimitives.WriteInt32LittleEndian(memory.AsSpan(at), id);
        BinaryPrimitives.WriteInt32LittleEndian(memory.AsSpan(at + 4), quantity);
    }

    private bool Bytes(long at, byte[] into)
    {
        byteReads.Add((at, into.Length));
        var from = at - (Choice + CaptureLines.BattleItemArrayOffset);
        if (from < 0 || from + into.Length > memory.Length || (from == 0 && !headerReadable))
        {
            return false;
        }
        memory.AsSpan((int)from, into.Length).CopyTo(into);
        return true;
    }

    [Fact]
    public void BattleItemsReadsTheCountAndTheInlineRows()
    {
        var line = CaptureReads.BattleItems(Choice, 1, Bytes);

        Assert.Equal([(Choice + 0x23e8, 16), (Choice + 0x23f8, 16)], byteReads);
        Assert.Equal(
            "battle-items choice=0x5000 focus=1 array=0x1421cb5e0 count=2 rows=0x4001:3,0x4002:1 focused=0x4002:1",
            line);
    }

    [Fact]
    public void BattleItemsReadsNoRowsPastTheArraysCapacity()
    {
        BinaryPrimitives.WriteUInt32LittleEndian(memory.AsSpan(8), CaptureLines.BattleItemCapacity + 1);

        Assert.EndsWith("count=512 rows=? focused=?", CaptureReads.BattleItems(Choice, 0, Bytes));
        Assert.Single(byteReads);
    }

    [Fact]
    public void BattleItemsGivesNoLineWhenTheHeaderIsUnreadable()
    {
        headerReadable = false;

        Assert.Null(CaptureReads.BattleItems(Choice, 0, Bytes));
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
