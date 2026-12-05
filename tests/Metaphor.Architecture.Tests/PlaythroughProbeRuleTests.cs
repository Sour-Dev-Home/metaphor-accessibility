namespace Metaphor.Architecture.Tests;

/// <summary>The playthrough probes (#1598) are Debug only: the hook layer has their reads, and the game-data block
/// copy they use, exactly when it is a Debug build, so a Release build registers none of them. CI and the package are
/// Release builds, where these assert their absence.</summary>
[Trait("Category", "Unit")]
public sealed class PlaythroughProbeRuleTests
{
    [Fact]
    public void TheHookLayerHasTheProbeReadsOnlyInADebugBuild()
    {
        var hookLayer = Scanned.Load(Rules.HookLayer);

        Assert.Equal(
            Rules.IsDebugBuild(hookLayer),
            hookLayer.MainModule.GetType("Metaphor.Hooks.PlaythroughProbeMemory") is not null);
    }

    [Fact]
    public void TheHookLayerCopiesGameDataBlocksOnlyInADebugBuild()
    {
        var gameData = Scanned.Load(Rules.HookLayer).MainModule.GetType("Metaphor.Hooks.GameDataRead");

        Assert.Equal(
            Rules.IsDebugBuild(Scanned.Load(Rules.HookLayer)),
            gameData.Methods.Any(method => method.Name == "Block"));
    }
}
