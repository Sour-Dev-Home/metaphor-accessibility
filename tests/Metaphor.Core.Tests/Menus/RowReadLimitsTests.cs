using Metaphor.Core.Menus;
using Metaphor.Hooks;

namespace Metaphor.Core.Tests.Menus;

// The hook layer's own limits on the row reads CursorScreens asks for (#1399): src/Metaphor.Hooks/RowReadLimits.cs,
// compiled into this project by its project file, since the hook layer targets Windows and these tests don't.
public class RowReadLimitsTests
{
    private const int Owner = 0x7000_0000;

    // Every owner offset the check reads, and what each read returns: the count at the rule's count offset, the row's
    // offset itself everywhere else.
    private sealed class FakeOwner(int count)
    {
        public List<int> Read { get; } = [];

        public int? ReadAt(int at)
        {
            Read.Add(at);
            return at == CountAt ? count : at;
        }

        public int CountAt { get; init; }
    }

    public static TheoryData<string, int> RealRowReads()
    {
        var data = new TheoryData<string, int>();
        foreach (var rule in CursorScreens.Rules)
        {
            if (rule.RowId is not null)
            {
                data.Add(rule.Id.ToString(), 0);
            }
            if (rule.RowItemId is not null)
            {
                data.Add(rule.Id.ToString(), 1);
            }
        }
        return data;
    }

    private static RowIntRead RuleRead(string id, int which)
    {
        var rule = CursorScreens.Rules.Single(r => r.Id.ToString() == id);
        return which == 0 ? rule.RowId! : rule.RowItemId!;
    }

    [Theory]
    [MemberData(nameof(RealRowReads))]
    public void EveryRealRowReadPassesUnchangedForEveryCountAndRow(string id, int which)
    {
        var read = RuleRead(id, which);
        foreach (var count in new[] { -1, 0, 1, 2, 19, 20, 256, 257, 511, 512, 1536, 1537, int.MaxValue })
        {
            var owner = new FakeOwner(count) { CountAt = read.CountOffset };
            for (var row = -1; row <= 1537; row++)
            {
                var expected = read.Offset(row, count);
                var got = Read(read, row, owner.ReadAt, out var refusal);
                Assert.Null(refusal);
                Assert.Equal(expected, got);
            }
        }
    }

    [Fact]
    public void ACountOffsetOutsideTheOwnerIsNotRead()
    {
        foreach (var countOffset in new[] { -4, int.MinValue, RowReadLimits.Lists.OwnerBytes - 3, RowReadLimits.Lists.OwnerBytes,
                     int.MaxValue })
        {
            var planted = new RowIntRead(countOffset, (row, count) => 0x10);
            var owner = new FakeOwner(5) { CountAt = countOffset };

            Assert.Null(Read(planted, 0, owner.ReadAt, out var refusal));
            Assert.NotNull(refusal);
            Assert.Empty(owner.Read);
        }
    }

    [Fact]
    public void ARowOffsetOutsideTheOwnerIsNotRead()
    {
        foreach (var offset in new[] { -4, int.MinValue, RowReadLimits.Lists.OwnerBytes - 3, RowReadLimits.Lists.OwnerBytes,
                     0x2_0000, int.MaxValue })
        {
            var planted = new RowIntRead(0x100, (row, count) => offset);
            var owner = new FakeOwner(5) { CountAt = 0x100 };

            Assert.Null(Read(planted, 0, owner.ReadAt, out var refusal));
            Assert.NotNull(refusal);
            Assert.Equal([0x100], owner.Read);
        }
    }

    [Fact]
    public void ARuleThatIgnoresTheCountReadsNoRowPastIt()
    {
        // Answers every row, as a later rule that dropped its count check would.
        var planted = new RowIntRead(0x100, (row, count) => 0x200 + row * 4);
        var owner = new FakeOwner(3) { CountAt = 0x100 };

        Assert.Null(Read(planted, 3, owner.ReadAt, out var past));
        Assert.Null(Read(planted, -1, owner.ReadAt, out var before));

        Assert.Null(past);
        Assert.Null(before);
        Assert.Equal([0x100, 0x100], owner.Read);
    }

    [Fact]
    public void ACountAboveTheHookMaximumReadsNoRow()
    {
        var planted = new RowIntRead(0x100, (row, count) => 0x200 + row * 4);
        var owner = new FakeOwner(RowReadLimits.Lists.MaxRows + 1) { CountAt = 0x100 };

        Assert.Null(Read(planted, 0, owner.ReadAt, out _));
        Assert.Equal([0x100], owner.Read);
    }

    [Fact]
    public void EveryRowReadStaysInsideTheOwnerWhateverTheRuleReturns()
    {
        var end = RowReadLimits.Lists.OwnerBytes;
        int[] offsets = [-1, 0, 4, end - 4, end - 1, end, int.MaxValue, int.MinValue];
        foreach (var countOffset in offsets)
        {
            foreach (var rowOffset in offsets)
            {
                var planted = new RowIntRead(countOffset, (row, count) => rowOffset);
                var owner = new FakeOwner(2) { CountAt = countOffset };
                Read(planted, 1, owner.ReadAt, out _);
                Assert.All(owner.Read, at => Assert.InRange(at, 0, end - sizeof(int)));
            }
        }
    }

    // The shop's record read (#197), the hook's other read at a Core-computed row offset.
    private static int? ShopOffset(int row, int count, Func<int, int?, int?> offsetOf, int readBytes, out string? refusal)
    {
        var owner = new FakeOwner(count) { CountAt = ShopRows.CountOffset };
        (var at, refusal) = RowReadLimits.Offset(
            RowReadLimits.Shop, ShopRows.CountOffset, offsetOf, row, readBytes, owner.ReadAt);
        return at;
    }

    // RowReadLimits.Read with its refusal as an out parameter, which reads more easily in an assertion.
    private static int? Read(RowIntRead read, int row, Func<int, int?> readAt, out string? refusal)
    {
        (var value, refusal) = RowReadLimits.Read(read, row, readAt);
        return value;
    }

    [Fact]
    public void TheRealShopReadPassesUnchangedForEveryCountAndRow()
    {
        foreach (var count in new[] { -1, 0, 1, 2, 1535, 1536, 1537, int.MaxValue })
        {
            for (var row = -1; row <= 1537; row++)
            {
                Assert.Equal(
                    ShopRows.RecordOffset(row, count),
                    ShopOffset(row, count, ShopRows.RecordOffset, ShopRows.ReadLength, out var refusal));
                Assert.Null(refusal);
            }
        }
    }

    [Fact]
    public void AShopRecordPastTheShopArrayIsNotRead()
    {
        // A later ShopRows with a bigger record, as a Core edit could make: the last row's record runs past the array.
        Assert.Null(ShopOffset(1535, 1536, (row, count) => ShopRows.FirstOffset + (row * 0x80), ShopRows.ReadLength,
            out var refusal));
        Assert.NotNull(refusal);
    }

    [Fact]
    public void AShopReadLongerThanTheHookAllowsIsNotRead()
    {
        Assert.Null(ShopOffset(0, 1, ShopRows.RecordOffset, RowReadLimits.Shop.MaxReadBytes + 1, out var refusal));
        Assert.NotNull(refusal);
    }
}
