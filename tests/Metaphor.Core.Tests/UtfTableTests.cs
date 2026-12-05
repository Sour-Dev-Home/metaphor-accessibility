using System.Buffers.Binary;

namespace Metaphor.Core.Tests;

/// <summary>The <c>@UTF</c> reader's data and float columns (#1619 item 4): an ACB nests its tables in data columns
/// (docs/raw-sources/cri-acb-cue-tables-2026-12-05.md). Made-up tables; no game data.</summary>
[Trait("Category", "Unit")]
public sealed class UtfTableTests
{
    private static UtfTable Parse(IReadOnlyList<UtfColumn> columns, IReadOnlyList<object[]> rows) =>
        UtfTable.Parse(UtfTableBuilder.Table(columns, rows)) ?? throw new InvalidOperationException("didn't parse");

    [Fact]
    public void ADataColumnGivesEachRowItsOwnBytes()
    {
        var table = Parse([new("Blob", 11, true)], [[new byte[] { 1, 2, 3 }], [new byte[] { 9 }]]);

        Assert.Equal([1, 2, 3], table.Data(0, "Blob"));
        Assert.Equal([9], table.Data(1, "Blob"));
    }

    [Fact]
    public void AnEmptyDataValueIsEmptyNotNull()
    {
        var table = Parse([new("Blob", 11, true)], [[Array.Empty<byte>()]]);

        Assert.Equal(Array.Empty<byte>(), table.Data(0, "Blob"));
    }

    [Fact]
    public void ATableNestedInADataColumnParses()
    {
        var inner = UtfTableBuilder.Table([new("CueId", 4, true)], [[1012u], [1023u]]);
        var outer = UtfTable.Parse(UtfTableBuilder.Header(("CueTable", inner)))!;

        var cues = UtfTable.Parse(outer.Data(0, "CueTable")!);

        Assert.Equal((2, 1023L), (cues!.RowCount, cues.Number(1, "CueId")!.Value));
    }

    [Fact]
    public void ADataDefaultIsSharedByEveryRow()
    {
        var table = Parse([new("Id", 2, true), new("Shared", 11, false, new byte[] { 7, 7 })], [[1], [2]]);

        Assert.Equal([7, 7], table.Data(1, "Shared"));
    }

    [Fact]
    public void DataPastTheTablesEndIsNull()
    {
        var bytes = UtfTableBuilder.Table([new("Blob", 11, true)], [[new byte[] { 1, 2 }]]);
        // The row's size field (rows at +0x20 + one 5-byte column, then offset 4 bytes, size 4 bytes).
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(0x25 + 4), 1000);

        Assert.Null(UtfTable.Parse(bytes)!.Data(0, "Blob"));
    }

    [Fact]
    public void ADataOffsetPastTheTablesEndIsNull()
    {
        var bytes = UtfTableBuilder.Table([new("Blob", 11, true)], [[new byte[] { 1, 2 }]]);
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(0x25), 0xFFFFFFF0);

        Assert.Null(UtfTable.Parse(bytes)!.Data(0, "Blob"));
    }

    [Fact]
    public void DataOfAColumnThatIsntDataOrIsMissingIsNull()
    {
        var table = Parse([new("Id", 4, true)], [[5u]]);

        Assert.Null(table.Data(0, "Id"));
        Assert.Null(table.Data(0, "Nope"));
        Assert.Null(table.Data(1, "Id"));
    }

    [Fact]
    public void AFloatColumnReadsAsReal()
    {
        var table = Parse([new("Bpm", 8, true), new("Id", 2, true)], [[118.5f, 3]]);

        Assert.Equal(118.5f, table.Real(0, "Bpm"));
        Assert.Null(table.Real(0, "Id"));
        Assert.Null(table.Number(0, "Bpm"));
        Assert.Equal(3, table.Number(0, "Id"));
    }

    [Fact]
    public void AColumnPastTheRowWidthStillReadsWhenTheRowsSectionHoldsIt()
    {
        // bgm.acb's header row (build 548ddc95) states a width 24 bytes short of its columns; vgmstream's cri_utf.c
        // allows that while the columns stay inside the rows section.
        var bytes = UtfTableBuilder.Table([new("A", 4, true), new("B", 4, true)], [[1u, 2u]]);
        BinaryPrimitives.WriteUInt16BigEndian(bytes.AsSpan(0x1a), 4);

        Assert.Equal(2, UtfTable.Parse(bytes)!.Number(0, "B"));
    }

    [Fact]
    public void AColumnPastTheRowsSectionIsRefused()
    {
        var bytes = UtfTableBuilder.Table([new("A", 4, true), new("B", 4, true)], [[1u, 2u]]);
        // Three rows 4 bytes apart in an 8-byte rows section: the last row's B would lie in the string pool.
        BinaryPrimitives.WriteUInt16BigEndian(bytes.AsSpan(0x1a), 4);
        BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(0x1c), 3);

        Assert.Null(UtfTable.Parse(bytes));
    }

    [Fact]
    public void HasNamesOnlyTheTablesColumns()
    {
        var table = Parse([new("Id", 4, true)], [[5u]]);

        Assert.True(table.Has("Id"));
        Assert.False(table.Has("Other"));
    }
}
