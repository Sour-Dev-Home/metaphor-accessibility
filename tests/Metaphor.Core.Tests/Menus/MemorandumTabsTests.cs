using System.Buffers.Binary;
using Metaphor.Core.Menus;

namespace Metaphor.Core.Tests.Menus;

/// <summary>The Memorandum list's tabs (#1726): the shown tabs' array read from the choice, each entry number's
/// category, and a tab's place among those shown. The runs are build 548ddc95's (docs/findings/memorandum-tabs-static.md),
/// each tab's first number as the by-ear log of 2026-12-06 showed it at row 1.</summary>
[Trait("Category", "Unit")]
public sealed class MemorandumTabsTests
{
    private static byte[] Tabs(int count, params int[] categories)
    {
        var bytes = new byte[MemorandumTabs.Length];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, count);
        for (var i = 0; i < categories.Length; i++)
        {
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(8 + (4 * i)), categories[i]);
        }
        return bytes;
    }

    [Fact]
    public void TheShownTabsBecomeAMaskOfTheirCategories()
    {
        Assert.Equal(0b11111, MemorandumTabs.MaskOf(Tabs(5, 0, 1, 2, 3, 4)));
        Assert.Equal(0b00101, MemorandumTabs.MaskOf(Tabs(2, 0, 2)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    [InlineData(-1)]
    public void ACountThatIsNoTabsReadsAsUnknown(int count) =>
        Assert.Null(MemorandumTabs.MaskOf(Tabs(count, 0, 1, 2, 3, 4)));

    [Fact]
    public void ANumberThatIsNoCategoryOrComesTwiceReadsAsUnknown()
    {
        Assert.Null(MemorandumTabs.MaskOf(Tabs(2, 0, 5)));
        Assert.Null(MemorandumTabs.MaskOf(Tabs(2, 1, 1)));
        Assert.Null(MemorandumTabs.MaskOf(new byte[MemorandumTabs.Length - 1]));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(45, 1)]
    [InlineData(46, 0)]
    [InlineData(80, 0)]
    [InlineData(81, 2)]
    [InlineData(135, 2)]
    [InlineData(136, 3)]
    [InlineData(240, 3)]
    [InlineData(241, 4)]
    [InlineData(268, 4)]
    public void EachEntryNumberIsInItsCategorysRun(int entry, int category) =>
        Assert.Equal(category, MemorandumTabs.CategoryOf(entry));

    [Theory]
    [InlineData(-1)]
    [InlineData(269)]
    public void ANumberPastTheRunsHasNoCategory(int entry) => Assert.Null(MemorandumTabs.CategoryOf(entry));

    [Fact]
    public void ATabsPlaceCountsOnlyTheTabsShown()
    {
        Assert.Equal((1, 5), MemorandumTabs.PlaceOf(0, 0b11111));
        Assert.Equal((5, 5), MemorandumTabs.PlaceOf(4, 0b11111));
        Assert.Equal((2, 2), MemorandumTabs.PlaceOf(2, 0b00101));
        Assert.Null(MemorandumTabs.PlaceOf(1, 0b00101));
    }

    [Fact]
    public void EachTabIsNamedByItsSystemMessage()
    {
        Assert.Equal("System_Memorandum_Category_01", MemorandumTabs.Label(0));
        Assert.Equal("System_Memorandum_Category_05", MemorandumTabs.Label(4));
    }
}
