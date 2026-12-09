using System.Buffers.Binary;
using System.Text;

namespace Metaphor.Features.Field;

/// <summary>One Squirrel instruction: the 32-bit argument, then the opcode and three byte arguments (8 bytes), as
/// Squirrel 3's <c>SQInstruction</c> lays them out (docs/raw-sources/squirrel-3-opcodes-2026-12-05.md).</summary>
public readonly record struct SquirrelInstruction(int Arg1, byte Op, byte Arg0, byte Arg2, byte Arg3);

/// <summary>One compiled function: its name (null when unnamed), its constants (a string, a long, or null for any
/// other kind), its instructions, and its parameter count with <c>this</c> (Squirrel's <c>nparameters</c>: register 0
/// is <c>this</c>, registers 1 on hold the parameters). Nested functions come after their parent in
/// <see cref="SquirrelScript.Read"/>'s list.</summary>
public sealed record SquirrelFunction(string? Name, IReadOnlyList<object?> Constants,
    IReadOnlyList<SquirrelInstruction> Code, int Parameters = 0);

/// <summary>Reads a compiled Squirrel 3 script (<c>.cnut</c>) into its functions, in the layout
/// docs/findings/field-script-hit-exits-name-their-destination-static.md describes, on game build 548ddc95… (Steam
/// build 18330018). Only reads the bytes; nothing runs.</summary>
public static class SquirrelScript
{
    /// <summary>How deep functions may nest before the bytes count as unreadable.</summary>
    public const int MaxDepth = 32;

    private const uint StringType = 0x08000010;
    private const uint IntegerType = 0x05000002;
    private const uint FloatType = 0x05000004;
    private const uint NullType = 0x01000001;
    private const uint BoolType = 0x01000008;
    private const int HeaderSize = 18;
    private const int LineSize = 16;
    private const int InstructionSize = 8;
    private const int TailSize = 17;

    private static ReadOnlySpan<byte> Part => "TRAP"u8;
    private static ReadOnlySpan<byte> End => "LIAT"u8;
    private static ReadOnlySpan<byte> Magic => [0xfa, 0xfa, (byte)'R', (byte)'I', (byte)'Q', (byte)'S'];

    /// <summary>Every function, depth first, or null when <paramref name="bytes"/> aren't a whole script of this
    /// layout.</summary>
    public static IReadOnlyList<SquirrelFunction>? Read(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < HeaderSize || !bytes[..Magic.Length].SequenceEqual(Magic) ||
            BinaryPrimitives.ReadInt32LittleEndian(bytes[6..]) != 1 || BinaryPrimitives.ReadInt32LittleEndian(bytes[10..]) != 8)
        {
            return null;
        }
        var reader = new Reader(bytes) { At = HeaderSize };
        var functions = new List<SquirrelFunction>();
        try
        {
            Function(ref reader, functions, 0);
            reader.Expect(End);
        }
        catch (InvalidDataException)
        {
            return null;
        }
        return functions;
    }

    private static void Function(ref Reader reader, List<SquirrelFunction> functions, int depth)
    {
        if (depth > MaxDepth)
        {
            throw new InvalidDataException();
        }
        reader.Expect(Part);
        reader.Constant();
        var name = reader.Constant() as string;
        reader.Expect(Part);
        var counts = new long[8];
        for (var i = 0; i < counts.Length; i++)
        {
            counts[i] = reader.Count();
        }
        reader.Expect(Part);
        // Each constant takes at least its 4-byte type, so a bad count can't make a huge array.
        var constants = new object?[reader.Within(counts[0], 4)];
        for (var i = 0; i < constants.Length; i++)
        {
            constants[i] = reader.Constant();
        }
        reader.Expect(Part);
        for (var i = 0; i < counts[1]; i++)
        {
            reader.Constant();
        }
        reader.Expect(Part);
        for (var i = 0; i < counts[2]; i++)
        {
            reader.Skip(8);
            reader.Constant();
            reader.Constant();
        }
        reader.Expect(Part);
        for (var i = 0; i < counts[3]; i++)
        {
            reader.Constant();
            reader.Skip(24);
        }
        reader.Expect(Part);
        reader.Skip(counts[4], LineSize);
        reader.Expect(Part);
        reader.Skip(counts[5], 8);
        reader.Expect(Part);
        var bytes = reader.Take(counts[6], InstructionSize);
        var code = new SquirrelInstruction[bytes.Length / InstructionSize];
        for (var i = 0; i < code.Length; i++)
        {
            var at = bytes[(i * InstructionSize)..];
            code[i] = new(BinaryPrimitives.ReadInt32LittleEndian(at), at[4], at[5], at[6], at[7]);
        }
        functions.Add(new(name, constants, code, (int)Math.Min(counts[1], int.MaxValue)));
        reader.Expect(Part);
        for (var i = 0; i < counts[7]; i++)
        {
            Function(ref reader, functions, depth + 1);
        }
        reader.Skip(TailSize);
    }

    private ref struct Reader(ReadOnlySpan<byte> bytes)
    {
        private readonly ReadOnlySpan<byte> bytes = bytes;

        public int At { get; set; }

        public void Expect(ReadOnlySpan<byte> tag)
        {
            if (!Take(tag.Length).SequenceEqual(tag))
            {
                throw new InvalidDataException();
            }
        }

        // A count, checked against what is left so no loop runs past the file.
        public long Count()
        {
            var count = BinaryPrimitives.ReadInt64LittleEndian(Take(8));
            return count < 0 || count > bytes.Length - At ? throw new InvalidDataException() : count;
        }

        public object? Constant()
        {
            var type = BinaryPrimitives.ReadUInt32LittleEndian(Take(4));
            switch (type)
            {
                case StringType:
                    return Encoding.Latin1.GetString(Take(Count(), 1));
                case IntegerType:
                case BoolType:
                    return BinaryPrimitives.ReadInt64LittleEndian(Take(8));
                case FloatType:
                    Skip(4);
                    return null;
                case NullType:
                    return null;
                default:
                    throw new InvalidDataException();
            }
        }

        public readonly long Within(long count, int size) =>
            count < 0 || count > (bytes.Length - At) / size ? throw new InvalidDataException() : count;

        public void Skip(long count, int size = 1) => Take(count, size);

        public ReadOnlySpan<byte> Take(long count, int size)
        {
            if (count < 0 || count > (bytes.Length - At) / size)
            {
                throw new InvalidDataException();
            }
            return Take((int)count * size);
        }

        private ReadOnlySpan<byte> Take(int length)
        {
            if (length < 0 || length > bytes.Length - At)
            {
                throw new InvalidDataException();
            }
            var taken = bytes.Slice(At, length);
            At += length;
            return taken;
        }
    }
}
