using Metaphor.Core.Menus;

namespace Metaphor.Core.Tests.Menus;

/// <summary>The Memorandum list's entry numbers (#1087): a row's number is read only when the list's count holds it, so
/// another tab's numbers past the count are never read.</summary>
[Trait("Category", "Unit")]
public sealed class MemorandumListTests
{
    [Theory]
    [InlineData(0, 2, 0x9a0)]
    [InlineData(1, 2, 0x9a4)]
    [InlineData(272, 273, 0xde0)]
    public void ARowInsideTheCountIsReadFourBytesPerRow(int row, int count, int offset) =>
        Assert.Equal(offset, MemorandumList.EntryOffset(row, count));

    [Theory]
    [InlineData(2, 2)]
    [InlineData(-1, 2)]
    [InlineData(0, 0)]
    [InlineData(0, MemorandumList.MaxRows + 1)]
    public void ARowPastTheCountOrAnUnlikelyCountReadsNothing(int row, int count) =>
        Assert.Null(MemorandumList.EntryOffset(row, count));

    [Fact]
    public void AnUnreadCountReadsNothing() => Assert.Null(MemorandumList.EntryOffset(0, null));
}
