using Mono.Cecil;
using Mono.Cecil.Cil;

namespace Metaphor.Architecture.Tests;

/// <summary>#1798: every float array the Archetype Tree hook pins for the game's node position getter and cursor move
/// is at least 64 bytes (src/Metaphor.Hooks/ArchetypeTreeCallBuffers.cs), well past the 8 bytes each touches
/// (docs/findings/archetype-tree-cursor-jump-static.md), so a store wider than recorded can't reach the managed
/// heap.</summary>
[Trait("Category", "Unit")]
public sealed class ArchetypeTreeCallBufferRuleTests
{
    private const string Hook = "Metaphor.Hooks.ArchetypeTreeCursorHook";

    private const int MinFloats = 64 / sizeof(float);

    // Each float array the type and its nested types make, by its length when that is a constant; null when it isn't.
    private static IReadOnlyList<int?> FloatArrayLengths(TypeDefinition type) =>
        [.. new[] { type }.Concat(type.NestedTypes)
            .SelectMany(owner => owner.Methods.Where(method => method.HasBody))
            .SelectMany(method => method.Body.Instructions)
            .Where(instruction => instruction.OpCode.Code == Code.Newarr
                && instruction.Operand is TypeReference element && element.FullName == "System.Single")
            .Select(instruction => Constant(instruction.Previous))];

    private static int? Constant(Instruction? load) => load?.OpCode.Code switch
    {
        Code.Ldc_I4 => (int)load.Operand,
        Code.Ldc_I4_S => (sbyte)load.Operand,
        Code.Ldc_I4_0 => 0,
        Code.Ldc_I4_1 => 1,
        Code.Ldc_I4_2 => 2,
        Code.Ldc_I4_3 => 3,
        Code.Ldc_I4_4 => 4,
        Code.Ldc_I4_5 => 5,
        Code.Ldc_I4_6 => 6,
        Code.Ldc_I4_7 => 7,
        Code.Ldc_I4_8 => 8,
        _ => null,
    };

    private static bool AllCover(IReadOnlyList<int?> lengths) =>
        lengths.Count > 0 && lengths.All(length => length >= MinFloats);

    [Fact]
    public void AFourFloatArrayIsAViolation()
    {
        var assembly = Plant.Compile(Rules.HookLayer, """
            namespace Metaphor.Hooks
            {
                public sealed class ArchetypeTreeCursorHook
                {
                    public float[] Position() => new float[4];
                    public float[] Delta(float x, float y) => new[] { x, y, 0f, 0f };
                }
            }
            """);

        var lengths = FloatArrayLengths(assembly.MainModule.GetType(Hook));

        Assert.Equal(2, lengths.Count);
        Assert.False(AllCover(lengths));
    }

    [Fact]
    public void SixteenFloatArraysPass()
    {
        var assembly = Plant.Compile(Rules.HookLayer, """
            namespace Metaphor.Hooks
            {
                public sealed class ArchetypeTreeCursorHook
                {
                    private const int Floats = 16;
                    public float[] Position() => new float[Floats];
                }
            }
            """);

        Assert.True(AllCover(FloatArrayLengths(assembly.MainModule.GetType(Hook))));
    }

    [Fact]
    public void TheRealHookPinsOnly64ByteBuffers()
    {
        var lengths = FloatArrayLengths(Scanned.Load(Rules.HookLayer).MainModule.GetType(Hook));

        Assert.Equal(2, lengths.Count);
        Assert.True(AllCover(lengths), $"float array lengths: {string.Join(", ", lengths)}");
    }
}
