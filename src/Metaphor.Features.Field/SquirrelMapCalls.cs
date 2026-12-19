namespace Metaphor.Features.Field;

/// <summary>A script call that loads a map (#1215): the map id and the arrival position id in it.</summary>
/// <param name="Map">The map id, as <c>fldDatabase+0x48</c> holds it.</param>
/// <param name="Position">The arrival point's index in the map's <c>layout/pos</c> file.</param>
public readonly record struct MapCall(int Map, int Position);

/// <summary>One call in a script that loads a map (#2202): the calling function (null for an unnamed one), the map call
/// or wrapper it calls, and the map and position when they are integer constants.</summary>
public readonly record struct MapLoad(string? Function, string Callee, int? Map, int? Position);

/// <summary>Reads a field's compiled collision script (<c>script/collision/f_&lt;a&gt;_&lt;b&gt;.cnut</c>, Squirrel 3
/// bytecode) for the functions that load a map with two constants: <c>Func_CallField_MapID(map, position)</c> or
/// <c>SeqCallField_MapID</c>, as a field's exit volume runs. On game build 548ddc95… (Steam build 18330018)
/// (docs/findings/field-script-hit-exits-name-their-destination-static.md). Only reads the bytes; nothing runs.</summary>
public static class SquirrelMapCalls
{
    /// <summary>The largest script read: the game's are about 2.5 MB.</summary>
    public const int MaxFileSize = 16 * 1024 * 1024;

    /// <summary>How deep functions may nest before the bytes count as unreadable.</summary>
    public const int MaxDepth = SquirrelScript.MaxDepth;

    private const int Lookahead = 8;
    // Squirrel 3's opcodes (docs/raw-sources/squirrel-3-opcodes-2026-12-05.md, and for LOADFLOAT, LOADBOOL and DMOVE
    // docs/raw-sources/squirrel-3-dmove-and-parameters-2026-12-09.md).
    private const byte Load = 1;
    private const byte LoadInt = 2;
    private const byte LoadFloat = 3;
    private const byte DLoad = 4;
    private const byte TailCall = 5;
    private const byte Call = 6;
    private const byte PrepCall = 7;
    private const byte PrepCallK = 8;
    private const byte Move = 10;
    private const byte Return = 23;
    private const byte LoadNulls = 24;
    private const byte LoadBool = 26;
    private const byte DMove = 27;
    private const byte Jmp = 28;
    private const byte Jcmp = 29;
    private const byte Jz = 30;

    private static readonly HashSet<string> MapCallNames = new(StringComparer.Ordinal)
    {
        "Func_CallField_MapID", "SeqCallField_MapID",
    };

    /// <summary>Each named function's first map call with two integer constants, by function name (the first function
    /// of a name wins), or null when <paramref name="bytes"/> aren't a whole script of this layout.</summary>
    public static IReadOnlyDictionary<string, MapCall>? Parse(ReadOnlySpan<byte> bytes)
    {
        if (SquirrelScript.Read(bytes) is not { } functions)
        {
            return null;
        }
        return Direct(functions);
    }

    /// <summary><see cref="Parse"/>'s calls, from a script's <paramref name="functions"/> already read.</summary>
    internal static Dictionary<string, MapCall> Direct(IReadOnlyList<SquirrelFunction> functions)
    {
        var calls = new Dictionary<string, MapCall>(StringComparer.Ordinal);
        foreach (var function in functions)
        {
            if (function.Name is { } name && !calls.ContainsKey(name) && FirstMapCall(function) is { } call)
            {
                calls[name] = call;
            }
        }
        return calls;
    }

    /// <summary><see cref="Parse"/>'s calls, plus for a function with none its first call through the script's own
    /// wrappers of the map call (#1862): a named function that calls the map call (or a wrapper of it) with two of its
    /// own parameters, moved in unchanged, is a wrapper, and a call of it with integer constants in those places
    /// counts. The scripts load maps this way with <c>DNG_G_callfield(map, position)</c> and its forms, and doors with
    /// <c>DOOR_MAP_CHANGE</c>; on game build 548ddc95… every definition of those names is found a wrapper
    /// (docs/findings/field-geometry-script-exits-static.md). The constants are read in order as <see cref="Parse"/>
    /// reads them, with a boolean, float, constant or register load taking an argument's place.
    /// </summary>
    public static IReadOnlyDictionary<string, MapCall>? ParseThroughWrappers(ReadOnlySpan<byte> bytes) =>
        SquirrelScript.Read(bytes) is { } functions ? ThroughWrappers(functions) : null;

    /// <summary><see cref="ParseThroughWrappers"/>'s calls, from a script's <paramref name="functions"/> already read.
    /// </summary>
    internal static Dictionary<string, MapCall> ThroughWrappers(IReadOnlyList<SquirrelFunction> functions)
    {
        var forms = Forms(functions);
        var calls = Direct(functions);
        foreach (var function in functions)
        {
            if (function.Name is { } name && !calls.ContainsKey(name) && FirstConstantCall(function, forms) is { } call)
            {
                calls[name] = call;
            }
        }
        return calls;
    }

    /// <summary>Every call of the map calls or of the script's own wrappers of them (#2202), in function and code order,
    /// with the map and position when they are integer constants; a wrapper's own call of the map call, which passes
    /// its parameters on, is no load. Null when <paramref name="bytes"/> aren't a whole script.</summary>
    public static IReadOnlyList<MapLoad>? Loads(ReadOnlySpan<byte> bytes) =>
        SquirrelScript.Read(bytes) is { } functions ? Loads(functions) : null;

    /// <summary><see cref="Loads(ReadOnlySpan{byte})"/>'s loads, from a script's <paramref name="functions"/> already
    /// read.</summary>
    internal static List<MapLoad> Loads(IReadOnlyList<SquirrelFunction> functions)
    {
        var forms = Forms(functions);
        var loads = new List<MapLoad>();
        foreach (var function in functions.Where(f => PassedOn(f, forms) is null))
        {
            for (var i = 0; i < function.Code.Count; i++)
            {
                if (Called(function, i) is { } called && forms.TryGetValue(called, out var form))
                {
                    var arguments = Arguments(function, i);
                    loads.Add(new(function.Name, called, At(arguments, form.Map), At(arguments, form.Position)));
                }
            }
        }
        return loads;
    }

    private static int? At(List<int?>? arguments, int place) =>
        arguments is not null && place < arguments.Count ? arguments[place] : null;

    // The map calls' forms and every named function's that passes its parameters on to one (a wrapper), by name.
    private static Dictionary<string, (int Map, int Position)> Forms(IReadOnlyList<SquirrelFunction> functions)
    {
        var named = new Dictionary<string, SquirrelFunction>(StringComparer.Ordinal);
        foreach (var function in functions)
        {
            if (function.Name is { } name)
            {
                named.TryAdd(name, function);
            }
        }
        var forms = MapCallNames.ToDictionary(n => n, _ => (Map: 0, Position: 1), StringComparer.Ordinal);
        // Each round adds a wrapper or ends, so it ends within the function count.
        for (var added = true; added;)
        {
            added = false;
            foreach (var (name, function) in named)
            {
                if (!forms.ContainsKey(name) && PassedOn(function, forms) is { } form)
                {
                    forms[name] = form;
                    added = true;
                }
            }
        }
        return forms;
    }

    // The places of a function's own parameters in its first call of a known form that takes both of them as the map
    // and the position: each argument register's last write before the call is a MOVE or DMOVE from a parameter.
    private static (int Map, int Position)? PassedOn(SquirrelFunction function,
        Dictionary<string, (int Map, int Position)> forms)
    {
        var code = function.Code;
        for (var i = 0; i < code.Count; i++)
        {
            if (Called(function, i) is not { } called || !forms.TryGetValue(called, out var form))
            {
                continue;
            }
            var closure = code[i].Arg0;
            var at = i + 1;
            while (at < code.Count && !(code[at].Op is Call or TailCall && code[at].Arg1 == closure))
            {
                at++;
            }
            if (at == code.Count)
            {
                return null;
            }
            var (first, count) = (code[at].Arg2 + 1, code[at].Arg3 - 1);
            if (form.Map < count && form.Position < count &&
                Parameter(function, i, at, first + form.Map) is { } map &&
                Parameter(function, i, at, first + form.Position) is { } position)
            {
                return (map, position);
            }
        }
        return null;
    }

    // The parameter (0 for the first after this) register holds at instruction end, from its last write after start.
    // The parameter's own register must not be written anywhere before that move (#1867), so it still holds the
    // caller's argument.
    private static int? Parameter(SquirrelFunction function, int start, int end, int register)
    {
        for (var k = end - 1; k > start; k--)
        {
            var ins = function.Code[k];
            // DMOVE writes its second pair last, so that one wins when both name the register.
            int? from = ins.Op == DMove && ins.Arg2 == register ? ins.Arg3
                : ins.Op is Move or DMove && ins.Arg0 == register ? ins.Arg1
                : null;
            if (from is { } source)
            {
                return source >= 1 && source < function.Parameters && !WrittenBefore(function, k, source)
                    ? source - 1
                    : null;
            }
            if (Writes(ins, register))
            {
                return null;
            }
        }
        return null;
    }

    // Whether any instruction before the end one may write the register. Every earlier instruction counts, whatever
    // the jumps, so a write on a branch not taken counts too.
    private static bool WrittenBefore(SquirrelFunction function, int end, int register)
    {
        for (var k = 0; k < end; k++)
        {
            if (Writes(function.Code[k], register))
            {
                return true;
            }
        }
        return false;
    }

    // Whether an instruction may write the register: its target for most opcodes (a call's result too, unless it
    // drops it to 255), DLOAD's, DMOVE's and PREPCALL's second register, LOADNULLS's run. Jumps and RETURN write none.
    private static bool Writes(SquirrelInstruction ins, int register) => ins.Op switch
    {
        Return or Jmp or Jcmp or Jz => false,
        DLoad or DMove => ins.Arg0 == register || ins.Arg2 == register,
        PrepCall or PrepCallK => ins.Arg0 == register || ins.Arg3 == register,
        LoadNulls => register >= ins.Arg0 && register < ins.Arg0 + (long)ins.Arg1,
        _ => ins.Arg0 == register,
    };

    // A function's first call of a wrapper with integer constants in its map's and position's places. The map call
    // itself is left to FirstMapCall.
    private static MapCall? FirstConstantCall(SquirrelFunction function,
        Dictionary<string, (int Map, int Position)> forms)
    {
        for (var i = 0; i < function.Code.Count; i++)
        {
            if (Called(function, i) is { } called && !MapCallNames.Contains(called) &&
                forms.TryGetValue(called, out var form) && Arguments(function, i) is { } arguments &&
                At(arguments, form.Map) is { } map && At(arguments, form.Position) is { } position)
            {
                return new(map, position);
            }
        }
        return null;
    }

    // The arguments of the call whose name instruction i loads, read in order up to the call: an integer constant's
    // value, null for a boolean, float, constant or register load. Null when anything else comes first or no call
    // comes within the lookahead.
    private static List<int?>? Arguments(SquirrelFunction function, int i)
    {
        var code = function.Code;
        var arguments = new List<int?>();
        for (var j = i + 1; j < Math.Min(code.Count, i + 1 + Lookahead); j++)
        {
            var op = code[j].Op;
            if (op == Call)
            {
                return arguments;
            }
            if (op == LoadInt)
            {
                arguments.Add(code[j].Arg1);
            }
            else if (op is Load or LoadFloat or LoadBool or Move)
            {
                arguments.Add(null);
            }
            else if (op == DMove)
            {
                arguments.AddRange([null, null]);
            }
            else
            {
                return null;
            }
        }
        return null;
    }

    private static string? Called(SquirrelFunction function, int i)
    {
        var (arg, op) = (function.Code[i].Arg1, function.Code[i].Op);
        return op == PrepCallK && arg >= 0 && arg < function.Constants.Count ? function.Constants[arg] as string : null;
    }

    // A constant lookup of a map call's name (opcode 8), then only integer loads (opcode 2) up to the call (opcode 6):
    // the map and the position.
    private static MapCall? FirstMapCall(SquirrelFunction function)
    {
        var code = function.Code;
        var loads = new int[2];
        for (var i = 0; i < code.Count; i++)
        {
            var (arg, op) = (code[i].Arg1, code[i].Op);
            if (op != PrepCallK || arg < 0 || arg >= function.Constants.Count || function.Constants[arg] is not string called ||
                !MapCallNames.Contains(called))
            {
                continue;
            }
            var loaded = 0;
            for (var j = i + 1; j < Math.Min(code.Count, i + 1 + Lookahead); j++)
            {
                var (value, next) = (code[j].Arg1, code[j].Op);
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
}
