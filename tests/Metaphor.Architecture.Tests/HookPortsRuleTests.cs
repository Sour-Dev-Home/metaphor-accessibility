using Mono.Cecil;

namespace Metaphor.Architecture.Tests;

/// <summary>The hook layer calls into the modules only through <c>ModPorts</c> (#1872, ADR 0035), which dev mode's
/// recorder decorates, so a call straight into a module can't skip the recording: a port the hooks take from the feature
/// context directly fails here, unless it is one listed below, whose calls are recorded another way.</summary>
[Trait("Category", "Unit")]
public sealed class HookPortsRuleTests
{
    private const string Context = "Metaphor.Core.Features.FeatureContext";

    // What the hooks may still take from the context, and why each call is recorded or isn't a call into the mod.
    private static readonly HashSet<string> Allowed = new(StringComparer.Ordinal)
    {
        // The input frame's: each pad and key read is recorded as input before any of these hears it.
        "Metaphor.Core.Input.IInputBlock",
        "Metaphor.Core.Input.IPadWatcher",
        "Metaphor.Core.Input.NameEntryEnter",
        "Metaphor.Features.Menus.NameEntrySpeech",
        // An output channel the hooks attach once; what it posts is the typed name, never recorded, and a replay
        // stops on a post.
        "Metaphor.Core.Input.NameEntryCharacters",
        // Tables loaded from the game's archive at start, which a replay opens itself.
        "Metaphor.Features.Field.FieldTablesSource",
    };

    // The context's own hubs, which the ports hand on decorated.
    private static readonly string[] Hubs =
        ["get_Layouts", "get_MoviePause", "get_MoviePauseCalls", "get_GameCues", "get_ItemGetWindows", "get_FieldRewardGrants"];

    [Fact]
    public void TheHookLayerTakesNoPortFromTheContextButThroughModPorts()
    {
        var found = Calls(Scanned.Load(Rules.HookLayer))
            .Where(called => called.DeclaringType.FullName == Context && called.Name == "Find")
            .Select(called => ((GenericInstanceMethod)called).GenericArguments[0].FullName)
            .ToHashSet(StringComparer.Ordinal);

        Assert.NotEmpty(found);
        Assert.All(found, port => Assert.True(Allowed.Contains(port), $"the hooks take {port} past ModPorts"));
    }

    [Fact]
    public void TheHookLayerReachesNoHubOfTheContext()
    {
        var reached = Calls(Scanned.Load(Rules.HookLayer))
            .Where(called => called.DeclaringType.FullName == Context && Hubs.Contains(called.Name))
            .Select(called => called.Name);

        Assert.Empty(reached);
    }

    private static IEnumerable<MethodReference> Calls(AssemblyDefinition assembly) =>
        assembly.MainModule.Types.SelectMany(Nested).SelectMany(type => type.Methods)
            .Where(method => method.HasBody)
            .SelectMany(method => method.Body.Instructions.Select(instruction => instruction.Operand))
            .OfType<MethodReference>();

    private static IEnumerable<TypeDefinition> Nested(TypeDefinition type) =>
        type.NestedTypes.SelectMany(Nested).Prepend(type);
}
