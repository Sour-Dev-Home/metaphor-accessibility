using Metaphor.Core.Input;

namespace Metaphor.Core.Tests.Input;

/// <summary>A load started by the first input read (#923): once, by a pad or a keys read, with the read handed on.</summary>
[Trait("Category", "Unit")]
public sealed class StartOnFirstInputTests
{
    private int starts;

    private StartOnFirstInput Controls() => new(() =>
    {
        starts++;
        return Task.CompletedTask;
    });

    [Fact]
    public void NothingStartsBeforeAnInput()
    {
        _ = Controls();

        Assert.Equal(0, starts);
    }

    [Fact]
    public void TheFirstReadStartsItOnceAndEveryReadIsHandedOn()
    {
        var controls = Controls();

        Assert.Equal(0x10, controls.Pad(0, 0x10, made: true));
        Assert.Equal([5], controls.Keys([5]));
        Assert.Equal(0x20, controls.Pad(0, 0x20, made: false));

        Assert.Equal(1, starts);
    }

    [Fact]
    public void AKeysReadStartsItToo()
    {
        Controls().Keys([]);

        Assert.Equal(1, starts);
    }
}
