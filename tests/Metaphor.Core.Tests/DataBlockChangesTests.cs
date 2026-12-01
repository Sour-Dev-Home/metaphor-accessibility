using System.Buffers.Binary;

namespace Metaphor.Core.Tests;

/// <summary>The capture build's game data block diff (#255, #1092): the aligned <c>int</c>s that changed since the last
/// read, leaving out words that keep changing. Made-up blocks.</summary>
[Trait("Category", "Unit")]
public sealed class DataBlockChangesTests
{
    private readonly DataBlockChanges changes = new();
    private readonly byte[] block = new byte[0x40];

    private void Set(int offset, int value) => BinaryPrimitives.WriteInt32LittleEndian(block.AsSpan(offset), value);

    [Fact]
    public void TheFirstReadIsTheBaselineAndSaysNothing() => Assert.Null(changes.Next(block));

    [Fact]
    public void AChangedWordIsSaidByOffsetWithItsOldAndNewValues()
    {
        changes.Next(block);
        Set(0x8, 1067);
        Set(0x24, -1);

        Assert.Equal("data +0x8 0>1067 +0x24 0>-1", changes.Next(block));
        Assert.Null(changes.Next(block));
    }

    [Fact]
    public void AWordThatKeepsChangingIsLeftOutOnceItHasChangedTooOften()
    {
        changes.Next(block);
        for (var value = 1; value <= DataBlockChanges.MostChangesSaid; value++)
        {
            Set(0x10, value);
            Assert.NotNull(changes.Next(block));
        }
        Set(0x10, 999);
        Assert.Null(changes.Next(block));
        Set(0x14, 7);

        Assert.Equal("data +0x14 0>7", changes.Next(block));
    }

    [Fact]
    public void ALineNamesAtMostSoManyWordsAndHowManyMoreChanged()
    {
        var wide = new byte[(DataBlockChanges.MostWordsPerLine + 2) * 4];
        changes.Next(wide);
        wide.AsSpan().Fill(1);

        var line = changes.Next(wide);

        Assert.NotNull(line);
        Assert.EndsWith(" +2 more", line, StringComparison.Ordinal);
        Assert.Equal(DataBlockChanges.MostWordsPerLine, line.Split(" +0x").Length - 1);
    }

    [Fact]
    public void ABlockOfAnotherLengthStartsANewBaseline()
    {
        changes.Next(block);

        Assert.Null(changes.Next(new byte[0x20]));
    }
}
