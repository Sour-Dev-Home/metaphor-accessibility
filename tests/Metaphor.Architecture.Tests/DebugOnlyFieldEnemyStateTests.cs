namespace Metaphor.Architecture.Tests;

/// <summary>The field enemies' AI state and HP (#649) are logged in Debug builds only: no Release assembly calls
/// <c>FieldEnemyState</c>, and the hook layer calls it exactly when it is a Debug build. CI and the package are Release
/// builds, where these assert its absence.</summary>
[Trait("Category", "Unit")]
public sealed class DebugOnlyFieldEnemyStateTests
{
    private const string Caller =
        """
        namespace Metaphor.Core
        {
            public static class FieldEnemyState { public static string Describe(long enemy) => "x"; }
        }
        public static class C
        {
            public static string M() => Metaphor.Core.FieldEnemyState.Describe(1);
        }
        """;

    [Fact]
    public void ACallInAReleaseBuildIsAViolation() =>
        Assert.Contains(
            Rules.NoDebugOnlyCallsInRelease(Plant.CompileRelease(Rules.HookLayer, Caller)),
            v => v.Contains("Metaphor.Core.FieldEnemyState::Describe", StringComparison.Ordinal));

    [Fact]
    public void ACallInADebugBuildPasses() =>
        Assert.Empty(Rules.NoDebugOnlyCallsInRelease(Plant.Compile(Rules.HookLayer, Caller)));

    [Theory]
    [MemberData(nameof(Scanned.Names), MemberType = typeof(Scanned))]
    public void RealAssembliesMakeNoDebugOnlyCallsInRelease(string name) =>
        Assert.Empty(Rules.NoDebugOnlyCallsInRelease(Scanned.Load(name)));

    [Fact]
    public void TheHookLayerLogsEnemyStateOnlyInADebugBuild()
    {
        var hookLayer = Scanned.Load(Rules.HookLayer);

        Assert.Equal(Rules.IsDebugBuild(hookLayer), CallsFieldEnemyState(hookLayer));
    }

    // The strike callouts (#696) passed by ear, so the field enemy's HP is read in every build, Release included.
    [Fact]
    public void TheHookLayerReadsFieldEnemyHpInEveryBuild()
    {
        var memory = Scanned.Load(Rules.HookLayer).MainModule.GetType("Metaphor.Hooks.FieldMemory");

        var readsHp = memory.Methods.Where(method => method.HasBody).SelectMany(method => method.Body.Instructions)
            .Any(i => i.Operand is Mono.Cecil.MethodReference { Name: "EnemyHp" } called &&
                called.DeclaringType.FullName == memory.FullName);

        Assert.True(readsHp);
    }

    // The awareness cue and the enemy pulse passed by ear (#1704), so the AI state and sight are read in every build.
    [Fact]
    public void TheHookLayerReadsFieldEnemyAiAndSightInEveryBuild()
    {
        var called = Scanned.Load(Rules.HookLayer).MainModule.GetMemberReferences()
            .OfType<Mono.Cecil.MethodReference>()
            .Where(method => method.DeclaringType.FullName == "Metaphor.Core.FieldEnemyReads")
            .Select(method => method.Name)
            .ToHashSet(StringComparer.Ordinal);

        Assert.Contains("Ai", called);
        Assert.Contains("Sight", called);
    }

    private static bool CallsFieldEnemyState(Mono.Cecil.AssemblyDefinition assembly) =>
        assembly.MainModule.GetMemberReferences()
            .OfType<Mono.Cecil.MethodReference>()
            .Any(called => called.DeclaringType.FullName == "Metaphor.Core.FieldEnemyState");
}
