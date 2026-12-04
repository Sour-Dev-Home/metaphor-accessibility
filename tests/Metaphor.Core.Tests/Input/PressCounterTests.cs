using Metaphor.Core.Input;

namespace Metaphor.Core.Tests.Input;

/// <summary>The press counts for the speech timing log (#1462): new presses only, never which.</summary>
[Trait("Category", "Unit")]
public sealed class PressCounterTests
{
    private readonly List<int> counts = [];
    private readonly PressCounter counter;

    public PressCounterTests() => counter = new PressCounter(counts.Add);

    [Fact]
    public void APadButtonCountsOnceWhenItGoesDownNotWhileHeld()
    {
        Assert.Equal(0x1000, counter.Pad(0, 0x1000, made: true));
        counter.Pad(0, 0x1000, made: true);
        counter.Pad(0, 0, made: true);
        counter.Pad(0, 0x1000 | 0x2000, made: true);

        Assert.Equal([1, 2], counts);
    }

    [Fact]
    public void APadReadNotMadeIsSkipped()
    {
        counter.Pad(0, 0x1000, made: false);

        Assert.Empty(counts);
    }

    [Fact]
    public void EachPadIsCountedOnItsOwn()
    {
        counter.Pad(0, 0x1000, made: true);
        counter.Pad(1, 0x1000, made: true);

        Assert.Equal([1, 1], counts);
    }

    [Fact]
    public void AKeyCountsOnceWhenItGoesDownNotWhileHeld()
    {
        IReadOnlyList<int> keys = [13];
        Assert.Same(keys, counter.Keys(keys));
        counter.Keys([13]);
        counter.Keys([13, 37]);
        counter.Keys([]);
        counter.Keys([13]);

        Assert.Equal([1, 1, 1], counts);
    }
}
