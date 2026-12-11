using Metaphor.Core.Menus;

namespace Metaphor.Core.Tests;

/// <summary>A Royal Virtue's rank as <c>0x3b3610</c> works it out on build 548ddc95… (#1917,
/// docs/findings/virtue-and-follower-detail-screens-have-no-rows-static.md). Made-up thresholds.</summary>
[Trait("Category", "Unit")]
public sealed class RoyalVirtueRanksTests
{
    private static readonly int[] Thresholds = [10, 30, 60, 100];

    [Theory]
    [InlineData(0, 1)]
    [InlineData(9, 1)]
    [InlineData(10, 2)]
    [InlineData(59, 3)]
    [InlineData(60, 4)]
    [InlineData(100, 5)]
    [InlineData(500, 5)]
    public void TheRankIsOnePlusTheHighestStepReached(int points, int rank) =>
        Assert.Equal(rank, RoyalVirtueRanks.Rank(points, Thresholds));

    [Theory]
    [InlineData(0, 10)]
    [InlineData(10, 20)]
    [InlineData(99, 1)]
    public void ToNextIsTheNextThresholdLessThePoints(int points, int toNext) =>
        Assert.Equal(toNext, RoyalVirtueRanks.ToNext(points, Thresholds));

    [Fact]
    public void TheTopRankHasNoNext() => Assert.Null(RoyalVirtueRanks.ToNext(100, Thresholds));

    // 0x3b3610 checks from the last step down and stops at the first reached, so a later step decides.
    [Fact]
    public void TheHighestStepReachedDecidesEvenPastALowerOneMissed() =>
        Assert.Equal(4, RoyalVirtueRanks.Rank(50, [60, 10, 40, 100]));
}
