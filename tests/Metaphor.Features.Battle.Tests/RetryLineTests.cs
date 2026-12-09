using Metaphor.Core.Announcements;
using Metaphor.Core.Battle;

namespace Metaphor.Features.Battle.Tests;

/// <summary>A retry's turn (#262): the package's retry flag rising, then the player-turn count the battle goes back to,
/// in each of the ways a by-ear run may show it. Made-up packages.</summary>
[Trait("Category", "Unit")]
public sealed class RetryLineTests
{
    private const long Package = 0x5000;
    private const int Retry = BattleRound.RetryBit;

    private readonly RecordingAnnouncer announcer = new();
    private readonly RetryLine line;
    private long now = 10_000;

    public RetryLineTests() => line = new RetryLine(announcer, () => now);

    private List<string> Said() => [.. announcer.Said.Select(said => said.Text)];

    private void Round(int flags, int? turns, long package = Package)
    {
        now += 100;
        line.Round(package, new BattleRound(flags, turns, false));
    }

    [Fact]
    public void ARetryThatLowersTheCountSaysTheTurnItBeginsAgain()
    {
        Round(0, 3);
        Round(Retry, 3);
        Round(Retry, 2);
        Round(Retry, 3);

        Assert.Equal(["Retried to turn 3"], Said());
    }

    [Fact]
    public void ARetryThatStartsANewPackageSaysItsFirstTurn()
    {
        Round(0, 3);
        Round(Retry, 3);
        Round(0, 0, Package + 0x1000);
        Round(0, 1, Package + 0x1000);
        Round(0, 2, Package + 0x1000);

        Assert.Equal(["Retried to turn 1"], Said());
    }

    [Fact]
    public void ARetryReusingItsPackageSaysTheTurnAfterTheCountResets()
    {
        Round(0, 2);
        Round(Retry, 2);
        Round(0, 0);
        Round(0, 1);

        Assert.Equal(["Retried to turn 1"], Said());
    }

    [Fact]
    public void NoRetryFlagSaysNothingAsTurnsPass()
    {
        Round(0, 1);
        Round(0, 2);
        Round(0, 3, Package + 0x1000);

        Assert.Empty(Said());
    }

    [Fact]
    public void APackageFirstSeenWithTheFlagSetIsNoRetry()
    {
        Round(Retry, 1);
        Round(Retry, 2);

        Assert.Empty(Said());
    }

    [Fact]
    public void ARetryWithNoTurnInTimeIsDropped()
    {
        Round(0, 2);
        Round(Retry, 2);
        now += RetryLine.WaitMilliseconds;
        Round(0, 1, Package + 0x1000);

        Assert.Empty(Said());
    }

    [Fact]
    public void AnUnreadCountWaitsForARead()
    {
        Round(0, 2);
        Round(Retry, 2);
        Round(Retry, null);
        Round(0, 1, Package + 0x1000);

        Assert.Equal(["Retried to turn 1"], Said());
    }
}
