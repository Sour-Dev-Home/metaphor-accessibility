namespace Metaphor.Architecture.Tests;

/// <summary>The playthrough probes (#1598) run in dev mode only (ADR 0034): their reads are made only where the opt-in
/// decision, which takes dev mode (HookOptInTests), lets them, and only they copy game-data blocks.</summary>
[Trait("Category", "Unit")]
public sealed class PlaythroughProbeRuleTests
{
    private const string Probes = "Metaphor.Hooks.PlaythroughProbeMemory";

    [Fact]
    public void TheProbeReadsAreMadeOnlyThroughTheDevModeOptIn()
    {
        var hookLayer = Scanned.Load(Rules.HookLayer);

        Assert.Equal([$"{Probes}::OptedIn"], Rules.CallersOf(hookLayer, Probes, ".ctor"));
        Assert.Contains($"{Probes}::OptedIn", Rules.CallersOf(hookLayer, "Metaphor.Core.HookOptIn", "Decide"));
    }

    [Fact]
    public void OnlyTheProbesCopyGameDataBlocks() =>
        Assert.All(
            Rules.CallersOf(Scanned.Load(Rules.HookLayer), "Metaphor.Hooks.GameDataRead", "Block"),
            caller => Assert.StartsWith(Probes + "::", caller, StringComparison.Ordinal));
}
