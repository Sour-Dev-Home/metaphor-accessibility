using Metaphor.Features.Field;

namespace Metaphor.FieldGeometry;

/// <summary>The slots of <c>this</c> a compiled script sets to one constant (#2427): a <c>NEWSLOT</c> (opcode 11) or
/// <c>SET</c> (opcode 13) into register 0's object, with the slot's name and its value each the constant last loaded
/// into their registers by a write that reaches the slot's on every path (docs/raw-sources/squirrel-3-getk-and-newslot-2026-12-21.md,
/// docs/raw-sources/squirrel-3-set-and-get-2026-12-21.md). A write into <c>this</c> whose name isn't known that way
/// leaves no slot known. A slot written anywhere in the script with anything but that
/// one constant (another constant, a closure, a computed value) is left out, so a value here is the only one the
/// script ever writes. A quest person's script sets <c>questID</c> this way at its top level and its talks read it
/// with <c>GETK</c> (docs/findings/side-quests-static.md); that the talks' <c>this</c> is the object the top level
/// filled is read from the scripts, not the engine <c>[NEEDS VERIFICATION]</c>. On game build 548ddc95… (Steam build
/// 18330018).</summary>
public static class ScriptSlots
{
    private const byte NewSlot = 11, Set = 13;

    /// <summary>Each slot name set to a single constant across <paramref name="functions"/>, with that constant.</summary>
    public static IReadOnlyDictionary<string, object> Read(IEnumerable<SquirrelFunction> functions)
    {
        ArgumentNullException.ThrowIfNull(functions);
        var slots = new Dictionary<string, object>(StringComparer.Ordinal);
        var mixed = new HashSet<string>(StringComparer.Ordinal);
        foreach (var function in functions)
        {
            for (var i = 0; i < function.Code.Count; i++)
            {
                var ins = function.Code[i];
                // NEWSLOT and SET: the object in register arg1, the key in register arg2, the value in register arg3.
                if (ins.Op is not (NewSlot or Set) || ins.Arg1 != 0)
                {
                    continue;
                }
                if (Reaching(function, i, ins.Arg2) is not string key)
                {
                    return new Dictionary<string, object>(StringComparer.Ordinal);
                }
                var value = Reaching(function, i, ins.Arg3);
                if (value is null || (slots.TryGetValue(key, out var seen) && !seen.Equals(value)))
                {
                    mixed.Add(key);
                }
                else
                {
                    slots[key] = value;
                }
            }
        }
        foreach (var key in mixed)
        {
            slots.Remove(key);
        }
        return slots;
    }

    // The constant register `register` holds at instruction `at`: its last write's, when that write reaches `at` on
    // every path; else null.
    private static object? Reaching(SquirrelFunction function, int at, int register) =>
        ScriptCallArgs.LastWrite(function, at, register) is { } write && !ScriptCallArgs.Lands(function, write, at)
            ? ScriptCallArgs.LastConstant(function, write + 1, write - 1, register) : null;
}
