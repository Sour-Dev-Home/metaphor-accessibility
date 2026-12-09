namespace Metaphor.Core.Tests;

/// <summary>Whether a run installs a hook: dev-only hooks only in dev mode (ADR 0034), opt-in hooks only when their file
/// is in the mod's folder.</summary>
[Trait("Category", "Unit")]
public sealed class HookOptInTests
{
    private static readonly DevMode On = DevMode.Read(_ => true);

    private static bool NoFiles(string name) => false;

    private static DevMode Mode(bool on) => on ? On : DevMode.Off;

    [Theory]
    [InlineData(false, true, HookInclusion.Included)]
    [InlineData(false, false, HookInclusion.Included)]
    [InlineData(true, true, HookInclusion.Included)]
    [InlineData(true, false, HookInclusion.NotInDevMode)]
    public void ADevOnlyHookIsLeftOutWithoutDevMode(bool devOnly, bool devMode, HookInclusion expected) =>
        Assert.Equal(expected, HookOptIn.Decide(devOnly, optInFile: null, Mode(devMode), NoFiles));

    // #223: an opt-in is active only when every one of its hooks went in, as a pair works only with both.
    [Fact]
    public void AnOptInIsActiveOnlyWhenEachOfItsHooksWentIn() =>
        Assert.Equal(
            [new OptInState("dialogue window", false), new OptInState("text panes", true)],
            HookOptIn.Summarize([("dialogue window", true), ("text panes", true), ("dialogue window", false)]));

    [Fact]
    public void WithNoOptedInHooksThereAreNoOptIns() => Assert.Empty(HookOptIn.Summarize([]));

    [Fact]
    public void AnOptInHookIsLeftOutWithoutItsFile() =>
        Assert.Equal(HookInclusion.NotOptedIn, HookOptIn.Decide(true, "opt-in.txt", On, NoFiles));

    [Fact]
    public void AnOptInHookIsIncludedWhenItsFileIsThere() =>
        Assert.Equal(HookInclusion.Included, HookOptIn.Decide(true, "opt-in.txt", On, name => name == "opt-in.txt"));

    [Fact]
    public void ADevOnlyOptInHookStaysOutWithoutDevModeEvenWithItsFile() =>
        Assert.Equal(HookInclusion.NotInDevMode, HookOptIn.Decide(true, "opt-in.txt", DevMode.Off, _ => true));

    [Theory]
    [InlineData("../opt-in.txt")]
    [InlineData("sub/opt-in.txt")]
    [InlineData("sub\\opt-in.txt")]
    [InlineData("C:opt-in.txt")]
    [InlineData("..")]
    [InlineData(" ")]
    [InlineData("")]
    public void AnOptInFileOutsideTheModsFolderNeverOptsIn(string name)
    {
        var asked = false;

        var inclusion = HookOptIn.Decide(true, name, On, _ => asked = true);

        Assert.Equal(HookInclusion.NotOptedIn, inclusion);
        Assert.False(asked);
    }
}
