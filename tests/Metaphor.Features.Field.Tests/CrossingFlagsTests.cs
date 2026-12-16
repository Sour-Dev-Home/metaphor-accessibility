namespace Metaphor.Features.Field.Tests;

/// <summary>The story flags the action crossings wait for (#2054), read on the polls alone.</summary>
[Trait("Category", "Unit")]
public sealed class CrossingFlagsTests
{
    private readonly Dictionary<int, bool?> game = new() { [1] = true, [2] = false, [3] = null };
    private bool on = true;
    private long now = 1000;
    private int reads;

    [Fact]
    public void ACrossingIsUsableWhenItHasNoFlagOrItsFlagWasSetAtTheLastPoll()
    {
        var flags = Flags();
        Assert.True(flags.Usable(null));
        Assert.False(flags.Usable(1));

        flags.Poll();
        Assert.Equal([true, false, false], Enumerable.Range(1, 3).Select(id => flags.Usable(id)));

        game[2] = true;
        now += CrossingFlags.IntervalMilliseconds - 1;
        flags.Poll();
        Assert.False(flags.Usable(2));
        now++;
        flags.Poll();
        Assert.True(flags.Usable(2));
        Assert.Equal(6, reads);
    }

    [Fact]
    public void OffItReadsNothing()
    {
        on = false;
        var flags = Flags();

        flags.Poll();

        Assert.Equal(0, reads);
        Assert.False(flags.Usable(1));
    }

    private CrossingFlags Flags() => new(() => on, flag =>
    {
        reads++;
        return game[flag];
    }, () => [1, 2, 3], () => now);
}
