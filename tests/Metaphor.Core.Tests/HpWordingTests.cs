using Metaphor.Core.Battle;

namespace Metaphor.Core.Tests;

/// <summary>HP against its maximum (#1287): "max" when full.</summary>
public sealed class HpWordingTests
{
    [Fact]
    public void FullHpSaysMax() => Assert.Equal("550 max", HpWording.Of(550, 550));

    [Fact]
    public void NotFullHpSaysOf() => Assert.Equal("540 of 550", HpWording.Of(540, 550));

    [Fact]
    public void UnknownMaxSaysTheValue() => Assert.Equal("550", HpWording.Of(550, null));

    [Fact]
    public void AllFullUnitsSayMax() =>
        Assert.Equal("5 and 5 max", HpWording.Of([5, 5], 5, items => string.Join(" and ", items)));

    [Fact]
    public void MixedUnitsSayOf() =>
        Assert.Equal("4 and 5 of 5", HpWording.Of([4, 5], 5, items => string.Join(" and ", items)));
}
