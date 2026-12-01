using System.Buffers.Binary;
using System.Text;

namespace Metaphor.Features.Field;

/// <summary>A script call that loads a map (#1215): the map id and the arrival position id in it.</summary>
/// <param name="Map">The map id, as <c>fldDatabase+0x48</c> holds it.</param>
/// <param name="Position">The arrival point's index in the map's <c>layout/pos</c> file.</param>
public readonly record struct MapCall(int Map, int Position);

/// <summary>Reads a field's compiled collision script (<c>script/collision/f_&lt;a&gt;_&lt;b&gt;.cnut</c>, Squirrel 3
/// bytecode) for the functions that load a map with two constants: <c>Func_CallField_MapID(map, position)</c> or
/// <c>SeqCallField_MapID</c>, as a field's exit volume runs. On game build 548ddc95… (Steam build 18330018)
/// (docs/findings/field-script-hit-exits-name-their-destination-static.md). Only reads the bytes; nothing runs.</summary>
public static class SquirrelMapCalls
{
    /// <summary>The largest script read: the game's are about 2.5 MB.</summary>
    public const int MaxFileSize = 16 * 1024 * 1024;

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
    private const int Lookahead = 8;
    private const byte LoadInt = 2;
    private const byte Call = 6;
    private const byte PrepCallK = 8;

    private static ReadOnlySpan<byte> Part => "TRAP"u8;
    private static ReadOnlySpan<byte> End => "LIAT"u8;
    private static ReadOnlySpan<byte> Magic => [0xfa, 0xfa, (byte)'R', (byte)'I', (byte)'Q', (byte)'S'];

    private static readonly HashSet<string> MapCallNames = new(StringComparer.Ordinal)
    {
        "Func_CallField_MapID", "SeqCallField_MapID",
    };

    /// <summary>Each named function's first map call with two integer constants, by function name (the first function
    /// of a name wins), or null when <paramref name="bytes"/> aren't a whole script of this layout.</summary>
    public static IReadOnlyDictionary<string, MapCall>? Parse(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < HeaderSize || !bytes[..Magic.Length].SequenceEqual(Magic) ||
            BinaryPrimitives.ReadInt32LittleEndian(bytes[6..]) != 1 || BinaryPrimitives.ReadInt32LittleEndian(bytes[10..]) != 8)
        {
            return null;
        }
        var reader = new Reader(bytes) { At = HeaderSize };
        var calls = new Dictionary<string, MapCall>(StringComparer.Ordinal);
        try
        {
            Function(ref reader, calls, 0);
            reader.Expect(End);
        }
        catch (InvalidDataException)
        {
            return null;
        }
        return calls;
    }

    private static void Function(ref Reader reader, Dictionary<string, MapCall> calls, int depth)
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
        var constants = new string?[reader.Within(counts[0], 4)];
        for (var i = 0; i < constants.Length; i++)
        {
            constants[i] = reader.Constant() as string;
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
        var code = reader.Take(counts[6], InstructionSize);
        if (name is not null && !calls.ContainsKey(name) && FirstMapCall(code, constants) is { } call)
        {
            calls[name] = call;
        }
        reader.Expect(Part);
        for (var i = 0; i < counts[7]; i++)
        {
            Function(ref reader, calls, depth + 1);
        }
        reader.Skip(TailSize);
    }

    // A constant lookup of a map call's name (opcode 8), then only integer loads (opcode 2) up to the call (opcode 6):
    // the map and the position.
    private static MapCall? FirstMapCall(ReadOnlySpan<byte> code, string?[] constants)
    {
        var count = code.Length / InstructionSize;
        var loads = new int[2];
        for (var i = 0; i < count; i++)
        {
            var (arg, op) = Instruction(code, i);
            if (op != PrepCallK || arg < 0 || arg >= constants.Length || constants[arg] is not { } called ||
                !MapCallNames.Contains(called))
            {
                continue;
            }
            var loaded = 0;
            for (var j = i + 1; j < Math.Min(count, i + 1 + Lookahead); j++)
            {
                var (value, next) = Instruction(code, j);
                if (next == Call)
                {
                    if (loaded == loads.Length)
                    {
                        return new(loads[0], loads[1]);
                    }
                    break;
                }
                if (next != LoadInt || loaded == loads.Length)
                {
                    break;
                }
                loads[loaded++] = value;
            }
        }
        return null;
    }

    private static (int Arg, byte Op) Instruction(ReadOnlySpan<byte> code, int index) =>
        (BinaryPrimitives.ReadInt32LittleEndian(code[(index * InstructionSize)..]), code[(index * InstructionSize) + 4]);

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
