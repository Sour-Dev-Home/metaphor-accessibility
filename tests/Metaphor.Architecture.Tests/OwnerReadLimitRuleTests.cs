using Mono.Cecil;
using Mono.Cecil.Cil;

namespace Metaphor.Architecture.Tests;

/// <summary>#1397: the cursor hook reads its screen owner's fields at offsets Core names (modes, owner states, the
/// fixed-shape reads, Key Configuration's cells), so it reads an owner only through its two owner readers, each of
/// which asks <c>RowReadLimits.Outside</c> first, and reads no other memory itself: the manager's own fields, at the
/// hook's own offsets, are <c>CursorManagerFields</c>', which never looks up an owner. The capture probes read the
/// Key Configuration choice at Core's offsets the same way, through their own two checked readers.</summary>
[Trait("Category", "Unit")]
public sealed class OwnerReadLimitRuleTests
{
    private const string Hook = "Metaphor.Hooks.MenuCursorHook";
    private const string Probes = "Metaphor.Hooks.CaptureProbes";
    private const string Reader = "Metaphor.Hooks.ModuleMemoryReader";
    private const string Limits = "Metaphor.Hooks.RowReadLimits";

    // The type that reads the cursor manager's own fields at the hook's own constants; the hook itself reads no memory
    // but through its owner readers, Observe included (#1397).
    private const string ManagerFields = "Metaphor.Hooks.CursorManagerFields";

    // The owner readers, which read only after RowReadLimits.Outside passes the offset and length.
    private static readonly HashSet<string> OwnerReaders = ["ReadOwnerInt", "ReadOwnerBytes"];

    // The capture probes' Key Configuration read, and its checked readers.
    private const string KeyConfigWait = "KeyConfigWait";
    private static readonly HashSet<string> ChoiceReaders = ["ReadChoiceInt", "ReadChoiceBytes"];

    private static bool AsksTheLimits(IEnumerable<MethodReference> calls) =>
        calls.Any(called => called.DeclaringType.FullName == Limits && called.Name == "Outside");

    private static List<string> ProbesReadTheChoiceThroughTheLimits(AssemblyDefinition assembly)
    {
        if (assembly.Name.Name != Rules.HookLayer || assembly.MainModule.GetType(Probes) is not { } probes)
        {
            return [];
        }
        var found = new List<string>();
        foreach (var method in probes.Methods.Concat(probes.NestedTypes.SelectMany(type => type.Methods))
                     .Where(method => method.HasBody))
        {
            var calls = Calls(method).ToList();
            // The method itself, and its lambdas (compiled as <KeyConfigWait>b__…).
            var inWait = method.Name == KeyConfigWait || method.Name.StartsWith($"<{KeyConfigWait}>", StringComparison.Ordinal);
            if (inWait && calls.Any(called => called.DeclaringType.FullName == Reader))
            {
                found.Add($"{method.FullName} reads the Key Configuration choice outside its checked readers (#1397)");
            }
            if (ChoiceReaders.Contains(method.Name) && !AsksTheLimits(calls))
            {
                found.Add($"{method.FullName} reads the choice without RowReadLimits.Outside (#1397)");
            }
        }
        return found;
    }

    private static IEnumerable<MethodReference> Calls(MethodDefinition method) =>
        method.Body.Instructions
            .Where(instruction => instruction.OpCode.Code is Code.Call or Code.Callvirt)
            .Select(instruction => instruction.Operand).OfType<MethodReference>();

    private static List<string> OwnerReadsGoThroughTheLimits(AssemblyDefinition assembly)
    {
        if (assembly.Name.Name != Rules.HookLayer || assembly.MainModule.GetType(Hook) is not { } hook)
        {
            return [];
        }
        var found = new List<string>();
        // The hook's own methods and its lambdas' (compiler-made nested types).
        foreach (var method in hook.Methods.Concat(hook.NestedTypes.SelectMany(type => type.Methods))
                     .Where(method => method.HasBody))
        {
            var calls = Calls(method).ToList();
            if (calls.Any(called => called.DeclaringType.FullName == Reader) && !OwnerReaders.Contains(method.Name))
            {
                found.Add($"{method.FullName} reads memory outside the owner readers (#1397)");
            }
            if (OwnerReaders.Contains(method.Name) && !AsksTheLimits(calls))
            {
                found.Add($"{method.FullName} reads an owner without RowReadLimits.Outside (#1397)");
            }
        }
        if (assembly.MainModule.GetType(ManagerFields) is { } fields)
        {
            found.AddRange(fields.Methods.Concat(fields.NestedTypes.SelectMany(type => type.Methods))
                .Where(method => method.HasBody && Calls(method).Any(called => called.Name == "OwnerOf"))
                .Select(method => $"{method.FullName} reads the manager's fields and looks up an owner (#1397)"));
        }
        return found;
    }

    // Stand-ins under the real names, so a snippet needs no reference to the mod's assemblies.
    private const string Contracts = """
        namespace Metaphor.Hooks
        {
            internal static class ModuleMemoryReader
            {
                public static int? ReadInt32(nint address) => 0;
            }

            internal static class RowReadLimits
            {
                public static string? Outside(long offset, int length) => null;
            }
        }
        """;

    [Fact]
    public void ACursorHookReadingAnOwnerDirectlyIsAViolation()
    {
        var assembly = Plant.Compile(Rules.HookLayer, Contracts + """
            namespace Metaphor.Hooks
            {
                internal sealed class MenuCursorHook
                {
                    private int? ReadCalendarMonth(long owner) => ModuleMemoryReader.ReadInt32((nint)(owner + 0x980));
                    private System.Func<long, int?> Mode() => owner => ModuleMemoryReader.ReadInt32((nint)(owner + 0x4a8));
                }
            }
            """);

        Assert.Equal(2, OwnerReadsGoThroughTheLimits(assembly).Count);
    }

    [Fact]
    public void AnOwnerReaderThatSkipsTheLimitsIsAViolation()
    {
        var assembly = Plant.Compile(Rules.HookLayer, Contracts + """
            namespace Metaphor.Hooks
            {
                internal sealed class MenuCursorHook
                {
                    private int? ReadOwnerInt(long owner, long offset) => ModuleMemoryReader.ReadInt32((nint)(owner + offset));
                }
            }
            """);

        Assert.Single(OwnerReadsGoThroughTheLimits(assembly));
    }

    [Fact]
    public void ReadingTheOwnerThroughTheCheckedReaderPasses()
    {
        var assembly = Plant.Compile(Rules.HookLayer, Contracts + """
            namespace Metaphor.Hooks
            {
                internal static class CursorManagerFields
                {
                    public static int? Read(nint manager) => ModuleMemoryReader.ReadInt32(manager + 0x60);
                }

                internal sealed class MenuCursorHook
                {
                    public void Observe(nint manager) => CursorManagerFields.Read(manager);
                    private int? ReadOwnerInt(long owner, long offset) =>
                        RowReadLimits.Outside(offset, 4) is null ? ModuleMemoryReader.ReadInt32((nint)(owner + offset)) : null;
                    private int? ReadCalendarMonth(long owner) => ReadOwnerInt(owner, 0x980);
                    private System.Func<long, int?> Mode() => owner => ReadOwnerInt(owner, 0x4a8);
                }
            }
            """);

        Assert.Empty(OwnerReadsGoThroughTheLimits(assembly));
    }

    [Fact]
    public void ObserveReadingMemoryDirectlyIsAViolation()
    {
        var assembly = Plant.Compile(Rules.HookLayer, Contracts + """
            namespace Metaphor.Hooks
            {
                internal sealed class MenuCursorHook
                {
                    public void Observe(nint manager, long owner) => ModuleMemoryReader.ReadInt32((nint)(owner + 0x980));
                }
            }
            """);

        Assert.Single(OwnerReadsGoThroughTheLimits(assembly));
    }

    [Fact]
    public void TheManagerFieldsLookingUpAnOwnerIsAViolation()
    {
        var assembly = Plant.Compile(Rules.HookLayer, Contracts + """
            namespace Metaphor.Hooks
            {
                internal sealed class Owners
                {
                    public long? OwnerOf(nint manager) => 0;
                }

                internal sealed class MenuCursorHook
                {
                }

                internal static class CursorManagerFields
                {
                    public static int? Read(nint manager, Owners owners) =>
                        owners.OwnerOf(manager) is { } owner ? ModuleMemoryReader.ReadInt32((nint)(owner + 0x980)) : null;
                }
            }
            """);

        Assert.Single(OwnerReadsGoThroughTheLimits(assembly));
    }

    [Fact]
    public void TheProbesReadingTheChoiceDirectlyOrUncheckedAreViolations()
    {
        var assembly = Plant.Compile(Rules.HookLayer, Contracts + """
            namespace Metaphor.Hooks
            {
                internal sealed class CaptureProbes
                {
                    private int? KeyConfigWait(nint choice)
                    {
                        System.Func<int?> later = () => ModuleMemoryReader.ReadInt32(choice + 0x918);
                        return ModuleMemoryReader.ReadInt32(choice + 0x860) ?? later();
                    }
                    private static int? ReadChoiceInt(nint choice, int offset) => ModuleMemoryReader.ReadInt32(choice + offset);
                }
            }
            """);

        Assert.Equal(3, ProbesReadTheChoiceThroughTheLimits(assembly).Count);
    }

    [Fact]
    public void TheProbesReadingTheChoiceThroughTheCheckedReaderPass()
    {
        var assembly = Plant.Compile(Rules.HookLayer, Contracts + """
            namespace Metaphor.Hooks
            {
                internal sealed class CaptureProbes
                {
                    private int? KeyConfigWait(nint choice) => ReadChoiceInt(choice, 0x860);
                    private static int? ReadChoiceInt(nint choice, int offset) =>
                        RowReadLimits.Outside(offset, 4) is null ? ModuleMemoryReader.ReadInt32(choice + offset) : null;
                    private int? Voice(nint module) => ModuleMemoryReader.ReadInt32(module + 0x27b5930);
                }
            }
            """);

        Assert.Empty(ProbesReadTheChoiceThroughTheLimits(assembly));
    }

    [Fact]
    public void TheRealProbesReadTheChoiceOnlyThroughTheLimits()
    {
        var hookLayer = Scanned.Load(Rules.HookLayer);
        Assert.Empty(ProbesReadTheChoiceThroughTheLimits(hookLayer));
        var methods = hookLayer.MainModule.GetType(Probes).Methods.Select(method => method.Name).ToHashSet();
        Assert.Contains(KeyConfigWait, methods);
        Assert.Subset(methods, ChoiceReaders);
    }

    [Fact]
    public void TheRealCursorHookReadsItsOwnersOnlyThroughTheLimits() =>
        Assert.Empty(OwnerReadsGoThroughTheLimits(Scanned.Load(Rules.HookLayer)));

    [Fact]
    public void TheRealCursorHookHasBothOwnerReaders()
    {
        var hook = Scanned.Load(Rules.HookLayer).MainModule.GetType(Hook);
        Assert.Subset(hook.Methods.Select(method => method.Name).ToHashSet(), OwnerReaders);
    }

    [Fact]
    public void TheRealManagerFieldsAreWhereTheRuleLooks()
    {
        var fields = Scanned.Load(Rules.HookLayer).MainModule.GetType(ManagerFields);
        Assert.Subset(fields.Methods.Select(method => method.Name).ToHashSet(), new HashSet<string> { "Read", "ReadGrid" });
    }
}
