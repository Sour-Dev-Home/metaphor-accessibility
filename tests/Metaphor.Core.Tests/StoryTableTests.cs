using System.Buffers.Binary;
using Metaphor.Core.Messages;

namespace Metaphor.Core.Tests;

/// <summary>The story table (#1454) names each Story entry's title and pages by label hash, found by the window's id as
/// a position or as the entry's first field. Made-up labels and numbers only.</summary>
[Trait("Category", "Unit")]
public sealed class StoryTableTests
{
    private static string Hex(string label) => MessageLibrary.LabelHash(label);

    // The table's layout (docs/findings/story-list-titles-static.md), unused slots as the empty label's hash.
    internal static byte[] Bytes(params (uint Field, string Title, string[] Pages)[] entries)
    {
        var bytes = new byte[0x10 + entries.Length * 0x60];
        "STORY"u8.CopyTo(bytes);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(8), entries.Length);
        for (var i = 0; i < entries.Length; i++)
        {
            var entry = bytes.AsSpan(0x10 + i * 0x60);
            BinaryPrimitives.WriteUInt32LittleEndian(entry, entries[i].Field);
            Convert.FromHexString(Hex(entries[i].Title)).CopyTo(entry[8..]);
            for (var slot = 0; slot < 4; slot++)
            {
                var label = slot < entries[i].Pages.Length ? entries[i].Pages[slot] : "";
                Convert.FromHexString(Hex(label)).CopyTo(entry[(0x18 + slot * 0x12)..]);
                // The slot's 16-bit number after the hash, which the table reads past.
                BinaryPrimitives.WriteUInt16LittleEndian(entry[(0x28 + slot * 0x12)..], 0xffff);
            }
        }
        return bytes;
    }

    [Fact]
    public void AnEntryNamesItsTitleAndItsUsedPagesInOrder()
    {
        var table = StoryTable.Parse(Bytes((0x2000, "Made_Title_1", ["Made_Page_9", "Made_Page_3"])));

        Assert.Equal(1, table?.Count);
        Assert.Equal(Hex("Made_Title_1"), table?.Entry(0)?.TitleHash);
        Assert.Equal([Hex("Made_Page_9"), Hex("Made_Page_3")], table?.Entry(0)?.PageHashes);
    }

    [Fact]
    public void AnIdIsAPositionFirstThenAnEntrysField()
    {
        var table = StoryTable.Parse(Bytes((0x2000, "Made_Title_1", ["P1"]), (0x1000, "Made_Title_2", ["P2"])));

        Assert.Equal(Hex("Made_Title_2"), table?.Entry(1)?.TitleHash);
        Assert.Equal(Hex("Made_Title_1"), table?.Entry(0x2000)?.TitleHash);
        Assert.Equal(Hex("Made_Title_2"), table?.Entry(0x1000)?.TitleHash);
        Assert.Null(table?.Entry(2));
        Assert.Null(table?.Entry(-1));
    }

    [Fact]
    public void BytesWithoutTheMagicOrShorterThanTheCountAreNoTable()
    {
        var bytes = Bytes((1, "A", []));

        Assert.Null(StoryTable.Parse("TUTO"u8.ToArray().Concat(bytes[4..]).ToArray()));
        Assert.Null(StoryTable.Parse(bytes.AsSpan(..^1)));
        Assert.Null(StoryTable.Parse(bytes.AsSpan(..8)));
    }

    [Fact]
    public async Task TheTutorialSourceReadsTheStoryTableFromTheSameArchive()
    {
        var source = new TutorialTableSource();
        var tutorials = TutorialTableTests.Bytes(("Made_Title_01", ["Made_Page_01_01"]));
        var stories = Bytes((7, "Made_Story_Title", ["Made_Story_Page"]));
        string? said = null;

        await source.LoadInBackground(() => CpkArchiveTests.Archive(
            Split(TutorialTable.ArchivePath, tutorials), Split(StoryTable.ArchivePath, stories)), line => said = line);

        Assert.Equal(Hex("Made_Story_Title"), source.Story?.Entry(0)?.TitleHash);
        Assert.Matches("^tutorial table: 1 tutorials, 1 stories in [0-9]+ ms$", said);
    }

    [Fact]
    public async Task AMissingStoryTableLeavesTheTutorialsAndSaysSo()
    {
        var source = new TutorialTableSource();
        var tutorials = TutorialTableTests.Bytes(("Made_Title_01", ["Made_Page_01_01"]));
        string? said = null;
        string? error = null;

        await source.LoadInBackground(
            () => CpkArchiveTests.Archive(Split(TutorialTable.ArchivePath, tutorials)), line => said = line,
            line => error = line);

        Assert.NotNull(source.Table);
        Assert.Null(source.Story);
        Assert.Null(error);
        Assert.Matches($"^tutorial table: 1 tutorials, no readable {StoryTable.ArchivePath} in [0-9]+ ms$", said);
    }

    private static (string Dir, string Name, byte[] Data, int ExtractSize) Split(string path, byte[] data)
    {
        var slash = path.LastIndexOf('/');
        return (path[..slash], path[(slash + 1)..], data, data.Length);
    }
}
