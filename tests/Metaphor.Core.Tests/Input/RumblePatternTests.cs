using Metaphor.Core.Input;
using Metaphor.Core.Navigation;
using Metaphor.Core.Settings;

namespace Metaphor.Core.Tests.Input;

/// <summary>The rumble cues' patterns (#2288): each ledge band has its own feel, a nearer drop is felt harder, and the
/// rumble switch and strength gate and scale every pattern.</summary>
[Trait("Category", "Unit")]
public sealed class RumblePatternTests
{
    [Fact]
    public void EachLedgeBandHasItsOwnPattern()
    {
        // The mod's own choices, as literals so changing them fails here: a fall is one low thump, a high drop two
        // harder ones with a gap, an open edge a buzz on the high motor alone.
        Assert.Equal([new RumbleStep(0x5000, 0, Ms(140))], Steps(RumblePatterns.ForLedge(LedgeBand.Fall)));
        Assert.Equal(
            [new RumbleStep(0x7000, 0, Ms(110)), new RumbleStep(0, 0, Ms(90)), new RumbleStep(0x7000, 0, Ms(110))],
            Steps(RumblePatterns.ForLedge(LedgeBand.High)));
        Assert.Equal([new RumbleStep(0, 0x5000, Ms(100))], Steps(RumblePatterns.ForLedge(LedgeBand.Open)));
    }

    [Fact]
    public void ScalingKeepsTheTimingAndGapsAndClampsTheShare()
    {
        var half = RumblePatterns.High.Scaled(0.5);

        Assert.Equal(
            [new RumbleStep(0x3800, 0, Ms(110)), new RumbleStep(0, 0, Ms(90)), new RumbleStep(0x3800, 0, Ms(110))],
            Steps(half));
        Assert.Equal(Steps(RumblePatterns.Edge), Steps(RumblePatterns.Edge.Scaled(3)));
    }

    [Fact]
    public void APatternNeedsStepsThatEachLast()
    {
        Assert.Throws<ArgumentException>(() => new RumblePattern());
        Assert.Throws<ArgumentException>(() => new RumblePattern(new RumbleStep(1, 1, TimeSpan.Zero)));
    }

    [Theory]
    [InlineData("""{ "field": { "rumble": true } }""", 0x5000)]
    [InlineData("""{ "field": { "rumble": true }, "limits": { "field": { "rumbleStrength": 50 } } }""", 0x2800)]
    // Below the slider's least, 10 percent.
    [InlineData("""{ "field": { "rumble": true }, "limits": { "field": { "rumbleStrength": 0 } } }""", 0x0800)]
    public void TheSwitchOnPlaysAtTheStrengthSet(string file, int low)
    {
        var inner = new Recording();
        var settings = Parse(file);

        RumbleSettings.Behind(() => settings, inner).Play(RumblePatterns.Fall);

        Assert.Equal([new RumbleStep((ushort)low, 0, Ms(140))], Steps(Assert.Single(inner.Played)));
    }

    [Theory]
    [InlineData("{}", false)] // Testing, so off by default.
    [InlineData("""{ "field": { "rumble": false } }""", true)] // Off by hand, even in a by-ear session.
    public void TheSwitchOffPlaysNothing(string file, bool testingOn)
    {
        var inner = new Recording();
        var settings = Parse(file).WithTesting(testingOn);

        RumbleSettings.Behind(() => settings, inner).Play(RumblePatterns.Fall);

        Assert.Empty(inner.Played);
    }

    private static ModSettings Parse(string file) => ModSettings.Parse(
        file, SettingCatalogue.From([RumbleSetting.Rumble]), _ => { });

    private static TimeSpan Ms(int milliseconds) => TimeSpan.FromMilliseconds(milliseconds);

    private static List<RumbleStep> Steps(RumblePattern pattern) => [.. pattern.Steps];

    private sealed class Recording : IPadRumble
    {
        public List<RumblePattern> Played { get; } = [];

        public void Play(RumblePattern pattern) => Played.Add(pattern);
    }
}
