using System.Buffers.Binary;

namespace Metaphor.Core.Tests;

/// <summary>The field reward grant's request (#696), laid out as <c>0x65f490</c> builds it on build 548ddc95…
/// (docs/findings/field-reward-grant-request-static.md): seven numbers, the item array's vtable at <c>+0x20</c>, its
/// slot count 10 at <c>+0x28</c> and ten <c>{ id, count }</c> slots from <c>+0x30</c>. The values are made up; the
/// numbers are the 2026-12-01c log's rises.</summary>
[Trait("Category", "Unit")]
public sealed class FieldRewardGrantTests
{
    private const int Herb = 0x4001;
    private const int Ore = 0x4002;

    private static byte[] Request(params (int Id, int Count)[] items)
    {
        var request = new byte[FieldRewardGrant.Length];
        int[] numbers = [47, 0, 23, 0, 63, 92, 12];
        for (var at = 0; at < numbers.Length; at++)
        {
            BinaryPrimitives.WriteInt32LittleEndian(request.AsSpan(at * 4), numbers[at]);
        }
        BinaryPrimitives.WriteInt64LittleEndian(request.AsSpan(0x20), 0x1_4180_7a58);
        BinaryPrimitives.WriteInt32LittleEndian(request.AsSpan(FieldRewardGrant.SlotCountOffset), FieldRewardGrant.Slots);
        for (var slot = 0; slot < items.Length; slot++)
        {
            var at = FieldRewardGrant.ItemsOffset + (slot * 8);
            BinaryPrimitives.WriteInt32LittleEndian(request.AsSpan(at), items[slot].Id);
            BinaryPrimitives.WriteInt32LittleEndian(request.AsSpan(at + 4), items[slot].Count);
        }
        return request;
    }

    [Fact]
    public void ItReadsEachFilledSlotInOrder()
    {
        var grant = FieldRewardGrant.From(Request((Herb, 1), (0, 0), (Ore, 2)));

        Assert.Equal([new FieldRewardItem(Herb, 1), new FieldRewardItem(Ore, 2)], grant?.Items);
    }

    [Fact]
    public void AllTenSlotsAreRead()
    {
        var items = Enumerable.Range(1, FieldRewardGrant.Slots).Select(n => (0x4000 + n, 1)).ToArray();

        Assert.Equal(FieldRewardGrant.Slots, FieldRewardGrant.From(Request(items))?.Items.Count);
    }

    [Fact]
    public void ARequestWithNoItemsHasNone() => Assert.Empty(FieldRewardGrant.From(Request())!.Items);

    [Fact]
    public void ARequestWhoseSlotCountIsNotTenIsNotRead()
    {
        var request = Request((Herb, 1));
        BinaryPrimitives.WriteInt32LittleEndian(request.AsSpan(FieldRewardGrant.SlotCountOffset), 11);

        Assert.Null(FieldRewardGrant.From(request));
    }

    [Fact]
    public void AShortReadIsNotRead() =>
        Assert.Null(FieldRewardGrant.From(Request((Herb, 1)).AsSpan(0, FieldRewardGrant.Length - 1)));
}
