namespace Metaphor.Architecture.Tests;

/// <summary>#1872: a feature reads time from the mod's clock, which a replay can move, never from the system's.</summary>
[Trait("Category", "Unit")]
public sealed class ModClockRuleTests
{
    [Theory]
    [InlineData("System.Environment.TickCount64", "get_TickCount64")]
    [InlineData("System.DateTime.UtcNow.Ticks", "get_UtcNow")]
    [InlineData("System.DateTimeOffset.Now.Ticks", "get_Now")]
    [InlineData("System.TimeProvider.System.GetTimestamp()", "get_System")]
    [InlineData("System.Diagnostics.Stopwatch.GetTimestamp()", "GetTimestamp")]
    public void AFeatureReadingTheSystemClockIsAViolationThatNamesTheContextsClock(string read, string member)
    {
        var violations = Rules.FeaturesReadTheModsClock(Plant.Compile(
            "Metaphor.Features.Bells", $"public sealed class Chime {{ public long Now() => {read}; }}"));

        var violation = Assert.Single(violations);
        Assert.Contains("Chime reads the system clock", violation, StringComparison.Ordinal);
        Assert.Contains(member, violation, StringComparison.Ordinal);
        Assert.Contains("Clock or Time", violation, StringComparison.Ordinal);
    }

    [Fact]
    public void ADefaultInALambdaCounts()
    {
        var violations = Rules.FeaturesReadTheModsClock(Plant.Compile(
            "Metaphor.Features.Bells",
            "public sealed class Chime { public System.Func<long> Clock { get; init; } = () => System.Environment.TickCount64; }"));

        Assert.Single(violations);
    }

    [Fact]
    public void CoreMayReadTheSystemClock()
    {
        Assert.Empty(Rules.FeaturesReadTheModsClock(Plant.Compile(
            "Metaphor.Core", "public sealed class Clock { public long Now() => System.Environment.TickCount64; }")));
    }

    [Fact]
    public void AFeatureTakingATimeProviderComplies()
    {
        Assert.Empty(Rules.FeaturesReadTheModsClock(Plant.Compile(
            "Metaphor.Features.Bells",
            "public sealed class Chime(System.TimeProvider time) { public long Now() => time.GetTimestamp(); }")));
    }

    [Theory]
    [MemberData(nameof(Scanned.Names), MemberType = typeof(Scanned))]
    public void RealAssembliesComply(string name)
    {
        var violations = Rules.FeaturesReadTheModsClock(Scanned.Load(name));

        Assert.True(violations.Count == 0, string.Join(Environment.NewLine, violations));
    }
}
