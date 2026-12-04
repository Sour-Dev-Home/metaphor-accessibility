using Metaphor.Core.Menus;

namespace Metaphor.Core.Tests;

/// <summary>The follower rank array and the follower IDs (#199): where a follower's rank lies in the game data block,
/// which raw values are a rank, and which follower a Followers row's name label is
/// (docs/findings/follower-rank-array-by-follower-id.md).</summary>
[Trait("Category", "Unit")]
public sealed class FollowerRanksTests
{
    [Theory]
    [InlineData(0, 0x24674)]
    [InlineData(1, 0x24678)]
    [InlineData(7, 0x24690)]
    [InlineData(22, 0x246cc)]
    public void AFollowersRankIsAnIntAtItsIdInTheArray(int follower, int offset) =>
        Assert.Equal(offset, FollowerRanks.OffsetOf(follower));

    [Theory]
    [InlineData(-1)]
    [InlineData(23)]
    public void AnIdOutsideTheArrayHasNoOffset(int follower) => Assert.Null(FollowerRanks.OffsetOf(follower));

    [Theory]
    [InlineData(0, 0)]
    [InlineData(6, 6)]
    [InlineData(8, 8)]
    [InlineData(9, null)]
    [InlineData(-1, null)]
    public void OnlyZeroToEightIsARank(int raw, int? rank) => Assert.Equal(rank, FollowerRanks.Rank(raw));

    // The session of 2026-12-03 (evening) read 0,8,8,8,8,8,0,6,6,8,… with Gallica at rank 8 and Eupha at rank 6.
    [Theory]
    [InlineData("CharaName_PC11_Gallica", 1)]
    [InlineData("CharaName_PC02_Stroll", 2)]
    [InlineData("CharaName_PC03_Hulkenberg", 3)]
    [InlineData("CharaName_PC04_Haizame", 4)]
    [InlineData("CharaName_PC05_Junus", 5)]
    [InlineData("CharaName_PC06_Eupha", 7)]
    [InlineData("CharaName_PC08_Basilio", 8)]
    [InlineData("CharaName_PC13_Neueirus", 9)]
    [InlineData("CharaName_FO01_Maria", 10)]
    [InlineData("CharaName_FO02_Cathelina", 11)]
    [InlineData("CharaName_FO04_Aronzo", 12)]
    [InlineData("CharaName_FO07_Bardon", 13)]
    [InlineData("CharaName_FO05_Bergitta", 14)]
    [InlineData("CharaName_FO12_Mor", 15)]
    public void AFollowersNameLabelGivesItsId(string label, int follower) =>
        Assert.Equal(follower, FollowerRanks.FollowerOf(label));

    [Theory]
    [InlineData("charaname_pc11_gallica", 1)]
    [InlineData("CharaName_PC01_Hero", null)]
    [InlineData(null, null)]
    public void ALabelIsMatchedInAnyCaseAndAnUnknownOneHasNoId(string? label, int? follower) =>
        Assert.Equal(follower, FollowerRanks.FollowerOf(label));
}
