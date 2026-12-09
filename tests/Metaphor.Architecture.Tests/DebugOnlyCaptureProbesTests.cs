namespace Metaphor.Architecture.Tests;

/// <summary>The capture probes are reached only in dev mode (ADR 0034): every build has their poll
/// (<c>CaptureProbes</c>) and the hooks' captures, the only hook-layer code that writes a <c>CaptureLines</c> line or
/// uses the session probes' reads, and each is made only when dev mode is on (DevModeTypesTests).</summary>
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
    public void ACaptureLineOutsideTheDevModeTypesIsAViolation() =>
        Assert.Contains(
            Rules.NoDebugOnlyCallsOutsideDevMode(Plant.CompileRelease(Rules.HookLayer, Lines +
                "public static class C { public static string M() => Metaphor.Core.CaptureLines.Locks(\"x\"); }")),
            v => v.Contains("Metaphor.Core.CaptureLines::Locks", StringComparison.Ordinal));

    // One build (ADR 0034): a Debug build is held to the same rule.
    [Fact]
    public void ACaptureLineOutsideTheDevModeTypesIsAViolationInADebugBuildToo() =>
        Assert.NotEmpty(Rules.NoDebugOnlyCallsOutsideDevMode(Plant.Compile(Rules.HookLayer, Lines +
            "public static class C { public static string M() => Metaphor.Core.CaptureLines.Locks(\"x\"); }")));

    [Fact]
    public void ACaptureLineInTheProbesPasses() =>
        Assert.Empty(Rules.NoDebugOnlyCallsOutsideDevMode(Plant.CompileRelease(Rules.HookLayer, Lines +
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

    // The session probes' reads (#1061), the game data block's diff and the R3 rank's capture: only the probes use them.
    // The capture lines and the battle item reads are the hooks' captures' too; every user is a dev-mode type.
    [Theory]
    [InlineData("Metaphor.Core.ArchetypeCapture", false)]
    [InlineData("Metaphor.Core.DataBlockChanges", false)]
    [InlineData("Metaphor.Core.CaptureReads", true)]
    [InlineData("Metaphor.Core.CaptureLines", true)]
    public void OnlyDevModeTypesUseTheSessionProbeReads(string type, bool alsoTheHooksCaptures)
    {
        var hookLayer = Scanned.Load(Rules.HookLayer);

        var callers = Rules.CallersOf(hookLayer, type);

        Assert.NotEmpty(callers);
        Assert.All(callers, caller => Assert.Contains(
            caller[..caller.IndexOf("::", StringComparison.Ordinal)],
            alsoTheHooksCaptures ? Rules.DevModeTypes : [CaptureProbes]));
    }

    // The name entry keyboard reads (#1106): only the keyboard read's capture, made in dev mode only, uses them.
    [Fact]
    public void OnlyTheKeyboardCaptureUsesTheKeyboardReadCapture()
    {
        var hookLayer = Scanned.Load(Rules.HookLayer);

        Assert.All(
            Rules.CallersOf(hookLayer, "Metaphor.Core.Input.KeyboardReadCapture"),
            caller => Assert.StartsWith("Metaphor.Hooks.KeyboardCapture::", caller, StringComparison.Ordinal));
        Assert.NotEmpty(Rules.CallersOf(hookLayer, "Metaphor.Core.Input.KeyboardReadCapture"));
    }
}
