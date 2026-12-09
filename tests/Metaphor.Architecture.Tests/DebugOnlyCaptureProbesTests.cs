namespace Metaphor.Architecture.Tests;

/// <summary>The capture probes are reached only in dev mode (ADR 0034): every build has their poll
/// (<c>CaptureProbes</c>), the only hook-layer code that writes a <c>CaptureLines</c> line or uses the session probes'
/// reads, and it starts, and wraps the R3 rank's reads, only when dev mode is on.</summary>
[Trait("Category", "Unit")]
public sealed class DebugOnlyCaptureProbesTests
{
    private const string CaptureProbes = "Metaphor.Hooks.CaptureProbes";
    private const string DevModeIsOn = "get_IsOn";

    private const string Lines =
        """
        namespace Metaphor.Core
        {
            public static class CaptureLines { public static string Locks(string locks) => locks; }
        }
        """;

    [Fact]
    public void ACaptureLineOutsideTheProbesInAReleaseBuildIsAViolation() =>
        Assert.Contains(
            Rules.NoDebugOnlyCallsInRelease(Plant.CompileRelease(Rules.HookLayer, Lines +
                "public static class C { public static string M() => Metaphor.Core.CaptureLines.Locks(\"x\"); }")),
            v => v.Contains("Metaphor.Core.CaptureLines::Locks", StringComparison.Ordinal));

    [Fact]
    public void ACaptureLineInTheProbesPassesInAReleaseBuild() =>
        Assert.Empty(Rules.NoDebugOnlyCallsInRelease(Plant.CompileRelease(Rules.HookLayer, Lines +
            """
            namespace Metaphor.Hooks
            {
                public sealed class CaptureProbes
                {
                    public static string M() => Metaphor.Core.CaptureLines.Locks("x");
                }
            }
            """)));

    [Fact]
    public void ACaptureLineInADebugBuildPasses() =>
        Assert.Empty(Rules.NoDebugOnlyCallsInRelease(Plant.Compile(Rules.HookLayer, Lines +
            "public static class C { public static string M() => Metaphor.Core.CaptureLines.Locks(\"x\"); }")));

    [Fact]
    public void ThePollStartsOnlyInDevMode()
    {
        var hookLayer = Scanned.Load(Rules.HookLayer);

        Assert.Contains($"{CaptureProbes}::Start", Rules.CallersOf(hookLayer, "Metaphor.Core.DevMode", DevModeIsOn));
        // Start is the poll's one way in, so its dev-mode check can't be gone around.
        Assert.Equal([$"{CaptureProbes}::Start"], Rules.CallersOf(hookLayer, CaptureProbes, ".ctor"));
        Assert.Equal(
            ["Metaphor.Hooks.ModEntryPoint::StartEx"], Rules.CallersOf(hookLayer, CaptureProbes, "Start"));
    }

    // The R3 rank's capture wrapper (#1061) is made in dev mode only, by the probes' one gate.
    [Fact]
    public void TheArchetypeCaptureIsMadeOnlyInDevMode()
    {
        var hookLayer = Scanned.Load(Rules.HookLayer);

        Assert.Contains(
            $"{CaptureProbes}::Archetypes", Rules.CallersOf(hookLayer, "Metaphor.Core.DevMode", DevModeIsOn));
        Assert.Equal(
            [$"{CaptureProbes}::Archetypes"], Rules.CallersOf(hookLayer, "Metaphor.Core.ArchetypeCapture", ".ctor"));
    }

    // The session probes' reads (#1061) and the capture lines, the purse line (#1092) among them: only the probes use
    // them in a Release build.
    [Theory]
    [InlineData("Metaphor.Core.ArchetypeCapture")]
    [InlineData("Metaphor.Core.CaptureReads")]
    [InlineData("Metaphor.Core.CaptureLines")]
    [InlineData("Metaphor.Core.DataBlockChanges")]
    public void InAReleaseBuildOnlyTheProbesUseTheSessionProbeReads(string type)
    {
        var hookLayer = Scanned.Load(Rules.HookLayer);
        if (Rules.IsDebugBuild(hookLayer))
        {
            return; // the blocks still behind #if DEBUG may call them there
        }

        Assert.All(
            Rules.CallersOf(hookLayer, type),
            caller => Assert.StartsWith(CaptureProbes + "::", caller, StringComparison.Ordinal));
    }

    // The name entry keyboard reads (#1106) stay behind #if DEBUG until #1794's dev keys step.
    [Fact]
    public void TheHookLayerUsesTheKeyboardReadCaptureOnlyInADebugBuild()
    {
        var hookLayer = Scanned.Load(Rules.HookLayer);

        var uses = Rules.CallersOf(hookLayer, "Metaphor.Core.Input.KeyboardReadCapture").Count > 0;

        Assert.Equal(Rules.IsDebugBuild(hookLayer), uses);
    }
}
