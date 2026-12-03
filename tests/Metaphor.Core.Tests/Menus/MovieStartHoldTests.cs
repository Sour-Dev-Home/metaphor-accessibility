using Metaphor.Core.Menus;

namespace Metaphor.Core.Tests.Menus;

/// <summary>The movie start hold probe (#1356): a movie the game finds ready is reported not ready for a fixed time from
/// the first ready answer, then let through, once per movie.</summary>
[Trait("Category", "Unit")]
public sealed class MovieStartHoldTests
{
    private long now = 1000;

    private MovieStartHold NewHold() => new(holdMilliseconds: 5000, () => now);

    [Fact]
    public void AMovieNotYetReadyPassesUntouchedAndStartsNoHold()
    {
        var hold = NewHold();

        Assert.Equal(MovieHoldStep.Pass, hold.Step(7, ready: false));
        now += 6000;
        Assert.Equal(MovieHoldStep.Started, hold.Step(7, ready: true));
    }

    [Fact]
    public void AReadyMovieIsHeldForTheHoldTimeThenReleasedOnce()
    {
        var hold = NewHold();

        Assert.Equal(MovieHoldStep.Started, hold.Step(7, ready: true));
        now += 4999;
        Assert.Equal(MovieHoldStep.Holding, hold.Step(7, ready: true));
        now += 1;
        Assert.Equal(MovieHoldStep.Released, hold.Step(7, ready: true));
        Assert.Equal(MovieHoldStep.Pass, hold.Step(7, ready: true));
        now += 60_000;
        Assert.Equal(MovieHoldStep.Pass, hold.Step(7, ready: true));
    }

    [Fact]
    public void AnotherMovieGetsItsOwnHold()
    {
        var hold = NewHold();
        hold.Step(7, ready: true);
        now += 5000;
        hold.Step(7, ready: true);

        Assert.Equal(MovieHoldStep.Started, hold.Step(8, ready: true));
    }

    [Fact]
    public void TwoMoviesPolledInTurnAreEachReleasedOnTime()
    {
        var hold = NewHold();
        hold.Step(7, ready: true);
        now += 1000;
        hold.Step(8, ready: true);
        now += 4000;

        Assert.Equal(MovieHoldStep.Released, hold.Step(7, ready: true));
        Assert.Equal(MovieHoldStep.Holding, hold.Step(8, ready: true));
        now += 1000;
        Assert.Equal(MovieHoldStep.Released, hold.Step(8, ready: true));
    }

    [Fact]
    public void AMovieIdPlayedAgainIsHeldAgain()
    {
        var hold = NewHold();
        hold.Step(7, ready: true);
        now += 5000;
        hold.Step(7, ready: true);

        hold.Played(7);

        Assert.Equal(MovieHoldStep.Started, hold.Step(7, ready: true));
    }

    [Fact]
    public void OnlyAStartedOrHoldingStepHidesTheReadyAnswer()
    {
        Assert.True(MovieHoldStep.Started.Hides());
        Assert.True(MovieHoldStep.Holding.Hides());
        Assert.False(MovieHoldStep.Released.Hides());
        Assert.False(MovieHoldStep.Pass.Hides());
    }
}
