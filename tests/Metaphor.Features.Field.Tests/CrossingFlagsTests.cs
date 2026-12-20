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

    // #2224: a ladder's shutting flag counts as off only once read off; unread, unreadable or with the setting off it
    // counts as on, so the ladder is never used on a guess.
    [Fact]
    public void AFlagIsOffOnlyOnceReadOff()
    {
        var flags = Flags();
        Assert.False(flags.Off(2));

        flags.Poll();
        Assert.Equal([false, true, false], Enumerable.Range(1, 3).Select(flags.Off));

        on = false;
        flags.Poll();
        Assert.False(flags.Off(2));
    }

    [Theory]
    [InlineData(true, null, true)]
    [InlineData(true, 2, true)]
    [InlineData(true, 1, false)]
    [InlineData(true, 3, false)]
    [InlineData(false, null, false)]
    [InlineData(false, 2, false)]
    public void ALadderIsUsedWithItsSettingOnAndItsShuttingFlagReadOff(bool ladders, int? shut, bool used)
    {
        var flags = new CrossingFlags(() => on, flag => game[flag], () => [1, 2, 3], () => now, () => ladders);
        flags.Poll();

        Assert.Equal(used, flags.Ladders(shut));
    }

    private CrossingFlags Flags() => new(() => on, flag =>
    {
        reads++;
        return game[flag];
    }, () => [1, 2, 3], () => now);
}
