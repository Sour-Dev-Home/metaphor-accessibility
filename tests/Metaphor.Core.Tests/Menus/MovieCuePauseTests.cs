using Metaphor.Core.Menus;

namespace Metaphor.Core.Tests.Menus;

/// <summary>The movie cue pause (#1018): each frame of a playing movie, a cue reached pauses the movie once and says
/// its description; the player, the game or the hold limit resumes it.</summary>
[Trait("Category", "Unit")]
public sealed class MovieCuePauseTests
{
    private long now = 1000;
    private bool on = true;
    private readonly List<int> reached = [];

    private MovieCuePause Armed(params double[] cues)
    {
        var pause = new MovieCuePause(() => on, () => now, holdLimitMilliseconds: 60_000);
        pause.Arm(cues, reached.Add);
        return pause;
    }

    [Fact]
    public void NothingHappensBeforeTheFirstCue()
    {
        var pause = Armed(10.0);

        Assert.Equal(MovieCueAction.None, pause.Frame(3, 9.9));
        Assert.Empty(reached);
    }

    [Fact]
    public void ACueReachedPausesOnceAndSaysItsDescription()
    {
        var pause = Armed(10.0, 20.0);

        Assert.Equal(MovieCueAction.Pause, pause.Frame(3, 10.02));
        Assert.Equal([0], reached);
        Assert.True(pause.Holding);
        // The pause comes back through the listener; it is the mod's own, so it changes nothing.
        pause.Paused(3, paused: true);
        Assert.Equal(MovieCueAction.None, pause.Frame(3, 10.02));
        Assert.Equal([0], reached);
    }

    [Fact]
    public void ContinueResumesTheHeldMovieOnItsNextFrame()
    {
        var pause = Armed(10.0);
        pause.Frame(3, 10.0);
        pause.Paused(3, paused: true);

        Assert.True(pause.Continue());
        Assert.Equal(MovieCueAction.Resume, pause.Frame(3, 10.0));
        Assert.False(pause.Holding);
        Assert.Equal(MovieCueAction.None, pause.Frame(3, 10.5));
    }

    [Fact]
    public void ContinueWithNothingHeldSaysSo()
    {
        var pause = Armed(10.0);

        Assert.False(pause.Continue());
        Assert.Equal(MovieCueAction.None, pause.Frame(3, 1.0));
    }

    [Fact]
    public void TheGamesOwnResumeOfAHeldMovieIsUndoneWithTheLimitCountedAfresh()
    {
        var pause = Armed(10.0, 20.0);
        pause.Frame(3, 10.0);
        pause.Paused(3, paused: true);
        now += 50_000;

        // #2160: the game resumes every movie as its window gets the focus back (2026-12-17 session).
        pause.Paused(3, paused: false);

        Assert.True(pause.Holding);
        Assert.Equal(MovieCueAction.Pause, pause.Frame(3, 10.1));
        pause.Paused(3, paused: true);
        Assert.Equal(MovieCueAction.None, pause.Frame(3, 10.1));
        now += 59_999;
        Assert.Equal(MovieCueAction.None, pause.Frame(3, 10.1));
        Assert.True(pause.Continue());
        Assert.Equal(MovieCueAction.Resume, pause.Frame(3, 10.1));
        Assert.Equal([0], reached);
    }

    [Fact]
    public void InputIsBlockedUntilTheMovieResumesOnItsNextFrameAfterContinue()
    {
        var pause = Armed(10.0);
        pause.Frame(3, 10.0);
        Assert.True(pause.Continue());
        now += MovieCuePause.ContinueGraceMilliseconds - 1;

        Assert.True(pause.BlocksPad && pause.BlocksKeys && pause.BlocksMouse);
        Assert.Equal(MovieCueAction.Resume, pause.Frame(3, 10.1));
        Assert.False(pause.Holding);
    }

    [Fact]
    public void InputReachesTheGameAgainWhenAContinuedMovieSendsNoFrame()
    {
        var pause = Armed(10.0);
        pause.Frame(3, 10.0);
        Assert.True(pause.Continue());

        now += MovieCuePause.ContinueGraceMilliseconds;

        Assert.False(pause.BlocksPad);
        Assert.False(pause.BlocksKeys);
        Assert.False(pause.BlocksMouse);
        Assert.False(pause.Continue());
        // A late frame still resumes the movie.
        Assert.Equal(MovieCueAction.Resume, pause.Frame(3, 10.1));
    }

    [Fact]
    public void ASecondContinueDoesNotExtendTheGracePeriod()
    {
        var pause = Armed(10.0);
        pause.Frame(3, 10.0);
        Assert.True(pause.Continue());
        now += MovieCuePause.ContinueGraceMilliseconds - 100;

        Assert.True(pause.Continue());
        now += 100;

        Assert.False(pause.Holding);
    }

    [Fact]
    public void AGameResumeAfterTheKeyAskedEndsTheHoldWithNoCallFromTheMod()
    {
        var pause = Armed(10.0);
        pause.Frame(3, 10.0);
        pause.Continue();

        pause.Paused(3, paused: false);

        Assert.False(pause.Holding);
        Assert.Equal(MovieCueAction.None, pause.Frame(3, 10.1));
    }

    [Fact]
    public void TheHoldLimitResumesAMovieNobodyContinued()
    {
        var pause = Armed(10.0);
        pause.Frame(3, 10.0);

        now += 59_999;
        Assert.Equal(MovieCueAction.None, pause.Frame(3, 10.0));
        now += 1;
        Assert.Equal(MovieCueAction.Resume, pause.Frame(3, 10.0));
    }

    [Fact]
    public void NoCueFiresWhileTheGameHoldsTheMoviePaused()
    {
        var pause = Armed(10.0);
        pause.Frame(3, 5.0);
        // The Skip? menu paused it.
        pause.Paused(3, paused: true);

        Assert.Equal(MovieCueAction.None, pause.Frame(3, 10.0));
        pause.Paused(3, paused: false);
        Assert.Equal(MovieCueAction.Pause, pause.Frame(3, 10.0));
    }

    [Fact]
    public void SeveralCuesPassedAtOnceFireOneAtATime()
    {
        var pause = Armed(1.0, 2.0);

        Assert.Equal(MovieCueAction.Pause, pause.Frame(3, 2.5));
        pause.Continue();
        Assert.Equal(MovieCueAction.Resume, pause.Frame(3, 2.5));
        Assert.Equal(MovieCueAction.Pause, pause.Frame(3, 2.5));
        Assert.Equal([0, 1], reached);
    }

    [Fact]
    public void TheCuesBelongToTheFirstMovieSeenAfterArming()
    {
        var pause = Armed(10.0);
        pause.Frame(3, 0.0);

        Assert.Equal(MovieCueAction.None, pause.Frame(4, 11.0));
        Assert.Equal(MovieCueAction.Pause, pause.Frame(3, 11.0));
    }

    [Fact]
    public void ArmingAgainStartsTheNextMovieFromItsFirstCue()
    {
        var pause = Armed(10.0);
        pause.Frame(3, 10.0);
        pause.Continue();
        pause.Frame(3, 10.0);

        pause.Arm([1.0], reached.Add);

        Assert.Equal(MovieCueAction.Pause, pause.Frame(5, 1.0));
        Assert.Equal([0, 0], reached);
    }

    // A Start press during a hold may skip the movie: its step never runs again, so its hold must not block for good.
    [Fact]
    public void AHoldWhoseMovieStoppedLapsesAtTheLimitForTheKeyAndTheNextMovie()
    {
        var pause = Armed(10.0);
        pause.Frame(3, 10.0);

        now += 30_000;
        Assert.True(pause.Holding);
        Assert.Equal(MovieCueAction.None, pause.Frame(4, 1.0));
        now += 30_000;
        Assert.False(pause.Holding);
        Assert.False(pause.Continue());

        pause.Arm([1.0], reached.Add);
        Assert.Equal(MovieCueAction.Pause, pause.Frame(4, 1.0));
        Assert.Equal([0, 0], reached);
    }

    [Fact]
    public void ALapsedHoldClearsOnAnotherMoviesFrame()
    {
        var pause = Armed(10.0);
        pause.Frame(3, 10.0);
        now += 60_000;

        Assert.Equal(MovieCueAction.None, pause.Frame(4, 0.0));

        Assert.False(pause.Holding);
        Assert.Equal(MovieCueAction.None, pause.Frame(3, 11.0));
    }

    [Fact]
    public void ArmingForgetsAGamePauseOfAnOldMovie()
    {
        var pause = Armed(10.0);
        pause.Frame(3, 5.0);
        // Skip? opened, then the movie was skipped: no resume ever came.
        pause.Paused(3, paused: true);

        pause.Arm([1.0], reached.Add);

        Assert.Equal(MovieCueAction.Pause, pause.Frame(3, 1.0));
    }

    [Fact]
    public void DisarmedNothingFires()
    {
        var pause = Armed(10.0);
        pause.Disarm();

        Assert.False(pause.Wanted);
        Assert.Equal(MovieCueAction.None, pause.Frame(3, 11.0));
    }

    [Fact]
    public void TurningTheSettingOffReleasesAHeldMovie()
    {
        var pause = Armed(10.0);
        pause.Frame(3, 10.0);

        on = false;

        Assert.True(pause.Wanted);
        Assert.Equal(MovieCueAction.Resume, pause.Frame(3, 10.0));
        Assert.False(pause.Wanted);
        Assert.Equal(MovieCueAction.None, pause.Frame(3, 30.0));
    }

    [Fact]
    public void OffNothingIsWantedAndNoCueFires()
    {
        on = false;
        var pause = Armed(10.0);

        Assert.False(pause.Wanted);
        Assert.Equal(MovieCueAction.None, pause.Frame(3, 11.0));
        Assert.Empty(reached);
    }

    [Fact]
    public void TheTimeIsTheFloatInXmm0sLowHalfWhateverTheHighHalfHolds()
    {
        var bits = BitConverter.SingleToInt32Bits(12.25f);
        var xmm0 = BitConverter.Int64BitsToDouble(unchecked((long)0xDEADBEEF_00000000UL) | (uint)bits);

        Assert.Equal(12.25, MovieCuePause.FloatInLowHalf(xmm0));
        Assert.Equal(0.0, MovieCuePause.FloatInLowHalf(0.0));
    }

    // #2489: a cue only for the key never pauses the movie by itself; the key asks for the latest one passed.
    private MovieCuePause ArmedWithMinor(double[] cues, params int[] minor)
    {
        var pause = new MovieCuePause(() => on, () => now, holdLimitMilliseconds: 60_000);
        pause.Arm(cues, reached.Add, "e90_001_001", minor.Contains);
        return pause;
    }

    [Fact]
    public void AMinorCueNeitherPausesNorIsSaid()
    {
        var pause = ArmedWithMinor([10.0, 20.0], 0);

        Assert.Equal(MovieCueAction.None, pause.Frame(3, 10.0));
        Assert.Empty(reached);
        Assert.False(pause.Holding);
        Assert.Equal(MovieCueAction.Pause, pause.Frame(3, 20.0));
        Assert.Equal([1], reached);
    }

    [Fact]
    public void AskingPausesOnTheNextFrameAndSaysTheLatestMinorCuePassed()
    {
        var pause = ArmedWithMinor([10.0, 12.0, 20.0], 0, 1, 2);
        Assert.False(pause.MinorReady);
        Assert.False(pause.AskMinor());
        pause.Frame(3, 10.0);
        pause.Frame(3, 12.0);

        Assert.True(pause.MinorReady);
        Assert.True(pause.AskMinor());
        Assert.Empty(reached);
        Assert.Equal(MovieCueAction.Pause, pause.Frame(3, 15.0));

        Assert.Equal([1], reached);
        Assert.True(pause.BlocksPad && pause.BlocksKeys && pause.BlocksMouse);
        Assert.False(pause.MinorReady);
        Assert.True(pause.Continue());
        Assert.Equal(MovieCueAction.Resume, pause.Frame(3, 15.0));
        Assert.Equal(MovieCueAction.None, pause.Frame(3, 15.1));
        Assert.False(pause.AskMinor());
    }

    [Fact]
    public void AnAskedPauseHasTheSameLimit()
    {
        var pause = ArmedWithMinor([10.0], 0);
        pause.Frame(3, 10.0);
        pause.AskMinor();
        pause.Frame(3, 10.1);

        now += 59_999;
        Assert.Equal(MovieCueAction.None, pause.Frame(3, 10.1));
        now += 1;
        Assert.Equal(MovieCueAction.Resume, pause.Frame(3, 10.1));
    }

    [Fact]
    public void AStopForgetsTheMinorCuesBeforeIt()
    {
        var pause = ArmedWithMinor([10.0, 20.0], 0);
        pause.Frame(3, 10.0);
        pause.Frame(3, 20.0);
        pause.Continue();
        pause.Frame(3, 20.0);
        pause.Frame(3, 20.1);

        Assert.False(pause.AskMinor());
    }

    [Fact]
    public void AskedAsAnotherCueIsDueTheMinorOneIsReadFirstAndTheOtherStillPauses()
    {
        var pause = ArmedWithMinor([10.0, 20.0], 0);
        pause.Frame(3, 10.0);
        pause.AskMinor();

        Assert.Equal(MovieCueAction.Pause, pause.Frame(3, 20.0));
        pause.Continue();
        Assert.Equal(MovieCueAction.Resume, pause.Frame(3, 20.0));
        Assert.Equal(MovieCueAction.Pause, pause.Frame(3, 20.0));
        Assert.Equal([0, 1], reached);
    }

    [Fact]
    public void JustPausedIsTheFirstMomentOfAPauseNobodyAskedFor()
    {
        var pause = ArmedWithMinor([10.0, 20.0], 0);
        pause.Frame(3, 10.0);
        Assert.False(pause.JustPaused);
        pause.AskMinor();
        pause.Frame(3, 10.1);
        Assert.False(pause.JustPaused);
        pause.Continue();
        pause.Frame(3, 10.1);

        pause.Frame(3, 20.0);
        now += MovieCuePause.JustPausedMilliseconds - 1;
        Assert.True(pause.JustPaused);
        now += 1;
        Assert.False(pause.JustPaused);
        Assert.True(pause.Holding);
    }

    // The movie ended or was skipped: the key must do its usual work, such as the recap.
    [Fact]
    public void AMovieThatStoppedSteppingHasNoMinorCueToAskFor()
    {
        var pause = ArmedWithMinor([10.0], 0);
        pause.Frame(3, 10.0);
        now += MovieCuePause.ContinueGraceMilliseconds;
        pause.Frame(4, 1.0);

        Assert.False(pause.MinorReady);
        Assert.False(pause.AskMinor());
    }

    [Fact]
    public void WhileTheGamePausesTheMovieNoMinorCueIsAskedForAndAnOldAskIsDropped()
    {
        var pause = ArmedWithMinor([10.0], 0);
        pause.Frame(3, 10.0);
        Assert.True(pause.AskMinor());
        pause.Paused(3, paused: true);

        Assert.Equal(MovieCueAction.None, pause.Frame(3, 10.0));
        Assert.False(pause.MinorReady);
        now += 5000;
        pause.Paused(3, paused: false);

        Assert.Equal(MovieCueAction.None, pause.Frame(3, 10.1));
        Assert.True(pause.MinorReady);
        Assert.Empty(reached);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ANewMovieForgetsTheLastOnesMinorCueAndAsk(bool armedAgain)
    {
        var pause = ArmedWithMinor([10.0], 0);
        pause.Frame(3, 10.0);
        pause.AskMinor();

        if (armedAgain)
        {
            pause.Arm([5.0], reached.Add);
        }
        else
        {
            pause.Disarm();
        }

        Assert.False(pause.MinorReady);
        Assert.Equal(MovieCueAction.None, pause.Frame(3, 1.0));
        Assert.Empty(reached);
    }

    [Fact]
    public void WithTheSettingOffNoMinorCueIsAskedFor()
    {
        var pause = ArmedWithMinor([10.0], 0);
        pause.Frame(3, 10.0);
        pause.AskMinor();

        on = false;

        Assert.False(pause.AskMinor());
        Assert.Equal(MovieCueAction.None, pause.Frame(3, 10.1));
        Assert.Empty(reached);
    }

    [Fact]
    public void ArmingRejectsCuesOutOfOrderOrNotFinite()
    {
        var pause = new MovieCuePause(() => true, () => now, holdLimitMilliseconds: 60_000);

        Assert.Throws<ArgumentException>(() => pause.Arm([2.0, 1.0], reached.Add));
        Assert.Throws<ArgumentException>(() => pause.Arm([double.NaN], reached.Add));
    }
}
