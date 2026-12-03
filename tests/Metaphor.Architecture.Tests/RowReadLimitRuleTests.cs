using Mono.Cecil;
using Mono.Cecil.Cil;

namespace Metaphor.Architecture.Tests;

/// <summary>#1399: the hook layer asks Core for a row's offset only inside RowReadLimits, which keeps every row read
/// within the hook's own limits; so no hook reads a row at an offset Core returned without that check, and the cursor
/// hook's row reads go through it.</summary>
[Trait("Category", "Unit")]
public sealed class RowReadLimitRuleTests
{
    private const string Limits = "Metaphor.Hooks.RowReadLimits";

    // Core's members that return a row's offset; the hook may pass them on (ldftn) but only RowReadLimits calls them.
    private static readonly HashSet<string> RowOffsets =
    [
        "Metaphor.Core.Menus.RowIntRead::get_Offset",
        "Metaphor.Core.Menus.ShopRows::RecordOffset",
    ];

    // Stand-ins under the real names, so the snippet needs no reference to the mod's assemblies.
    private const string Contracts = """
        namespace Metaphor.Core.Menus
        {
            public sealed record RowIntRead(int CountOffset, System.Func<int, int?, int?> Offset);
            public static class ShopRows { public static int? RecordOffset(int row, int? count) => 0; }
        }
        """;

    private static IReadOnlyList<string> RowOffsetsGoThroughTheLimits(AssemblyDefinition assembly)
    {
        if (assembly.Name.Name != Rules.HookLayer)
        {
            return [];
        }
        return [.. assembly.Modules.SelectMany(module => module.GetTypes())
            // The planted snippets' Core stand-ins aren't the hook layer's own code.
            .Where(type => !type.FullName.StartsWith(Limits, StringComparison.Ordinal)
                && !type.FullName.StartsWith("Metaphor.Core.", StringComparison.Ordinal))
            .SelectMany(type => type.Methods.Where(method => method.HasBody))
            .Where(method => method.Body.Instructions.Any(instruction =>
                instruction.OpCode.Code is Code.Call or Code.Callvirt
                && instruction.Operand is MethodReference called
                && RowOffsets.Contains($"{called.DeclaringType.FullName}::{called.Name}")))
            .Select(method => $"{method.FullName} asks Core for a row offset outside RowReadLimits (#1399)")];
    }

    [Fact]
    public void AHookAskingCoreForARowOffsetIsAViolation()
    {
        var assembly = Plant.Compile(Rules.HookLayer, Contracts + """
            namespace Metaphor.Hooks
            {
                public sealed class Reader
                {
                    public int? Row(Metaphor.Core.Menus.RowIntRead read) => read.Offset(0, 1);
                    public int? Shop() => Metaphor.Core.Menus.ShopRows.RecordOffset(0, 1);
                }
            }
            """);

        Assert.Equal(2, RowOffsetsGoThroughTheLimits(assembly).Count);
    }

    [Fact]
    public void PassingTheOffsetOnToTheLimitsPasses()
    {
        var assembly = Plant.Compile(Rules.HookLayer, Contracts + """
            namespace Metaphor.Hooks
            {
                public static class RowReadLimits
                {
                    public static int? Offset(System.Func<int, int?, int?> offsetOf) => offsetOf(0, 1);
                    public static int? Read(Metaphor.Core.Menus.RowIntRead read) => read.Offset(0, 1);
                }

                public sealed class Reader
                {
                    public int? Shop() => RowReadLimits.Offset(Metaphor.Core.Menus.ShopRows.RecordOffset);
                }
            }
            """);

        Assert.Empty(RowOffsetsGoThroughTheLimits(assembly));
    }

    [Fact]
    public void TheRealHookLayerAsksForRowOffsetsOnlyThroughTheLimits() =>
        Assert.Empty(RowOffsetsGoThroughTheLimits(Scanned.Load(Rules.HookLayer)));

    [Fact]
    public void TheRealCursorHookReadsItsRowsThroughTheLimits()
    {
        var hook = Scanned.Load(Rules.HookLayer).MainModule.GetType("Metaphor.Hooks.MenuCursorHook");
        var called = hook.Methods.Where(method => method.HasBody)
            .SelectMany(method => method.Body.Instructions)
            .Select(instruction => instruction.Operand).OfType<MethodReference>()
            .Where(method => method.DeclaringType.FullName == Limits)
            .Select(method => method.Name).ToHashSet();

        Assert.Contains("Read", called);
        Assert.Contains("Offset", called);
    }
}
