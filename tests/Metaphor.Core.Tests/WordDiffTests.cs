using System.Buffers.Binary;

namespace Metaphor.Core.Tests;

/// <summary>The target-move probe's diff (#253): the 4-byte words that changed between two snapshots of the same object,
/// by offset, capped, so a Debug line shows which field followed the target cursor.</summary>
[Trait("Category", "Unit")]
public sealed class WordDiffTests
{
    private static byte[] Words(params int[] values)
    {
        var bytes = new byte[values.Length * 4];
        for (var i = 0; i < values.Length; i++)
        {
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(i * 4), values[i]);
        }
        return bytes;
    }

    [Fact]
    public void SameSnapshotsDifferNowhere() =>
        Assert.Equal("", WordDiff.Describe(Words(1, 2, 3), Words(1, 2, 3), 8));

    [Fact]
    public void EachChangedWordIsNamedByOffsetWithItsOldAndNewValue() =>
        Assert.Equal("+0x4:2>7 +0xc:-1>0", WordDiff.Describe(Words(1, 2, 3, -1), Words(1, 7, 3, 0), 8));

    [Fact]
    public void PastTheCapTheRestIsCounted() =>
        Assert.Equal("+0x0:0>1 +0x4:0>1 (+2 more)", WordDiff.Describe(Words(0, 0, 0, 0), Words(1, 1, 1, 1), 2));

    [Fact]
    public void OnlyTheLengthBothSnapshotsHoldIsCompared() =>
        Assert.Equal("+0x0:1>2", WordDiff.Describe(Words(1, 5), Words(2), 8));

    [Fact]
    public void ATrailingPartialWordIsIgnored() =>
        Assert.Equal("", WordDiff.Describe([1, 2, 3, 4, 9], [1, 2, 3, 4, 8], 8));
}
