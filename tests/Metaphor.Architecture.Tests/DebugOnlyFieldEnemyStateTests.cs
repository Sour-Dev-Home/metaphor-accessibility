namespace Metaphor.Architecture.Tests;

/// <summary>The field enemies' AI state and HP (#649) are logged in dev mode only (ADR 0034): in any build only the
/// capture probes and the field enemies' capture call <c>FieldEnemyState</c>, and each is made only in dev mode.</summary>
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
            Rules.NoDebugOnlyCallsOutsideDevMode(Plant.CompileRelease(Rules.HookLayer, Caller)),
            v => v.Contains("Metaphor.Core.FieldEnemyState::Describe", StringComparison.Ordinal));

    [Fact]
    public void ACallInADebugBuildIsAViolationToo() =>
        Assert.NotEmpty(Rules.NoDebugOnlyCallsOutsideDevMode(Plant.Compile(Rules.HookLayer, Caller)));

    [Theory]
    [MemberData(nameof(Scanned.Names), MemberType = typeof(Scanned))]
    public void RealAssembliesMakeNoDebugOnlyCallsOutsideDevMode(string name) =>
        Assert.Empty(Rules.NoDebugOnlyCallsOutsideDevMode(Scanned.Load(name)));

    // Only the capture probes and the field enemies' capture, each made in dev mode only (DevModeTypesTests), log it;
    // the field's unit reads go through that capture, which a player's run doesn't have.
    [Fact]
    public void OnlyTheCaptureProbesAndTheEnemyCaptureLogEnemyState()
    {
        var hookLayer = Scanned.Load(Rules.HookLayer);
        var callers = Rules.CallersOf(hookLayer, "Metaphor.Core.FieldEnemyState");

        Assert.Contains(
            callers, caller => caller.StartsWith("Metaphor.Hooks.CaptureProbes::", StringComparison.Ordinal));
        Assert.Contains(
            callers, caller => caller.StartsWith("Metaphor.Hooks.FieldEnemyCapture::", StringComparison.Ordinal));
        Assert.All(callers, caller => Assert.True(
            caller.StartsWith("Metaphor.Hooks.CaptureProbes::", StringComparison.Ordinal) ||
            caller.StartsWith("Metaphor.Hooks.FieldEnemyCapture::", StringComparison.Ordinal), caller));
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
}
