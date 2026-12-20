using Metaphor.Features.Field;

namespace Metaphor.FieldGeometry;

/// <summary>What opens a lock or a lift (#2186): its function is run over every on/off mix of what it waits for, and the
/// smallest mixes that reach an opening helper are kept. A flag is on when <c>BitGet</c> gives 1, an item when
/// <c>GetBagItem</c> gives 1, a quest when <c>Quest_GetStatus</c> gives 2, the value the scripts' own debug helper
/// <c>checkQuest_debugInfo</c> prints as "accepted". Every other call gives null, read as 0 or false: no enemy near,
/// and a question answered with its first choice (so a door behind a yes/no question and a fight reads as needing
/// nothing). Opcodes and their meanings as in docs/raw-sources/squirrel-3-opcodes-2026-12-05.md; that
/// <c>PREPCALLK</c> puts <c>this</c> in register <c>arg3</c>, that a <c>CALL</c> whose <c>arg0</c> is 255 keeps no
/// result, and what <c>LOADBOOL</c>, <c>LOADFLOAT</c>, <c>DLOAD</c> and <c>DMOVE</c> write are read from the game's
/// scripts, as <see cref="ScriptCallArgs"/> reads them, not from <c>sqvm.cpp</c>: <c>[NEEDS VERIFICATION]</c>. Any
/// other opcode leaves its target unknown, and a test or jump on an unknown value, or a <c>JCMP</c>, leaves the gate
/// unread. On game build 548ddc95… (Steam build 18330018;
/// docs/findings/cathedral-guidance-report-flags-static.md).</summary>
public static class MechanismGate
{
    /// <summary>How many instructions one run may take before it counts as a loop and the gate as unread.</summary>
    public const int MaxSteps = 10_000;

    /// <summary>The most needs a gate is run over (2 to this many runs).</summary>
    public const int MaxNeeds = 8;

    private const byte Load = 1, LoadInt = 2, LoadFloat = 3, DLoad = 4, TailCall = 5, Call = 6, PrepCallK = 8,
        Move = 10, Eq = 15, Ne = 16, Return = 23, LoadBool = 26, DMove = 27, Jmp = 28, JCmp = 29, Jz = 30, And = 43,
        Or = 44, Not = 46;

    // A value an opcode the gate doesn't model wrote: testing it leaves the gate unread.
    private static readonly object Unknown = new();

    // The shared helpers that open the way: a door's opening, a map change, the lift.
    private static readonly string[] Opening = ["DNG_G_Dooropen", "DNG_G_callfield", "DNG_G_D4elevater"];

    /// <summary>The smallest sets of <paramref name="needs"/> under which <paramref name="function"/> opens, each as
    /// <see cref="Name"/>s; one empty set means it always does. Null when it can't be read this way: a lock by side,
    /// more than <see cref="MaxNeeds"/> needs, a run that loops or tests a value it can't model, or no mix reaching an
    /// opening helper it knows (map 212's <c>door4</c> opens through <c>DNG_G_SlideDoor_mayadoor</c>, which isn't
    /// one), so "never opens" is never claimed.</summary>
    public static IReadOnlyList<IReadOnlyList<string>>? Opens(SquirrelFunction function, MechanismNeeds needs)
    {
        ArgumentNullException.ThrowIfNull(function);
        ArgumentNullException.ThrowIfNull(needs);
        var all = needs.Flags.Select(f => (Kind: 'f', Id: f)).Concat(needs.Items.Select(i => (Kind: 'i', Id: i)))
            .Concat(needs.Quests.Select(q => (Kind: 'q', Id: q))).ToList();
        if (needs.Side || all.Count > MaxNeeds)
        {
            return null;
        }
        var opening = new List<int>();
        for (var mask = 0; mask < 1 << all.Count; mask++)
        {
            var on = all.Where((_, i) => (mask & (1 << i)) != 0).ToHashSet();
            switch (Run(function, on))
            {
                case null:
                    return null;
                case true:
                    opening.Add(mask);
                    break;
            }
        }
        if (opening.Count == 0)
        {
            return null;
        }
        // Smallest: no other opening set is a strict subset of it.
        return [.. opening.Where(m => !opening.Any(o => o != m && (o & m) == o))
            .OrderBy(m => int.PopCount(m)).ThenBy(m => m)
            .Select(m => (IReadOnlyList<string>)[.. all.Where((_, i) => (m & (1 << i)) != 0).Select(n => Name(n.Kind, n.Id))])];
    }

    /// <summary>How a need is written: a flag as <c>0x2b30</c>, an item as <c>item 0x500e</c>, a quest as
    /// <c>quest 3</c>.</summary>
    public static string Name(char kind, int id) => kind switch
    {
        'i' => $"item 0x{id:x}",
        'q' => $"quest {id}",
        _ => $"0x{id:x}",
    };

    // Whether one run reaches an opening helper; null when it loops.
    private static bool? Run(SquirrelFunction function, HashSet<(char Kind, int Id)> on)
    {
        var code = function.Code;
        var registers = new Dictionary<int, object?>();
        object? Get(int r) => registers.GetValueOrDefault(r);
        object? Const(int i) => i >= 0 && i < function.Constants.Count ? function.Constants[i] : null;
        var ip = 0;
        for (var steps = 0; ip >= 0 && ip < code.Count; steps++)
        {
            if (steps > MaxSteps)
            {
                return null;
            }
            var ins = code[ip++];
            switch (ins.Op)
            {
                case Load:
                    registers[ins.Arg0] = Const(ins.Arg1);
                    break;
                case LoadInt:
                    registers[ins.Arg0] = (long)ins.Arg1;
                    break;
                case LoadBool:
                    registers[ins.Arg0] = ins.Arg1 != 0;
                    break;
                case DLoad:
                    registers[ins.Arg0] = Const(ins.Arg1);
                    registers[ins.Arg2] = Const(ins.Arg3);
                    break;
                case PrepCallK:
                    registers[ins.Arg0] = new Callee(Const(ins.Arg1) as string ?? "");
                    registers[ins.Arg3] = null;
                    break;
                case Move:
                    registers[ins.Arg0] = Get(ins.Arg1);
                    break;
                case DMove:
                    registers[ins.Arg0] = Get(ins.Arg1);
                    registers[ins.Arg2] = Get(ins.Arg3);
                    break;
                case Call or TailCall:
                    var name = (Get(ins.Arg1) as Callee)?.Name ?? "";
                    if (Opening.Any(o => name.StartsWith(o, StringComparison.Ordinal)))
                    {
                        return true;
                    }
                    var id = ins.Arg3 > 1 && Get(ins.Arg2 + 1) is long n ? (int)n : -1;
                    object? result = name switch
                    {
                        "BitGet" => on.Contains(('f', id)) ? 1L : 0L,
                        "GetBagItem" => on.Contains(('i', id)) ? 1L : 0L,
                        "Quest_GetStatus" => on.Contains(('q', id)) ? 2L : 0L,
                        _ => null,
                    };
                    if (ins.Op == TailCall)
                    {
                        return false;
                    }
                    if (ins.Arg0 != 255)
                    {
                        registers[ins.Arg0] = result;
                    }
                    break;
                case Eq or Ne when Unread(Get(ins.Arg2)) || Unread(ins.Arg3 != 0 ? null : Get(ins.Arg1)):
                case Not when Unread(Get(ins.Arg1)):
                case (And or Or) when Unread(Get(ins.Arg2)):
                case Jz when Unread(Get(ins.Arg0)):
                case JCmp:
                    return null;
                case Eq or Ne:
                    var same = Number(Get(ins.Arg2)) == Number(ins.Arg3 != 0 ? Const(ins.Arg1) : Get(ins.Arg1));
                    registers[ins.Arg0] = ins.Op == Eq ? same : !same;
                    break;
                case Not:
                    registers[ins.Arg0] = Number(Get(ins.Arg1)) == 0;
                    break;
                case And or Or:
                    if ((Number(Get(ins.Arg2)) != 0) == (ins.Op == Or))
                    {
                        registers[ins.Arg0] = Get(ins.Arg2);
                        ip += ins.Arg1;
                    }
                    break;
                case Jz:
                    if (Number(Get(ins.Arg0)) == 0)
                    {
                        ip += ins.Arg1;
                    }
                    break;
                case Jmp:
                    ip += ins.Arg1;
                    break;
                case Return:
                    return false;
                case LoadFloat:
                    registers[ins.Arg0] = null;
                    break;
                default:
                    // Anything else that writes leaves its target unknown.
                    registers[ins.Arg0] = Unknown;
                    break;
            }
        }
        return false;
    }

    private static bool Unread(object? value) => ReferenceEquals(value, Unknown);

    // A value as the scripts compare it: an integer, a bool as 0 or 1, anything else (unknown, a string) as 0.
    private static long Number(object? value) => value switch
    {
        long n => n,
        bool b => b ? 1 : 0,
        _ => 0,
    };

    private sealed record Callee(string Name);
}
