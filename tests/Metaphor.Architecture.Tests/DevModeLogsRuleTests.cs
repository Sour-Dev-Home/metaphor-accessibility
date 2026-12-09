using Mono.Cecil.Cil;

namespace Metaphor.Architecture.Tests;

/// <summary>No game text on disk for players (ADR 0034): the message log and the transcript are made, and the testing
/// file looked for, only through <c>DevModeLogs</c>, whose every way in is closed with dev mode off
/// (DevModeLogsTests). So no other code can open them, or read the testing file, in a player's run.</summary>
[Trait("Category", "Unit")]
public sealed class DevModeLogsRuleTests
{
    private const string Gate = "Metaphor.Core.DevModeLogs";

    [Theory]
    [InlineData("Metaphor.Core.MessageLog")]
    [InlineData("Metaphor.Core.Announcements.TranscriptAnnouncer")]
    // The recording (#1872, ADR 0035) holds game text too: only the gate makes a recorder that keeps anything.
    [InlineData("Metaphor.Core.Recording.RollingRecorder")]
    public void OnlyTheDevModeGateMakesAGameTextLog(string log)
    {
        foreach (var name in Scanned.AssemblyNames)
        {
            Assert.All(
                Rules.CallersOf(Scanned.Load(name), log, ".ctor"),
                caller => Assert.StartsWith(Gate + "::", caller, StringComparison.Ordinal));
        }
    }

    [Fact]
    public void TheHookLayerOpensTheGameTextLogsThroughTheGate()
    {
        var hookLayer = Scanned.Load(Rules.HookLayer);

        Assert.Contains("Metaphor.Hooks.ModEntryPoint::StartEx", Rules.CallersOf(hookLayer, Gate, "OpenMessageLog"));
        Assert.Contains("Metaphor.Hooks.ModEntryPoint::StartSpeech", Rules.CallersOf(hookLayer, Gate, "Transcript"));
        Assert.Contains("Metaphor.Hooks.ModEntryPoint::StartEx", Rules.CallersOf(hookLayer, Gate, "TestingOn"));
        Assert.Contains("Metaphor.Hooks.ModEntryPoint::StartEx", Rules.CallersOf(hookLayer, Gate, "UpdateOutcome"));
    }

    // The probes compiled into every build run only in dev mode: each asks the opt-in decision as development-only,
    // which dev mode off refuses whatever the opt-in file says (HookOptInTests).
    [Theory]
    [InlineData("Metaphor.Hooks.DialogueHoldProbe", "With")]
    [InlineData("Metaphor.Hooks.SynthesisHoldProbe", "With")]
    [InlineData("Metaphor.Hooks.PlaythroughProbeMemory", "OptedIn")]
    public void EachProbeOptsInAsDevelopmentOnly(string type, string method)
    {
        var hookLayer = Scanned.Load(Rules.HookLayer);
        var body = hookLayer.MainModule.GetType(type).Methods.Single(candidate => candidate.Name == method).Body
            .Instructions;

        Assert.Contains($"{type}::{method}", Rules.CallersOf(hookLayer, "Metaphor.Core.HookOptIn", "Decide"));
        // HookOptIn.Decide(devOnly: true, <opt-in file>, devMode, ...): the flag is pushed just before the file's name.
        Assert.Contains(body, instruction => instruction.OpCode == OpCodes.Ldc_I4_1 &&
            instruction.Next is { OpCode.Code: Code.Ldstr, Operand: string name } &&
            name.StartsWith("opt-in-", StringComparison.Ordinal));
    }

    [Fact]
    public void OnlyTheDevModeGateNamesTheTestingFile()
    {
        foreach (var name in Scanned.AssemblyNames)
        {
            var naming = Scanned.Load(name).MainModule.Types
                .SelectMany(type => (IEnumerable<Mono.Cecil.TypeDefinition>)[type, .. type.NestedTypes])
                .SelectMany(type => type.Methods.Where(method => method.HasBody).Select(method => (type, method)))
                .Where(pair => pair.method.Body.Instructions.Any(instruction =>
                    instruction.OpCode == OpCodes.Ldstr && instruction.Operand is "opt-in-testing.txt"))
                .Select(pair => pair.type.FullName);

            Assert.All(naming, type => Assert.StartsWith(Gate, type, StringComparison.Ordinal));
        }
    }
}
