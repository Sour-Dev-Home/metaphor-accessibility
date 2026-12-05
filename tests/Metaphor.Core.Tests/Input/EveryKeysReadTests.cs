using Metaphor.Core.Input;

namespace Metaphor.Core.Tests.Input;

/// <summary>A read polled on each keys read (#652): the keys and the pad's buttons handed on unchanged.</summary>
[Trait("Category", "Unit")]
public sealed class EveryKeysReadTests
{
    [Fact]
    public void EachKeysReadCallsItAndEveryReadIsHandedOn()
    {
        var reads = 0;
        var controls = new EveryKeysRead(() => reads++);

        Assert.Equal(0x10, controls.Pad(0, 0x10, made: true));
        Assert.Equal(0, reads);
        Assert.Equal([0x78], controls.Keys([0x78]));
        Assert.Equal([], controls.Keys([]));
        Assert.Equal(2, reads);
    }
}
