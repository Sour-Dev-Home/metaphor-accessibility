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
    public const int MaxDepth = SquirrelScript.MaxDepth;

    private const int Lookahead = 8;
    private const byte LoadInt = 2;
    private const byte Call = 6;
    private const byte PrepCallK = 8;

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
