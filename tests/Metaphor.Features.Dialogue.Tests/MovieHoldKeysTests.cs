namespace Metaphor.Features.Dialogue.Tests;

/// <summary>The confirm press on a held movie (#2160): in the 2026-12-17 session an A press on a movie the mod held
/// skipped it, so A, Enter or Space alone lets the movie go on, and the press stays the mod's until let go.</summary>
[Trait("Category", "Unit")]
public sealed class MovieHoldKeysTests
{
    private const int A = MovieHoldKeys.ConfirmButton;
    private const int Triggers = 0x0100 | 0x0200;
    private bool holding = true;
    private int resumed;
    private readonly MovieHoldKeys keys;

    public MovieHoldKeysTests() => keys = new MovieHoldKeys(() =>
    {
        if (!holding)
        {
            return false;
        }
        resumed++;
        holding = false;
        return true;
    });

    [Fact]
    public void APressOnAHeldMovieLetsItGoOnAndIsKeptFromTheGameUntilLetGo()
    {
        Assert.Equal(0, keys.Pad(0, A, made: true));
        Assert.Equal(1, resumed);
        // Still held after the movie went on: the game doesn't get it as a new press.
        Assert.Equal(0, keys.Pad(0, A, made: true));
        Assert.Equal(0, keys.Pad(0, 0, made: true));
        Assert.Equal(A, keys.Pad(0, A, made: true));
        Assert.Equal(1, resumed);
    }

    [Fact]
    public void WithNothingHeldAReachesTheGame()
    {
        holding = false;

        Assert.Equal(A, keys.Pad(0, A, made: true));
        Assert.Equal(0, resumed);
    }

    [Fact]
    public void TheFlagChordWithAIsNoConfirm()
    {
        keys.Pad(0, Triggers | A, made: true);

        Assert.Equal(0, resumed);
    }

    [Theory]
    [InlineData(MovieHoldKeys.EnterKey)]
    [InlineData(MovieHoldKeys.SpaceKey)]
    public void EnterOrSpaceAloneLetsTheMovieGoOn(int key)
    {
        Assert.Empty(keys.Keys([key]));
        Assert.Equal(1, resumed);
        Assert.Empty(keys.Keys([key]));
        Assert.Empty(keys.Keys([]));
        Assert.Equal([key], keys.Keys([key]));
    }

    [Fact]
    public void AHeldEnterKeepsEveryKeyFromTheGameUntilLetGoSinceItIsInTheFixedKeyMask()
    {
        Assert.False(keys.BlocksKeys);
        keys.Keys([MovieHoldKeys.EnterKey]);

        Assert.True(keys.BlocksKeys);
        Assert.False(keys.BlocksPad);
        keys.Keys([]);
        Assert.False(keys.BlocksKeys);
    }

    [Fact]
    public void AReadTheGameDidNotMakeChangesNothing()
    {
        Assert.Equal(A, keys.Pad(0, A, made: false));
        Assert.Equal(0, resumed);
    }
}
