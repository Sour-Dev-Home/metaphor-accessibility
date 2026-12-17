using Metaphor.Core.Menus;

namespace Metaphor.Core.Tests.Menus;

/// <summary>Which movie the cues belong to, what the game gets while one is held, and the report log's lines (#2160):
/// in the 2026-12-17 session the play came 10 ms before the movie's file compiled, other movies stepped beside it,
/// and a press on a held movie skipped it.</summary>
[Trait("Category", "Unit")]
public sealed class MovieCueBindingTests
{
    private long now = 1000;
    private readonly List<int> reached = [];
    private readonly List<string> notes = [];

    private MovieCuePause Pause() =>
        new(() => true, () => now, holdLimitMilliseconds: 60_000) { Note = notes.Add };

    [Fact]
    public void TheCuesBelongToTheMoviePlayedJustBeforeArmingNotTheFirstOneStepping()
    {
        var pause = Pause();
        pause.Played(6);
        now += 10;
        pause.Arm([8.0], reached.Add, "e90_001_001");

        // A title movie that was already playing steps first.
        Assert.Equal(MovieCueAction.None, pause.Frame(1, 40.0));
        Assert.Equal(MovieCueAction.None, pause.Frame(6, 7.9));
        Assert.Equal(MovieCueAction.Pause, pause.Frame(6, 8.0));
    }

    [Fact]
    public void APlayLongBeforeArmingIsAnotherMoviesAndTheNextPlayTakesTheCues()
    {
        var pause = Pause();
        pause.Played(5);
        now += MovieCuePause.PlayBeforeArmMilliseconds + 1;
        pause.Arm([1.0], reached.Add);

        Assert.Equal(MovieCueAction.None, pause.Frame(5, 2.0));
        pause.Played(7);
        Assert.Equal(MovieCueAction.None, pause.Frame(5, 2.0));
        Assert.Equal(MovieCueAction.Pause, pause.Frame(7, 1.0));
    }

    [Fact]
    public void ACueAtZeroHoldsTheMovieOnItsFirstFrame()
    {
        var pause = Pause();
        pause.Played(8);
        pause.Arm([0.0, 5.9], reached.Add);

        Assert.Equal(MovieCueAction.Pause, pause.Frame(8, 0.0));
        Assert.Equal([0], reached);
    }

    [Fact]
    public void TheMovieStartIsHeldOnlyJustAfterAPlayWithTheSettingOn()
    {
        var on = true;
        var pause = new MovieCuePause(() => on, () => now, 60_000);

        Assert.False(pause.HoldsMovieStart);
        pause.Played(2);
        Assert.True(pause.HoldsMovieStart);
        // An old play is another movie's: the card isn't left to a hold that may never come.
        now += MovieCuePause.PlayBeforeArmMilliseconds + 1;
        Assert.False(pause.HoldsMovieStart);
        pause.Played(3);
        on = false;
        Assert.False(pause.HoldsMovieStart);
    }

    [Fact]
    public void WhileAMovieIsHeldTheGameGetsNoButtonsOrKeys()
    {
        var pause = Pause();
        pause.Played(8);
        pause.Arm([1.0], reached.Add);
        Assert.False(pause.BlocksPad);

        pause.Frame(8, 1.0);

        Assert.True(pause.BlocksPad);
        Assert.True(pause.BlocksKeys);
        pause.Continue();
        pause.Frame(8, 1.0);
        Assert.False(pause.BlocksPad);
        Assert.False(pause.BlocksKeys);
    }

    [Fact]
    public void AHoldPastItsLimitBlocksNothing()
    {
        var pause = Pause();
        pause.Played(8);
        pause.Arm([1.0], reached.Add);
        pause.Frame(8, 1.0);

        now += 60_000;

        Assert.False(pause.BlocksPad);
        Assert.False(pause.BlocksKeys);
    }

    [Fact]
    public void EachPlayArmingHoldResumeAndGamePauseIsNoted()
    {
        var pause = Pause();
        pause.Played(8);
        pause.Arm([5.9], reached.Add, "e90_002_001");
        pause.Frame(8, 5.95);
        pause.Paused(8, paused: true);
        pause.Paused(8, paused: false);
        pause.Frame(8, 5.95);
        pause.Continue();
        pause.Frame(8, 5.95);
        pause.Paused(8, paused: true);

        Assert.Equal(
            [
                "movie: play id=8",
                "movie: 1 cues of e90_002_001 armed, on id=8",
                "movie: hold id=8 e90_002_001 cue 0 of 1 at 5.95 s, due 5.90 s",
                "movie: game resumed held id=8",
                "movie: held again id=8 at 5.95 s",
                "movie: resume id=8 at 5.95 s (key)",
                "movie: game paused id=8",
            ],
            notes);
    }
}
