using Metaphor.Core.Battle;

namespace Metaphor.Core.Tests;

/// <summary>A party member's Party-row words (#1101): its level first when asked for and read.</summary>
public sealed class PartyMemberTests
{
    [Fact]
    public void TheLevelComesFirstWhenAskedFor() =>
        Assert.Equal(["level 59", "527 HP", "364 MP", "front row"],
            new PartyMember(1, 3, 527, null, 364, 0, Level: 59).Says(level: true));

    [Fact]
    public void TheLevelIsLeftOutUnlessAskedFor() =>
        Assert.Equal(["527 HP", "364 MP", "front row"], new PartyMember(1, 3, 527, null, 364, 0, Level: 59).Says());

    [Fact]
    public void AnUnreadLevelSaysNothing() =>
        Assert.Equal([null, "527 HP", "364 MP", "front row"],
            new PartyMember(1, 3, 527, null, 364, 0).Says(level: true));

    [Theory]
    [InlineData(59, 59)]
    [InlineData(1, 1)]
    [InlineData(99, 99)]
    [InlineData(0x10000 + 60, 60)]
    [InlineData(0, null)]
    [InlineData(100, null)]
    [InlineData(-1, null)]
    public void TheLevelIsTheLowShortWhenInRange(int word, int? level) => Assert.Equal(level, PartyMember.LevelOf(word));

    [Fact]
    public void TheFiveStatsAreTheBytesInOrder() =>
        Assert.Equal([20, 15, 18, 17, 12], PartyMember.StatsOf([20, 15, 18, 17, 12]));

    [Theory]
    [InlineData(0)]
    [InlineData(100)]
    public void AStatOutsideOneToNinetyNineMeansNoneWereRead(byte bad) =>
        Assert.Null(PartyMember.StatsOf([20, bad, 18, 17, 12]));

    [Fact]
    public void TooFewBytesMeanNoStats() => Assert.Null(PartyMember.StatsOf([20, 15, 18, 17]));
}
