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
/// <c>sqvm.cpp</c>. Three more writes resolve through the rest of the script (#2427), in <see cref="ReadScript"/> only:
/// <list type="bullet">
/// <item>a <c>GETK</c> (opcode 9) from register 0, <c>this</c>, reads the slot its constant names
/// (docs/raw-sources/squirrel-3-getk-and-newslot-2026-12-21.md): a slot the script sets to one constant
/// (<see cref="ScriptSlots"/>) gives that constant;</item>
/// <item>a <c>MOVE</c> from a parameter's register (registers 1 on,
/// docs/raw-sources/squirrel-3-dmove-and-parameters-2026-12-09.md) that the function never writes gives the constant
/// every call to the function by name in the same script passes there. That nothing else (the engine) calls it with
/// another value is read from the scripts only <c>[NEEDS VERIFICATION]</c>.</item>
/// <item>a <c>MOVE</c> from a local gives what the local's last write before it gives, when no jump from outside the
/// stretch between the two lands in it, the function has no loop over a container or trap, nor a closure and a call between the two, and the writes are the ones
/// docs/raw-sources/squirrel-3-register-writes-2026-12-09.md lists (a <c>CALL</c> counting as a write of every register
/// from its frame's start up).</item>
/// </list>
/// On game build 548ddc95… (Steam build 18330018).</summary>
public static class ScriptCallArgs
{
    private const byte Load = 1, LoadInt = 2, LoadFloat = 3, DLoad = 4, TailCall = 5, Call = 6, PrepCall = 7, PrepCallK = 8,
        GetK = 9, Move = 10, NewSlot = 11, Set = 13, Return = 23, LoadNulls = 24, LoadBool = 26, DMove = 27, Jump = 28,
        JumpCompare = 29, JumpIfFalse = 30, AppendArray = 34, Incl = 37, Pincl = 39, And = 43, Or = 44, Foreach = 51,
        PostForeach = 52, Closure = 48, PushTrap = 55, PopTrap = 56, NewSlotA = 58, Close = 60;

    // How many MOVEs from a local one argument follows back.
    private const int MaxMoves = 4;

    /// <summary>Every function of a script with its calls, each argument resolved as far as the script shows: a
    /// constant, a slot of <c>this</c> the script sets to one constant, or a parameter every call in the script passes
    /// the same constant to.</summary>
    public static IReadOnlyList<(SquirrelFunction Function, IReadOnlyList<ScriptCall> Calls)> ReadScript(
        IReadOnlyList<SquirrelFunction> functions)
    {
        ArgumentNullException.ThrowIfNull(functions);
        var slots = ScriptSlots.Read(functions);
        var read = functions.Select(f => (Function: f, Calls: Read(f, slots))).ToList();
        var callers = read.SelectMany(x => x.Calls).ToLookup(c => c.Name, StringComparer.Ordinal);
        return [.. read.Select(x => x.Function is { Name: { } name, Parameters: > 1 } f && Passed(callers[name], f.Parameters - 1) is { } passed
            ? (f, Read(f, slots, passed)) : (x.Function, x.Calls))];
    }

    // Per parameter, the constant every call passes there, or null; null for all when there is no call or none agrees.
    private static object?[]? Passed(IEnumerable<ScriptCall> calls, int count)
    {
        var list = calls.ToList();
        if (list.Count == 0)
        {
            return null;
        }
        var passed = new object?[count];
        for (var p = 0; p < count; p++)
        {
            var first = p < list[0].Args.Count ? list[0].Args[p] : null;
            passed[p] = first is not null && list.All(c => p < c.Args.Count && first.Equals(c.Args[p])) ? first : null;
        }
        return passed.Any(a => a is not null) ? passed : null;
    }

    /// <summary>The function's calls by constant name, in order.</summary>
    public static IReadOnlyList<ScriptCall> Read(SquirrelFunction function) => Read(function, null);

    // With `slots` (the script's, from ReadScript), slots, parameters and locals resolve too; without, only loads count.
    private static List<ScriptCall> Read(SquirrelFunction function, IReadOnlyDictionary<string, object>? slots,
        object?[]? parameters = null)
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
                args.Add(LastConstant(function, i, prep, register, slots, parameters));
            }
            calls.Add(new(name, args));
        }
        return calls;
    }

    /// <summary>The constant the last write before instruction <paramref name="before"/> and after
    /// <paramref name="after"/> puts in <paramref name="register"/>: a <c>LOAD</c>, <c>DLOAD</c>, <c>LOADINT</c>,
    /// <c>LOADFLOAT</c> or <c>LOADBOOL</c>; and, given the script's <paramref name="slots"/>, a <c>GETK</c> from
    /// <c>this</c> of one of them, a <c>MOVE</c> from a parameter the function never writes, given in
    /// <paramref name="parameters"/>, or a <c>MOVE</c> from a local whose last write reaches it; null for any other last
    /// write, or none.</summary>
    internal static object? LastConstant(SquirrelFunction function, int before, int after, int register,
        IReadOnlyDictionary<string, object>? slots = null, object?[]? parameters = null, int moves = 0)
    {
        var code = function.Code;
        for (var j = before - 1; j > after; j--)
        {
            var load = code[j];
            // DLOAD loads two constants: arg1 into arg0, arg3 into arg2 (two LOADs in a row, merged).
            if (load.Op == DLoad && load.Arg2 == register)
            {
                return Constant(function, load.Arg3);
            }
            if (load.Arg0 != register)
            {
                continue;
            }
            return load.Op switch
            {
                LoadInt => (long)load.Arg1,
                Load or DLoad => Constant(function, load.Arg1),
                LoadFloat => BitConverter.Int32BitsToSingle(load.Arg1),
                LoadBool => load.Arg1 != 0,
                // GETK: arg0 = the object in register arg2's slot named by constant arg1; register 0 is this.
                GetK when load.Arg2 == 0 && slots is not null && Constant(function, load.Arg1) is string key &&
                    slots.TryGetValue(key, out var slot) => slot,
                // MOVE: arg0 = register arg1; registers 1 to the parameter count hold the parameters.
                Move when load.Arg1 >= 1 && load.Arg1 < function.Parameters => parameters is not null &&
                    load.Arg1 <= parameters.Length && LastWrite(function, function.Code.Count, load.Arg1) is null
                    ? parameters[load.Arg1 - 1] : null,
                // A local: what its last write gives, when that write reaches the MOVE on every path.
                Move when slots is not null && moves < MaxMoves && LastWrite(function, j, load.Arg1) is { } write && !Lands(function, write, j) =>
                    LastConstant(function, write + 1, write - 1, load.Arg1, slots, parameters, moves + 1),
                _ => null,
            };
        }
        return null;
    }

    // The last instruction before `before` that may write register `register`, or null.
    internal static int? LastWrite(SquirrelFunction function, int before, int register)
    {
        for (var i = before - 1; i >= 0; i--)
        {
            if (Writes(function.Code[i], register))
            {
                return i;
            }
        }
        return null;
    }

    // Whether `c` may write register `register` (docs/raw-sources/squirrel-3-register-writes-2026-12-09.md).
    private static bool Writes(SquirrelInstruction c, int register) => c.Op switch
    {
        Jump or JumpCompare or JumpIfFalse or Return or AppendArray or NewSlotA or Close or PopTrap or 0 => false,
        DLoad or DMove => c.Arg0 == register || c.Arg2 == register,
        PrepCall or PrepCallK => c.Arg0 == register || c.Arg3 == register,
        LoadNulls => register >= c.Arg0 && register < c.Arg0 + c.Arg1,
        Incl => c.Arg1 == register,
        Pincl => c.Arg0 == register || c.Arg1 == register,
        // The callee's frame overlays the caller's registers from arg2 up.
        Call or TailCall => c.Arg0 == register || register >= c.Arg2,
        Foreach => register >= c.Arg2 && register <= c.Arg2 + 2,
        NewSlot or Set => c.Arg0 != 0xFF && c.Arg0 == register,
        _ => c.Arg0 == register,
    };

    // Whether a jump from outside the stretch after `write` up to `at` may land in it, or the function loops over a
    // container or traps (whose jumps this doesn't follow), or makes a closure and calls something in the stretch (the
    // closure's SETOUTER may write its registers during any call, docs/raw-sources/squirrel-3-register-writes-2026-12-09.md),
    // so a path may reach `at` without passing `write`, or with another value. A jump from inside the stretch to inside
    // it keeps the write on the path.
    internal static bool Lands(SquirrelFunction function, int write, int at)
    {
        var code = function.Code;
        for (var i = 0; i < code.Count; i++)
        {
            var c = code[i];
            if (c.Op is Foreach or PostForeach or PushTrap ||
                (c.Op == Closure && code.Skip(write + 1).Take(at - write - 1).Any(x => x.Op is Call or TailCall)))
            {
                return true;
            }
            if (c.Op is Jump or JumpCompare or JumpIfFalse or And or Or && i + 1 + c.Arg1 is var target && target > write && target <= at &&
                (i <= write || i >= at))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>The function's calls by constant name, in <see cref="Read(SquirrelFunction)"/>'s order, each with the parameter (0 for the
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
                    !function.Code.Take(k).Any(earlier => WritesTarget(earlier, source)) ? source - 1 : null;
            }
            if (WritesTarget(ins, register))
            {
                return null;
            }
        }
        return null;
    }

    // Whether an instruction may write the register, as SquirrelMapCalls reads it: its target for most opcodes,
    // DLOAD's, DMOVE's and PREPCALL's second register, LOADNULLS's run; jumps and RETURN write none.
    private static bool WritesTarget(SquirrelInstruction ins, int register) => ins.Op switch
    {
        Return or Jump or JumpCompare or JumpIfFalse => false,
        DLoad or DMove => ins.Arg0 == register || ins.Arg2 == register,
        PrepCall or PrepCallK => ins.Arg0 == register || ins.Arg3 == register,
        LoadNulls => register >= ins.Arg0 && register < ins.Arg0 + (long)ins.Arg1,
        _ => ins.Arg0 == register,
    };

    private static object? Constant(SquirrelFunction function, int index) =>
        index >= 0 && index < function.Constants.Count ? function.Constants[index] : null;
}
