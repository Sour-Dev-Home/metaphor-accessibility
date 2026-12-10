namespace Metaphor.Core.Tests;

/// <summary>The story jump's pending change (#1919): refused without dev mode, taken once, and split into the flag
/// table's dwords as the flag test reads them (bit <c>n &amp; 31</c> of dword <c>n &gt;&gt; 5</c>).</summary>
[Trait("Category", "Unit")]
public sealed class StoryFlagWritesTests
{
    private static StoryFlagChange Change(int[] on, int[] off) => new(on, off, _ => { });

    [Fact]
    public void WithoutDevModeARequestIsRefusedAndNothingWaits()
    {
        var writes = new StoryFlagWrites(DevMode.Off);

        Assert.False(writes.Request(Change([0x1174], [])));
        Assert.False(writes.Pending);
        Assert.Null(writes.Take());
    }

    [Fact]
    public void InDevModeTheLatestRequestIsTakenOnce()
    {
        var writes = new StoryFlagWrites(DevMode.Read(_ => true));
        var first = Change([1], []);
        var second = Change([2], []);

        Assert.True(writes.Request(first));
        Assert.True(writes.Request(second));
        Assert.True(writes.Pending);
        Assert.Same(second, writes.Take());
        Assert.Null(writes.Take());
    }

    [Fact]
    public void FlagsAreGroupedByDwordWithTheirBits()
    {
        var words = StoryFlagWord.Of(Change([0x1174, 0x1176, 0x20], [0x1180, 0x21]));

        Assert.Equal(
            [new StoryFlagWord(1, 1 << 0, 1 << 1), new StoryFlagWord(0x8b, (1 << 20) | (1 << 22), 0),
             new StoryFlagWord(0x8c, 0, 1 << 0)],
            words);
    }

    [Fact]
    public void AFlagBothOnAndOffIsTurnedOn()
    {
        var word = Assert.Single(StoryFlagWord.Of(Change([5], [5, 6])));

        Assert.Equal(new StoryFlagWord(0, 1 << 5, 1 << 6), word);
    }

    [Fact]
    public void ApplyingAWordSetsAndClearsOnlyItsBits()
    {
        var word = new StoryFlagWord(0, 0b0101, 0b0010);

        Assert.Equal(0b1101, word.Apply(0b1010));
        Assert.Equal(unchecked((int)0x80000000), new StoryFlagWord(0, 1 << 31, 0).Apply(0));
    }
}
