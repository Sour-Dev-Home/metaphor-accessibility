namespace Metaphor.Core.Tests;

/// <summary>Dev mode (ADR 0034): on only when its file is in the mod's folder, off otherwise.</summary>
[Trait("Category", "Unit")]
public sealed class DevModeTests
{
    [Fact]
    public void ItIsOffWithoutItsFile() => Assert.False(DevMode.Read(_ => false).IsOn);

    [Fact]
    public void ItIsOnWithItsFile() => Assert.True(DevMode.Read(name => name == "dev-mode.txt").IsOn);

    [Fact]
    public void AnOptInFileDoesNotTurnItOn() =>
        Assert.False(DevMode.Read(name => name.StartsWith("opt-in-", StringComparison.Ordinal)).IsOn);

    [Fact]
    public void ItIsAskedOnlyForItsOwnBareFileName()
    {
        var asked = new List<string>();

        DevMode.Read(name =>
        {
            asked.Add(name);
            return false;
        });

        Assert.Equal(["dev-mode.txt"], asked);
    }

    [Fact]
    public void OffIsOff() => Assert.False(DevMode.Off.IsOn);
}
