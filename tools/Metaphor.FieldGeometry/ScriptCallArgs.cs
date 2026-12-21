using Metaphor.Features.Field;

namespace Metaphor.FieldGeometry;

/// <summary>One call by constant name in a compiled Squirrel function, with each argument after <c>this</c> as the
/// constant loaded into its register before the call: a <see cref="long"/>, a <see cref="string"/>, a
/// <see cref="float"/> or a <see cref="bool"/>; null for anything else (a variable, an expression, another call's
/// result).</summary>
public readonly record struct ScriptCall(string Name, IReadOnlyList<object?> Args)
{
    /// <summary>Argument <paramref name="index"/> when it is a string constant.</summary>
    public string? Text(int index) => index < Args.Count ? Args[index] as string : null;

    /// <summary>Argument <paramref name="index"/> when it is an integer constant.</summary>
    public long? Number(int index) => index < Args.Count && Args[index] is long n ? n : null;
}

/// <summary>Reads a compiled Squirrel function's calls with their constant arguments, with Squirrel 3's opcode
/// meanings (docs/raw-sources/squirrel-3-opcodes-2026-12-05.md): a <c>PREPCALLK</c> puts the closure named by its
/// constant into register <c>arg0</c>; the <c>CALL</c> or <c>TAILCALL</c> whose <c>arg1</c> is that register calls it
/// with <c>arg3</c> values from register <c>arg2</c>, <c>this</c> first. An argument is the constant of the last
/// <c>LOAD</c>, <c>DLOAD</c>, <c>LOADINT</c>, <c>LOADFLOAT</c> or <c>LOADBOOL</c> into its register between the lookup
/// and the call; any other last write leaves it null. That <c>arg3</c> counts <c>this</c> is read from the game's scripts, as
/// <c>Metaphor.StoryFlags.ScriptCalls</c> reads it, not from the source: <c>[NEEDS VERIFICATION]</c> against
/// <c>sqvm.cpp</c>. On game build 548ddc95… (Steam build 18330018).</summary>
public static class ScriptCallArgs
{
    private const byte Load = 1, LoadInt = 2, LoadFloat = 3, DLoad = 4, TailCall = 5, Call = 6, PrepCall = 7, PrepCallK = 8,
        Move = 10, Return = 23, LoadNulls = 24, LoadBool = 26, DMove = 27, Jmp = 28, Jcmp = 29, Jz = 30;

    /// <summary>The function's calls by constant name, in order.</summary>
    public static IReadOnlyList<ScriptCall> Read(SquirrelFunction function)
    {
        ArgumentNullException.ThrowIfNull(function);
        var code = function.Code;
        var calls = new List<ScriptCall>();
        var pending = new Dictionary<byte, int>();
        for (var i = 0; i < code.Count; i++)
        {
            var ins = code[i];
            if (ins.Op == PrepCallK)
            {
                pending[ins.Arg0] = i;
                continue;
            }
            if (ins.Op is not (Call or TailCall) || !pending.Remove((byte)ins.Arg1, out var prep) ||
                Constant(function, code[prep].Arg1) is not string name)
            {
                continue;
            }
            var args = new List<object?>();
            for (var register = ins.Arg2 + 1; register < ins.Arg2 + ins.Arg3; register++)
            {
                object? value = null;
                for (var j = i - 1; j > prep; j--)
                {
                    var load = code[j];
                    // DLOAD loads two constants: arg1 into arg0, arg3 into arg2 (two LOADs in a row, merged).
                    if (load.Op == DLoad && load.Arg2 == register)
                    {
                        value = Constant(function, load.Arg3);
                        break;
                    }
                    if (load.Arg0 != register)
                    {
                        continue;
                    }
                    value = load.Op switch
                    {
                        LoadInt => (long)load.Arg1,
                        Load or DLoad => Constant(function, load.Arg1),
                        LoadFloat => BitConverter.Int32BitsToSingle(load.Arg1),
                        LoadBool => load.Arg1 != 0,
                        _ => null,
                    };
                    break;
                }
                args.Add(value);
            }
            calls.Add(new(name, args));
        }
        return calls;
    }

    /// <summary>The function's calls by constant name, in <see cref="Read"/>'s order, each with the parameter (0 for the
    /// first after <c>this</c>) each argument passes on unchanged: its register's last write before the call is a
    /// <c>MOVE</c> from that parameter's register, which nothing before the move writes; null for any other argument.
    /// As <c>SquirrelMapCalls</c> reads a wrapper's parameters (docs/raw-sources/squirrel-3-opcodes-2026-12-05.md,
    /// docs/raw-sources/squirrel-3-register-writes-2026-12-09.md).</summary>
    public static IReadOnlyList<(string Name, IReadOnlyList<int?> Parameters)> PassedOn(SquirrelFunction function)
    {
        ArgumentNullException.ThrowIfNull(function);
        var code = function.Code;
        var calls = new List<(string, IReadOnlyList<int?>)>();
        var pending = new Dictionary<byte, int>();
        for (var i = 0; i < code.Count; i++)
        {
            var ins = code[i];
            if (ins.Op == PrepCallK)
            {
                pending[ins.Arg0] = i;
                continue;
            }
            if (ins.Op is not (Call or TailCall) || !pending.Remove((byte)ins.Arg1, out var prep) ||
                Constant(function, code[prep].Arg1) is not string name)
            {
                continue;
            }
            var parameters = new List<int?>();
            for (var register = ins.Arg2 + 1; register < ins.Arg2 + ins.Arg3; register++)
            {
                parameters.Add(Parameter(function, prep, i, register));
            }
            calls.Add((name, parameters));
        }
        return calls;
    }

    // The parameter the register holds at instruction end, from its last write after start, as above.
    private static int? Parameter(SquirrelFunction function, int start, int end, int register)
    {
        for (var k = end - 1; k > start; k--)
        {
            var ins = function.Code[k];
            if (ins.Op == Move && ins.Arg0 == register)
            {
                var source = ins.Arg1;
                return source >= 1 && source < function.Parameters &&
                    !function.Code.Take(k).Any(earlier => Writes(earlier, source)) ? source - 1 : null;
            }
            if (Writes(ins, register))
            {
                return null;
            }
        }
        return null;
    }

    // Whether an instruction may write the register, as SquirrelMapCalls reads it: its target for most opcodes,
    // DLOAD's, DMOVE's and PREPCALL's second register, LOADNULLS's run; jumps and RETURN write none.
    private static bool Writes(SquirrelInstruction ins, int register) => ins.Op switch
    {
        Return or Jmp or Jcmp or Jz => false,
        DLoad or DMove => ins.Arg0 == register || ins.Arg2 == register,
        PrepCall or PrepCallK => ins.Arg0 == register || ins.Arg3 == register,
        LoadNulls => register >= ins.Arg0 && register < ins.Arg0 + (long)ins.Arg1,
        _ => ins.Arg0 == register,
    };

    private static object? Constant(SquirrelFunction function, int index) =>
        index >= 0 && index < function.Constants.Count ? function.Constants[index] : null;
}
