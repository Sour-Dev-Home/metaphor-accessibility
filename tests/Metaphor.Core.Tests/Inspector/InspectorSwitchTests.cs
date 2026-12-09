using Metaphor.Core.Inspector;

namespace Metaphor.Core.Tests.Inspector;

/// <summary>The live inspector's pipe opens only in dev mode with its opt-in file (ADR 0034, architecture rule 17): a
/// player's run never listens, even with the file in the mod's folder.</summary>
[Trait("Category", "Unit")]
public sealed class InspectorSwitchTests
{
    private static readonly DevMode On = DevMode.Read(_ => true);

    private static bool OptedIn(string name) => name == InspectorSwitch.OptInFile;

    [Fact]
    public void WithDevModeOffThePipeStaysShutEvenWithTheOptInFile() =>
        Assert.False(InspectorSwitch.Opens(DevMode.Off, OptedIn));

    [Fact]
    public void InDevModeThePipeOpensWithTheOptInFile() => Assert.True(InspectorSwitch.Opens(On, OptedIn));

    [Fact]
    public void InDevModeThePipeStaysShutWithoutTheOptInFile() => Assert.False(InspectorSwitch.Opens(On, _ => false));
}
