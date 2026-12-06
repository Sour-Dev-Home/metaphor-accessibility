using System.Buffers.Binary;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Menus.Tests;

/// <summary>One travel map region's bytes as places (#1579), at the offsets read from game build 548ddc95…
/// (docs/findings/travel-map-pin-jump-static.md). Made-up regions only.</summary>
[Trait("Category", "Unit")]
public sealed class TravelMapLayoutTests
{
    private readonly byte[] region = new byte[TravelMapLayout.RegionSize];

    private void Point(int slot, byte id, float x, float y, int quests, int nameFile, int namePosition)
    {
        var at = 0x10 + (slot * 0xd0);
        region[at] = id;
        BinaryPrimitives.WriteSingleLittleEndian(region.AsSpan(at + 0x8), x);
        BinaryPrimitives.WriteSingleLittleEndian(region.AsSpan(at + 0xc), y);
        BinaryPrimitives.WriteInt32LittleEndian(region.AsSpan(at + 0x40), quests);
        BinaryPrimitives.WriteInt32LittleEndian(region.AsSpan(at + 0xac), nameFile);
        BinaryPrimitives.WriteInt32LittleEndian(region.AsSpan(at + 0xb0), namePosition);
    }

    // Main::vf1 runs the pointer step in states 1 to 3 (the finding's states bullet).
    [Theory]
    [InlineData(1, 1, false, true)]
    [InlineData(2, 1, false, true)]
    [InlineData(3, 1, false, true)]
    [InlineData(0, 1, false, false)]
    [InlineData(4, 1, false, false)]
    [InlineData(6, 1, false, false)]
    [InlineData(3, 0, false, false)]
    [InlineData(3, 1, true, false)]
    [InlineData(null, 1, false, false)]
    [InlineData(1, null, false, false)]
    public void ThePinTakesInputInTheStatesThePointerStepRunsIn(int? state, int? input, bool camp, bool takes)
    {
        Assert.Equal(takes, TravelMapLayout.TakesInput(state, (byte?)input, camp));
    }

    [Fact]
    public void TheInputNoteNamesTheStateTheInputByteAndTheCampMenu()
    {
        Assert.Equal("takes no input: state=5 input=1 camp=shut", TravelMapLayout.InputNote(5, 1, campOpen: false));
        Assert.Equal("takes input: state=3 input=1 camp=shut", TravelMapLayout.InputNote(3, 1, campOpen: false));
        Assert.Equal("takes no input: state=unread input=unread camp=open", TravelMapLayout.InputNote(null, null, true));
    }

    private void List(int countAt, params byte[] ids)
    {
        BinaryPrimitives.WriteInt32LittleEndian(region.AsSpan(countAt), ids.Length);
        for (var i = 0; i < ids.Length; i++)
        {
            region[countAt + 0x8 + (i * 0x18) + 0x10] = ids[i];
        }
    }

    [Fact]
    public void EachPointIsAPlacePickableWhenItHasAHitAreaAndAPinPosition()
    {
        BinaryPrimitives.WriteInt32LittleEndian(region.AsSpan(0x8), 3);
        Point(0, 0, 12.5f, -4f, 1, 4, 382);
        Point(1, 1, 30f, 8f, 3, 4, 383);
        Point(2, 15, 1f, 2f, 9, 4, 396);
        List(0x57b8, 0, 1);
        List(0x52f8, 1, 15, 0);

        var places = TravelMapLayout.Places(2, region);

        Assert.Equal(
            [
                new TravelMapPlace(2, 0, 12.5f, -4f, new MessageReference(4, 382), 1, true),
                new TravelMapPlace(2, 1, 30f, 8f, new MessageReference(4, 383), 3, true),
                new TravelMapPlace(2, 15, 1f, 2f, new MessageReference(4, 396), 0, false),
            ],
            places);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(51)]
    [InlineData(-1)]
    public void ACountOutOfRangeReadsAsNoPlaces(int count)
    {
        BinaryPrimitives.WriteInt32LittleEndian(region.AsSpan(0x8), count);

        Assert.Empty(TravelMapLayout.Places(0, region));
    }

    [Fact]
    public void AShortRegionReadsAsNoPlaces() =>
        Assert.Empty(TravelMapLayout.Places(0, new byte[16]));
}
