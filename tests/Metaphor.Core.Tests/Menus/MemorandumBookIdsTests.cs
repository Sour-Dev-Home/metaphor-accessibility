using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using Metaphor.Core.Menus;

namespace Metaphor.Core.Tests.Menus;

/// <summary>The Memorandum's entry numbers name their titles through <c>BookIDTable.bin</c> (#1087): entry n's row holds
/// the MD5 of its title's label. The pairs are the by-ear session of 2026-12-05 (run 2): the History tab's entries 98 and
/// 94 and the People tab's first entry, 136, against the labels of the titles the screen showed. Made-up table otherwise.
/// </summary>
[Trait("Category", "Unit")]
public sealed class MemorandumBookIdsTests
{
    /// <summary>A table in the game's layout: the magic, the row count at <c>+0x10</c>, rows from <c>+0x18</c> of a
    /// <c>u16</c> entry number and the 16-byte MD5 of a label.</summary>
    internal static byte[] Table(IReadOnlyList<string> labels)
    {
        var bytes = new byte[0x18 + (18 * labels.Count)];
        Encoding.ASCII.GetBytes("BOOKIDTABLEC").CopyTo(bytes, 0);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(0x10), (uint)labels.Count);
        for (var entry = 0; entry < labels.Count; entry++)
        {
            var row = bytes.AsSpan(0x18 + (18 * entry));
            BinaryPrimitives.WriteUInt16LittleEndian(row, (ushort)entry);
#pragma warning disable CA5351 // The game's own label hash, not a security use.
            MD5.HashData(Encoding.UTF8.GetBytes(labels[entry])).CopyTo(row[2..]);
#pragma warning restore CA5351
        }
        return bytes;
    }

    /// <summary>137 entries, each labelled by its own number, but for the three heard on 2026-12-05.</summary>
    internal static string[] HeardLabels()
    {
        var labels = Enumerable.Range(0, 137).Select(entry => $"Memorandum_Message_Title_{entry + 300}").ToArray();
        labels[94] = "Memorandum_Message_Title_120";
        labels[98] = "Memorandum_Message_Title_269";
        labels[136] = "Memorandum_Message_Title_09";
        return labels;
    }

    [Theory]
    [InlineData(98, "Memorandum_Message_Title_269")]
    [InlineData(94, "Memorandum_Message_Title_120")]
    [InlineData(136, "Memorandum_Message_Title_09")]
    public void AnEntryNamesTheLabelItsRowHashes(int entry, string label)
    {
        var table = MemorandumBookIds.Parse(Table(HeardLabels()));

        Assert.NotNull(table);
        Assert.True(table.Names(entry, label));
    }

    [Theory]
    [InlineData(98, "Memorandum_Message_Title_98")]
    [InlineData(98, "Memorandum_Message_Title_99")]
    [InlineData(136, "Memorandum_Message_Title_136")]
    [InlineData(137, "Memorandum_Message_Title_09")]
    [InlineData(-1, "Memorandum_Message_Title_09")]
    public void AnotherLabelOrAnEntryPastTheTableNamesNothing(int entry, string label) =>
        Assert.False(MemorandumBookIds.Parse(Table(HeardLabels()))!.Names(entry, label));

    [Fact]
    public void ATableOfAnotherShapeIsNotRead()
    {
        var table = Table(HeardLabels());

        Assert.Null(MemorandumBookIds.Parse(table.AsSpan(0, table.Length - 1)));
        Assert.Null(MemorandumBookIds.Parse(table.AsSpan(0, 0x10)));
        table[0] = (byte)'X';
        Assert.Null(MemorandumBookIds.Parse(table));
    }

    [Fact]
    public void RowsOutOfOrderAreNotRead()
    {
        var table = Table(HeardLabels());
        BinaryPrimitives.WriteUInt16LittleEndian(table.AsSpan(0x18 + 18), 5);

        Assert.Null(MemorandumBookIds.Parse(table));
    }

    [Fact]
    public async Task TheSourceReadsTheTableFromTheArchiveOnce()
    {
        List<string> lines = [];
        var file = Table(HeardLabels());
        var source = new MemorandumBookIdSource(
            () => CpkArchiveTests.Archive(("COMMON/ui/Memorandum", "BookIDTable.bin", file, file.Length)), lines.Add);

        Assert.Null(source.Table);
        await source.Start();

        Assert.True(source.Table?.Names(98, "Memorandum_Message_Title_269"));
        Assert.StartsWith("memorandum table: 137 entries", Assert.Single(lines), StringComparison.Ordinal);
        Assert.True(source.Start().IsCompleted);
    }

    [Fact]
    public async Task TheSourceSaysWhenTheTableIsMissing()
    {
        List<string> lines = [];
        var source = new MemorandumBookIdSource(
            () => CpkArchiveTests.Archive(("COMMON/ui/Memorandum", "BookTable.bin", new byte[4], 4)), lines.Add);

        await source.Start();

        Assert.Null(source.Table);
        Assert.Equal("memorandum table: no readable BookIDTable.bin in the archive", Assert.Single(lines));
    }

    [Fact]
    public void TheTableIsReadFromTheMemorandumFolder() =>
        Assert.Equal("COMMON/ui/Memorandum/BookIDTable.bin", MemorandumBookIds.ArchivePath);
}
