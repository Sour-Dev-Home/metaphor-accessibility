using Metaphor.Core.Menus;

namespace Metaphor.Core.Tests.Menus;

/// <summary>The shop list's row records (#197): a record is read only when the list's count holds it, and a row says
/// its price and owned count only when both read sensibly and it is an item.</summary>
[Trait("Category", "Unit")]
public sealed class ShopRowsTests
{
    [Theory]
    [InlineData(0, 14, 0x64e0)]
    [InlineData(2, 14, 0x64e0 + 2 * 0x68)]
    [InlineData(13, 14, 0x64e0 + 13 * 0x68)]
    public void ARowInsideTheCountIsAFixedSizeRecordFromTheFirst(int row, int count, int offset) =>
        Assert.Equal(offset, ShopRows.RecordOffset(row, count));

    [Theory]
    [InlineData(14, 14)]
    [InlineData(-1, 14)]
    [InlineData(0, 0)]
    [InlineData(0, 1537)]
    [InlineData(0, null)]
    public void ARowPastTheCountOrAnUnreadableCountIsNotRead(int row, int? count) =>
        Assert.Null(ShopRows.RecordOffset(row, count));

    [Fact]
    public void ARecordReadsTheItemOwnedCountAndPrice()
    {
        var bytes = Record(item: 0x1002, owned: 3, price: 120);

        Assert.Equal(new ShopRow(0x1002, 3, 120), ShopRows.Parse(bytes));
    }

    [Theory]
    [InlineData(256, 120)]
    [InlineData(-1, 120)]
    [InlineData(3, -5)]
    public void ARecordWhoseOwnedCountOrPriceIsOutOfRangeIsNotARow(int owned, int price) =>
        Assert.Null(ShopRows.Parse(Record(0x1002, owned, price)));

    [Fact]
    public void AShortReadIsNotARow() => Assert.Null(ShopRows.Parse(new byte[8]));

    [Fact]
    public void ARowSaysItsPriceInMoneyThenTheOwnedCount() =>
        Assert.Equal("120 money, owned 3", new ShopRow(0x1002, 3, 120).Spoken);

    [Fact]
    public void TheSellAllRowSaysItsTotal() =>
        Assert.Equal("total 900 money", new ShopRow(ShopRows.NoItem, 0, 900).Spoken);

    [Fact]
    public void OnlyTheSellAllRowHasATotalForTheDetailsKey()
    {
        Assert.Equal("Total 900 money", new ShopRow(ShopRows.NoItem, 0, 900).SellAllTotal);
        Assert.Null(new ShopRow(0x1002, 3, 120).SellAllTotal);
    }

    [Fact]
    public void TheQuantityStepSaysTheCountAndTheTotal() =>
        Assert.Equal("3, total 360 money", ShopRows.Quantity(3, 120));

    [Fact]
    public void ATotalPastAnIntIsStillSaid() =>
        Assert.Equal("99, total 212600881053 money", ShopRows.Quantity(99, int.MaxValue));

    [Theory]
    [InlineData(-1, 120)]
    [InlineData(2, -1)]
    public void AnUnreadableQuantityStepSaysNothing(int count, int price) => Assert.Null(ShopRows.Quantity(count, price));

    private static byte[] Record(int item, int owned, int price)
    {
        var bytes = new byte[ShopRows.ReadLength];
        BitConverter.TryWriteBytes(bytes.AsSpan(0), item);
        BitConverter.TryWriteBytes(bytes.AsSpan(ShopRows.OwnedOffset), owned);
        BitConverter.TryWriteBytes(bytes.AsSpan(ShopRows.PriceOffset), price);
        return bytes;
    }
}
