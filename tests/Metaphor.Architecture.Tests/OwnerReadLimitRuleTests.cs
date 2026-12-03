using Mono.Cecil;
using Mono.Cecil.Cil;

namespace Metaphor.Architecture.Tests;

/// <summary>#1397: the cursor hook reads its screen owner's fields at offsets Core names (modes, owner states, the
/// fixed-shape reads, Key Configuration's cells), so it reads an owner only through its two owner readers, each of
/// which asks <c>RowReadLimits.Outside</c> first; it reads memory directly only at the manager's own fields, at the
/// hook's own offsets.</summary>
[Trait("Category", "Unit")]
public sealed class OwnerReadLimitRuleTests
{
    private const string Hook = "Metaphor.Hooks.MenuCursorHook";
    private const string Reader = "Metaphor.Hooks.ModuleMemoryReader";
    private const string Limits = "Metaphor.Hooks.RowReadLimits";

    // The methods that read the cursor manager's own fields at the hook's own constants.
    private static readonly HashSet<string> ManagerReads = ["Observe", "ReadGrid"];

    // The owner readers, which read only after RowReadLimits.Outside passes the offset and length.
    private static readonly HashSet<string> OwnerReaders = ["ReadOwnerInt", "ReadOwnerBytes"];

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
            if (calls.Any(called => called.DeclaringType.FullName == Reader)
                && !ManagerReads.Contains(method.Name) && !OwnerReaders.Contains(method.Name))
            {
                found.Add($"{method.FullName} reads memory outside the owner readers (#1397)");
            }
            if (OwnerReaders.Contains(method.Name)
                && !calls.Any(called => called.DeclaringType.FullName == Limits && called.Name == "Outside"))
            {
                found.Add($"{method.FullName} reads an owner without RowReadLimits.Outside (#1397)");
            }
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
                internal sealed class MenuCursorHook
                {
                    public void Observe(nint manager) => ModuleMemoryReader.ReadInt32(manager + 0x60);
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
    public void TheRealCursorHookReadsItsOwnersOnlyThroughTheLimits() =>
        Assert.Empty(OwnerReadsGoThroughTheLimits(Scanned.Load(Rules.HookLayer)));

    [Fact]
    public void TheRealCursorHookHasBothOwnerReaders()
    {
        var hook = Scanned.Load(Rules.HookLayer).MainModule.GetType(Hook);
        Assert.Subset(hook.Methods.Select(method => method.Name).ToHashSet(), OwnerReaders);
    }
}
