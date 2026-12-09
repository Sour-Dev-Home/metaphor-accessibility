namespace Metaphor.Architecture.Tests;

/// <summary>Pipes open only in dev mode (rule 17, ADR 0034). The live inspector (#291), a way into the running game from
/// outside it, is in every build, and is the only type that uses named pipes; it makes its pipe only after
/// <c>InspectorSwitch</c>, which says no with dev mode off (InspectorSwitchTests), so a player's run never listens.</summary>
[Trait("Category", "Unit")]
public sealed class LiveInspectorRuleTests
{
    private const string Inspector = "Metaphor.Hooks.LiveInspector";

    private const string PipeServer =
        """
        public static class C
        {
            public static object M() => new System.IO.Pipes.NamedPipeServerStream("x");
        }
        """;

    [Fact]
    public void APipeOutsideTheInspectorIsAViolationInAReleaseBuild() =>
        Assert.Contains(
            Rules.NoPipesOutsideTheInspector(Plant.CompileRelease(Rules.HookLayer, PipeServer)),
            v => v.Contains("C uses System.IO.Pipes", StringComparison.Ordinal));

    [Fact]
    public void APipeOutsideTheInspectorIsAViolationInADebugBuild() =>
        Assert.NotEmpty(Rules.NoPipesOutsideTheInspector(Plant.Compile(Rules.HookLayer, PipeServer)));

    [Fact]
    public void APipeFieldOutsideTheInspectorIsAViolation() =>
        Assert.NotEmpty(Rules.NoPipesOutsideTheInspector(Plant.CompileRelease(Rules.HookLayer,
            "public sealed class C { public System.IO.Pipes.NamedPipeServerStream? Pipe; }")));

    [Fact]
    public void APipeAsAGenericArgumentOutsideTheInspectorIsAViolation() =>
        Assert.NotEmpty(Rules.NoPipesOutsideTheInspector(Plant.CompileRelease(Rules.HookLayer,
            """
            public static class C
            {
                public static object M() => System.Activator.CreateInstance<System.IO.Pipes.AnonymousPipeServerStream>();
                public static object N() => new System.Collections.Generic.List<System.IO.Pipes.PipeStream>();
            }
            """)));

    [Fact]
    public void WindowsOwnPipeFunctionOutsideTheInspectorIsAViolation() =>
        Assert.NotEmpty(Rules.NoPipesOutsideTheInspector(Plant.CompileRelease(Rules.HookLayer,
            """
            public static class C
            {
                [System.Runtime.InteropServices.DllImport("kernel32.dll", EntryPoint = "CreateNamedPipeW")]
                private static extern nint Make(string name, int a, int b, int c, int d, int e, int f, nint g);
            }
            """)));

    [Fact]
    public void APipeInTheInspectorPasses() =>
        Assert.Empty(Rules.NoPipesOutsideTheInspector(Plant.CompileRelease(Rules.HookLayer,
            """
            namespace Metaphor.Hooks
            {
                public sealed class LiveInspector
                {
                    public static object M() => new System.IO.Pipes.NamedPipeServerStream("x");
                }
            }
            """)));

    [Theory]
    [MemberData(nameof(Scanned.Names), MemberType = typeof(Scanned))]
    public void RealAssembliesUseNoPipesOutsideTheInspector(string name) =>
        Assert.Empty(Rules.NoPipesOutsideTheInspector(Scanned.Load(name)));

    // The pipe is made only by StartIfOptedIn, which the entry point calls, and which asks the switch first.
    [Fact]
    public void TheInspectorIsMadeOnlyAfterTheDevModeSwitch()
    {
        var hookLayer = Scanned.Load(Rules.HookLayer);

        Assert.Equal([$"{Inspector}::StartIfOptedIn"], Rules.CallersOf(hookLayer, Inspector, ".ctor"));
        Assert.Equal([$"{Inspector}::StartIfOptedIn"], Rules.CallersOf(hookLayer, Inspector, "CreatePipe"));
        // CreatePipe is the one place a pipe is made.
        Assert.Equal(
            [$"{Inspector}::CreatePipe"], Rules.CallersOf(hookLayer, "System.IO.Pipes.NamedPipeServerStreamAcl"));
        Assert.Empty(Rules.CallersOf(hookLayer, "System.IO.Pipes.NamedPipeServerStream", ".ctor"));
        Assert.Equal(["Metaphor.Hooks.ModEntryPoint::StartEx"], Rules.CallersOf(hookLayer, Inspector, "StartIfOptedIn"));
        Assert.Contains(
            $"{Inspector}::StartIfOptedIn",
            Rules.CallersOf(hookLayer, "Metaphor.Core.Inspector.InspectorSwitch", "Opens"));
    }
}
