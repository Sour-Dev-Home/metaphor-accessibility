using Metaphor.Core.Menus;

namespace Metaphor.Core.Tests.Menus;

/// <summary>The level-up point screen's fields (#624), decoded from the bytes the hook reads at the choice's
/// <c>+0x3e0</c>: the member, the five shown values, the points put in each and the points left; a read whose arrays
/// don't count five, or whose values aren't stats, isn't taken. Made-up bytes only.</summary>
[Trait("Category", "Unit")]
public sealed class LevelUpPointsTests
{
    /// <summary>The bytes from the choice's <c>+0x3e0</c>, laid out as the static reading has them.</summary>
    internal static byte[] Bytes(int member, int[] values, int[] added, int pointsLeft, bool distributing = true)
    {
        var bytes = new byte[LevelUpPoints.Length];
        BitConverter.GetBytes(member).CopyTo(bytes, 0x0);
        bytes[0x45] = distributing ? (byte)1 : (byte)0;
        BitConverter.GetBytes(5).CopyTo(bytes, 0x50);
        BitConverter.GetBytes(5).CopyTo(bytes, 0x78);
        for (var stat = 0; stat < 5; stat++)
        {
            BitConverter.GetBytes(added[stat]).CopyTo(bytes, 0x58 + (4 * stat));
            BitConverter.GetBytes(values[stat]).CopyTo(bytes, 0x80 + (4 * stat));
        }
        BitConverter.GetBytes(pointsLeft).CopyTo(bytes, 0xb0);
        return bytes;
    }

    [Fact]
    public void ReadsTheMemberTheValuesThePointsPutInAndThePointsLeft()
    {
        var read = LevelUpPoints.Of(Bytes(1, [12, 9, 10, 8, 7], [1, 0, 0, 0, 0], pointsLeft: 2))!;

        Assert.Equal(1, read.Member);
        Assert.Equal(12, read.Value(0));
        Assert.Equal(7, read.Value(4));
        Assert.Equal(1, read.Added(0));
        Assert.Equal(2, read.PointsLeft);
        Assert.True(read.Distributing);
        Assert.Null(read.Value(5));
    }

    [Fact]
    public void WithoutTheDistributingModeNoPointsAreLeft()
    {
        var read = LevelUpPoints.Of(Bytes(3, [12, 9, 10, 8, 7], [0, 0, 0, 0, 0], pointsLeft: 4, distributing: false))!;

        Assert.False(read.Distributing);
        Assert.Null(read.PointsLeft);
    }

    // The Status menu's point screen never writes the shown values (#1917's census): five 0s are none shown, and its
    // points left are read whatever the mode byte says.
    [Fact]
    public void FiveZeroValuesAreNoneShownWithThePointsStillRead()
    {
        var read = LevelUpPoints.Of(Bytes(1, [0, 0, 0, 0, 0], [0, 2, 0, 0, 0], pointsLeft: 3, distributing: false))!;

        Assert.False(read.ValuesShown);
        Assert.Null(read.Value(0));
        Assert.Equal(2, read.Added(1));
        Assert.Equal(3, read.PointsField);
        Assert.True(LevelUpPoints.Of(Bytes(1, [12, 9, 10, 8, 7], [0, 0, 0, 0, 0], 2))!.ValuesShown);
    }

    [Fact]
    public void ACountOtherThanFiveIsNoRead()
    {
        var bytes = Bytes(1, [12, 9, 10, 8, 7], [0, 0, 0, 0, 0], 2);
        BitConverter.GetBytes(4).CopyTo(bytes, 0x78);

        Assert.Null(LevelUpPoints.Of(bytes));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(100)]
    public void AValueOutsideAStatsRangeIsNoRead(int value) =>
        Assert.Null(LevelUpPoints.Of(Bytes(1, [12, value, 10, 8, 7], [0, 0, 0, 0, 0], 2)));

    [Fact]
    public void ImpossiblePointsOrAShortReadAreNoRead()
    {
        Assert.Null(LevelUpPoints.Of(Bytes(1, [12, 9, 10, 8, 7], [0, 0, 0, 0, 0], -1)));
        Assert.Null(LevelUpPoints.Of(new byte[0x40]));
    }

    [Fact]
    public void TwoReadsOfTheSameFieldsAreEqual()
    {
        var one = LevelUpPoints.Of(Bytes(1, [12, 9, 10, 8, 7], [1, 0, 0, 0, 0], 2));
        var same = LevelUpPoints.Of(Bytes(1, [12, 9, 10, 8, 7], [1, 0, 0, 0, 0], 2));
        var other = LevelUpPoints.Of(Bytes(1, [13, 9, 10, 8, 7], [2, 0, 0, 0, 0], 1));

        Assert.Equal(one, same);
        Assert.Equal(one!.GetHashCode(), same!.GetHashCode());
        Assert.NotEqual(one, other);
    }

    [Fact]
    public void TheChangedStatIsTheOneWhoseValueMoved()
    {
        var before = LevelUpPoints.Of(Bytes(1, [12, 9, 10, 8, 7], [0, 0, 0, 0, 0], 2))!;
        var after = LevelUpPoints.Of(Bytes(1, [12, 9, 11, 8, 7], [0, 0, 1, 0, 0], 1))!;

        Assert.Equal(2, after.ChangedStat(before));
        Assert.Null(after.ChangedStat(after));
    }
}
