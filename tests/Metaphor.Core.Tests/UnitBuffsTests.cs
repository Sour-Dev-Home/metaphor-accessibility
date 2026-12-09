using Metaphor.Core.Battle;

namespace Metaphor.Core.Tests;

/// <summary>#1734: a unit's four buff stages at record <c>+0x40</c> and their turns at <c>+0x44</c>, as
/// docs/findings/battle-unit-buffs-and-debuffs-static.md lays them out. Made-up values only.</summary>
[Trait("Category", "Unit")]
public sealed class UnitBuffsTests
{
    // Stages attack, defence, evasion, hit; then their turns. A down stage is the byte 0xff, 0xfe or 0xfd.
    private static UnitBuffs Of(params byte[] bytes) => UnitBuffs.From(bytes)!;

    [Fact]
    public void NoStagesSayNothing() => Assert.Empty(Of(0, 0, 0, 0, 3, 3, 3, 3).Says());

    [Fact]
    public void AnUpAndADownStageAreSaidWithTheirTurns() =>
        Assert.Equal(["Attack up, 2 turns", "Defence down, 1 turn"], Of(1, 0xff, 0, 0, 2, 1, 0, 0).Says());

    [Fact]
    public void AStackedStageSaysItsLevels() =>
        Assert.Equal(["Attack down 3 levels, 3 turns"], Of(0xfd, 0, 0, 0, 3, 0, 0, 0).Says());

    [Fact]
    public void HitAndEvasionTogetherAreOne() =>
        Assert.Equal(["Hit and evasion up, 3 turns"], Of(0, 0, 1, 1, 0, 0, 3, 3).Says());

    [Fact]
    public void HitAndEvasionApartAreTwo() =>
        Assert.Equal(["Hit up, 2 turns", "Evasion down, 1 turn"], Of(0, 0, 0xff, 1, 0, 0, 1, 2).Says());

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    public void TurnsOutsideOneToThreeAreLeftOut(byte turns) =>
        Assert.Equal(["Attack up"], Of(1, 0, 0, 0, turns, 0, 0, 0).Says());

    [Fact]
    public void AStageOutsideThreeOrAShortReadIsNone()
    {
        Assert.Null(UnitBuffs.From([4, 0, 0, 0, 1, 0, 0, 0]));
        Assert.Null(UnitBuffs.From([0xfc, 0, 0, 0, 1, 0, 0, 0]));
        Assert.Null(UnitBuffs.From([1, 0, 0, 0, 1, 0, 0]));
    }

    [Fact]
    public void TheStagesAreSignedAndTheTurnsFollowThem()
    {
        var buffs = Of(1, 0xfe, 3, 0xfd, 1, 2, 3, 0);

        Assert.Equal([1, -2, 3, -3], Enumerable.Range(0, UnitBuffs.Kinds).Select(buffs.Stage));
        Assert.Equal([1, 2, 3, 0], Enumerable.Range(0, UnitBuffs.Kinds).Select(buffs.Turns));
    }
}
