using System.Buffers.Binary;

namespace Metaphor.Core.Tests;

/// <summary>The #544 reward-stack probe's search for the stack and its scan diff. Made-up addresses and text only.
/// </summary>
[Trait("Category", "Unit")]
public sealed class RewardStackLayoutTests
{
    private const long Vtable = 0x1_421a_8600;
    private const long Start = 0x41_8500_0000;

    [Fact]
    public void FindStackReturnsTheNearestObjectStartingWithTheStackVtable()
    {
        var before = new byte[0x400];
        BinaryPrimitives.WriteInt64LittleEndian(before.AsSpan(0x100), Vtable);
        BinaryPrimitives.WriteInt64LittleEndian(before.AsSpan(0x300), Vtable);

        Assert.Equal(Start + 0x300, RewardStackLayout.FindStack(before, Start, Vtable));
    }

    [Fact]
    public void FindStackIsNullWhenNoQwordIsTheStackVtable()
    {
        var before = new byte[0x400];
        BinaryPrimitives.WriteInt64LittleEndian(before.AsSpan(0x100), Vtable + 8);

        Assert.Null(RewardStackLayout.FindStack(before, Start, Vtable));
    }

    [Fact]
    public void FindStackChecksOnlyEightByteAlignedAddresses()
    {
        var before = new byte[0x400];
        BinaryPrimitives.WriteInt64LittleEndian(before.AsSpan(0x104), Vtable);

        Assert.Null(RewardStackLayout.FindStack(before, Start, Vtable));
    }

    [Fact]
    public void ChangedKeepsOnlyStringsNotInThePreviousScan()
    {
        IReadOnlyList<(int, string)> previous = [(0x10, "Same"), (0x40, "Old")];
        IReadOnlyList<(int, string)> now = [(0x10, "Same"), (0x40, "New"), (0x80, "Added")];

        Assert.Equal([(0x40, "New"), (0x80, "Added")], RewardStackLayout.Changed(previous, now));
    }

    [Fact]
    public void FindStackTakesAMatchInTheLastQword()
    {
        var before = new byte[0x400];
        BinaryPrimitives.WriteInt64LittleEndian(before.AsSpan(0x3f8), Vtable);

        Assert.Equal(Start + 0x3f8, RewardStackLayout.FindStack(before, Start, Vtable));
    }

    [Fact]
    public void FindStackAlignsToAddressesWhenTheCopyStartsOffAlignment()
    {
        var before = new byte[0x400];
        BinaryPrimitives.WriteInt64LittleEndian(before.AsSpan(0x104), Vtable);

        Assert.Equal(Start + 0x108, RewardStackLayout.FindStack(before, Start + 4, Vtable));
    }

    [Fact]
    public void TheSearchNeverReachesFurtherBackThanTheProbeReads() =>
        Assert.True(RewardStackLayout.SearchWindow <= RewardStackLayout.Length);
}
