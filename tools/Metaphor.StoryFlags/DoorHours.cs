using Metaphor.Features.Field;

namespace Metaphor.StoryFlags;

/// <summary>A door that refuses at one played slot and opens later (#2208): the script and its function (named after the
/// door), the slot it refuses in, the story flags that hold then, and what opens it: the other slot
/// (<see cref="Opens"/>) or a day the calendar turns a flag on (<see cref="Date"/>).</summary>
public sealed record DoorShut(
    string Script, string Function, string Slot, IReadOnlyList<int> On, IReadOnlyList<int> Off, string? Opens,
    DoorDate? Date = null);

/// <summary>The day a door opens: the month and day of the scheduler slot that turns <see cref="Flag"/> on.</summary>
public sealed record DoorDate(int Flag, int Month, int Day);

/// <summary>How a path through a door's function ends.</summary>
public enum DoorOutcome
{
    /// <summary>It changes map.</summary>
    Opens,

    /// <summary>It only shows a message.</summary>
    Refuses,

    /// <summary>Anything else (an event, a shop, an unread jump): nothing is claimed.</summary>
    Other,
}

/// <summary>Finds when a door's function refuses (#2208) by walking every path of its compiled code with the time slot
/// fixed: <c>BitGet</c> splits a path on the flag, an unknown value splits it both ways, a <c>JZ</c> takes the side its
/// value says. A path refuses when it shows a message and calls nothing but message calls and reads, and opens when it
/// calls a map change. A door is only called shut for a set of flags when every path with those flags refuses, and only
/// called opening when every path with them opens. Squirrel 3's opcode meanings:
/// docs/raw-sources/squirrel-3-opcodes-2026-12-05.md. Game build 548ddc95… (Steam build 18330018).</summary>
public static class DoorHours
{
    // The slots the field is played in (docs/findings/calendar-schedule-and-time-gates-static.md): hiru and yoru.
    private static readonly int[] Played = [3, 5];

    private const int MaxPaths = 4096;
    private const int MaxSteps = 4000;
    private const byte LoadNulls = 0x18;

    private static readonly HashSet<string> MapChanges = new(StringComparer.Ordinal)
    {
        "DOOR_MAP_CHANGE", "DOOR_MAP_WIPEOUT", "Func_CallField_MapID", "SeqCallField_MapID", "MAP_CHANGE", "MAP_CHANGE_BOAT",
    };

    private static readonly HashSet<string> Messages = new(StringComparer.Ordinal)
    {
        "MsgOpen", "MSG", "Not_Door_Map_Chenage",
    };

    // Calls that do nothing the player would count as getting through: reads, waits and the message window's own.
    private static readonly HashSet<string> Quiet = new(StringComparer.Ordinal)
    {
        "BitGet", "BitOn", "BitOff", "CounterGet", "GetCalendarTime", "GetCalendarDay", "_wait_false_arg0",
        "_wait_false_arg1", "_wait_false_func_arg1", "MsgRequestSelect_Ex", "MsgGetSelectedID",
    };

    /// <summary>Every door script's rows, shared-library functions left out. <paramref name="days"/> gives each flag's
    /// one scheduler day, for a door that both slots refuse until it is on.</summary>
    public static IReadOnlyList<DoorShut> Read(
        IEnumerable<(string Name, IReadOnlyList<SquirrelFunction> Functions)> scripts, IReadOnlySet<string> library,
        IReadOnlyDictionary<int, DoorDate> days)
    {
        ArgumentNullException.ThrowIfNull(scripts);
        ArgumentNullException.ThrowIfNull(library);
        ArgumentNullException.ThrowIfNull(days);
        var rows = new List<DoorShut>();
        foreach (var (name, functions) in scripts.Where(s => s.Name.StartsWith("door/", StringComparison.Ordinal)))
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var f in functions)
            {
                if (f.Name is { } function && !library.Contains(function) && seen.Add(function))
                {
                    rows.AddRange(Of(name, f, days));
                }
            }
        }
        return rows;
    }

    /// <summary>One door function's rows.</summary>
    public static IReadOnlyList<DoorShut> Of(string script, SquirrelFunction function, IReadOnlyDictionary<int, DoorDate> days)
    {
        ArgumentNullException.ThrowIfNull(function);
        ArgumentNullException.ThrowIfNull(days);
        var rows = new List<DoorShut>();
        foreach (var slot in Played)
        {
            var paths = Explore(function, slot, new Dictionary<int, bool>());
            if (paths is null)
            {
                return [];
            }
            var sets = paths.Where(p => p.Outcome == DoorOutcome.Refuses)
                .Select(p => p.Flags).DistinctBy(Key).OrderBy(Key, StringComparer.Ordinal);
            foreach (var flags in sets)
            {
                if (!All(function, slot, flags, DoorOutcome.Refuses))
                {
                    continue;
                }
                var on = flags.Where(f => f.Value).Select(f => f.Key).Order().ToArray();
                var off = flags.Where(f => !f.Value).Select(f => f.Key).Order().ToArray();
                var other = Played.First(s => s != slot);
                if (All(function, other, flags, DoorOutcome.Opens))
                {
                    rows.Add(new(script, function.Name!, CalendarSlots.Name(slot), on, off, CalendarSlots.Name(other)));
                    continue;
                }
                foreach (var flag in off.OrderBy(f => days.TryGetValue(f, out var d) ? (d.Month, d.Day) : default))
                {
                    var turned = new Dictionary<int, bool>(flags) { [flag] = true };
                    if (days.TryGetValue(flag, out var date) && Played.All(s => All(function, s, turned, DoorOutcome.Opens)))
                    {
                        rows.Add(new(script, function.Name!, CalendarSlots.Name(slot), on, off, null, date));
                        break;
                    }
                }
            }
        }
        return rows;
    }

    private static string Key(IReadOnlyDictionary<int, bool> flags) =>
        string.Join(",", flags.OrderBy(f => f.Key).Select(f => $"{f.Key}={(f.Value ? 1 : 0)}"));

    private static bool All(SquirrelFunction function, int slot, IReadOnlyDictionary<int, bool> flags, DoorOutcome outcome) =>
        Explore(function, slot, flags) is { Count: > 0 } paths && paths.All(p => p.Outcome == outcome);

    private sealed record Path(DoorOutcome Outcome, IReadOnlyDictionary<int, bool> Flags);

    private sealed class State
    {
        public int At;
        public int Steps;
        public bool Message;
        public bool Map;
        public bool Else;
        public Dictionary<byte, object?> Registers = [];
        public Dictionary<int, bool> Assumed = [];
        public Dictionary<int, bool> Now = [];

        public State Fork() => new()
        {
            At = At,
            Steps = Steps,
            Message = Message,
            Map = Map,
            Else = Else,
            Registers = new(Registers),
            Assumed = new(Assumed),
            Now = new(Now),
        };

        public DoorOutcome Outcome =>
            Map ? DoorOutcome.Opens : Message && !Else ? DoorOutcome.Refuses : DoorOutcome.Other;
    }

    // A closure register's callee name.
    private sealed record Callee(string Name);

    // Every path's end with the slot fixed and the flags given held; null when there are too many to walk.
    private static List<Path>? Explore(SquirrelFunction function, int slot, IReadOnlyDictionary<int, bool> held)
    {
        var ends = new List<Path>();
        var open = new Stack<State>();
        open.Push(new State { Assumed = new(held), Now = new(held) });
        while (open.TryPop(out var state))
        {
            if (ends.Count + open.Count >= MaxPaths)
            {
                return null;
            }
            if (Walk(function, slot, state, open) is { } end)
            {
                ends.Add(end);
            }
        }
        return ends;
    }

    // Runs one path to its end, pushing the other side of each split onto open; null when this path only split.
    private static Path? Walk(SquirrelFunction function, int slot, State s, Stack<State> open)
    {
        var code = function.Code;
        var regs = s.Registers;
        while (s.At < code.Count)
        {
            if (++s.Steps > MaxSteps)
            {
                return new(DoorOutcome.Other, s.Assumed);
            }
            var ins = code[s.At++];
            switch (ins.Op)
            {
                case ScriptSteps.PrepCallK:
                    regs[ins.Arg0] = Constant(function, ins.Arg1) is string name ? new Callee(name) : null;
                    break;
                case ScriptSteps.Call:
                case ScriptSteps.TailCall:
                    var callee = (regs.GetValueOrDefault((byte)ins.Arg1) as Callee)?.Name;
                    var argument = ins.Arg3 >= 2 ? regs.GetValueOrDefault((byte)(ins.Arg2 + 1)) : null;
                    regs.Remove(ins.Arg0);
                    if (callee is null)
                    {
                        s.Else = true;
                        break;
                    }
                    s.Map |= MapChanges.Contains(callee);
                    s.Message |= Messages.Contains(callee);
                    s.Else |= !Quiet.Contains(callee) && !Messages.Contains(callee) && !MapChanges.Contains(callee);
                    if (callee == "GetCalendarTime")
                    {
                        regs[ins.Arg0] = (long)slot;
                    }
                    else if (callee is "BitOn" or "BitOff" && argument is long set)
                    {
                        s.Now[(int)set] = callee == "BitOn";
                    }
                    else if (callee == "BitGet" && argument is long flag)
                    {
                        if (!s.Now.TryGetValue((int)flag, out var on))
                        {
                            var other = s.Fork();
                            other.Assumed[(int)flag] = other.Now[(int)flag] = true;
                            other.Registers[ins.Arg0] = 1L;
                            open.Push(other);
                            s.Assumed[(int)flag] = s.Now[(int)flag] = on = false;
                        }
                        regs[ins.Arg0] = on ? 1L : 0L;
                    }
                    break;
                case ScriptSteps.LoadInt:
                    regs[ins.Arg0] = (long)ins.Arg1;
                    break;
                case CalendarConditions.LoadBool:
                    regs[ins.Arg0] = ins.Arg1 != 0 ? 1L : 0L;
                    break;
                case ScriptSteps.Load:
                    regs[ins.Arg0] = Constant(function, ins.Arg1);
                    break;
                case CalendarConditions.DLoad:
                    regs[ins.Arg0] = Constant(function, ins.Arg1);
                    regs[ins.Arg2] = Constant(function, ins.Arg3);
                    break;
                case CalendarConditions.Move:
                    regs[ins.Arg0] = regs.GetValueOrDefault((byte)ins.Arg1);
                    break;
                case CalendarConditions.DMove:
                    regs[ins.Arg0] = regs.GetValueOrDefault((byte)ins.Arg1);
                    regs[ins.Arg2] = regs.GetValueOrDefault(ins.Arg3);
                    break;
                case LoadNulls:
                    for (var i = 0; i < ins.Arg1; i++)
                    {
                        regs.Remove((byte)(ins.Arg0 + i));
                    }
                    break;
                case ScriptSteps.Eq:
                case ScriptSteps.Ne:
                    var left = regs.GetValueOrDefault(ins.Arg2);
                    var right = ins.Arg3 != 0 ? Constant(function, ins.Arg1) : regs.GetValueOrDefault((byte)ins.Arg1);
                    regs[ins.Arg0] = left is long a && right is long b
                        ? (a == b) == (ins.Op == ScriptSteps.Eq) ? 1L : 0L
                        : null;
                    break;
                case ScriptSteps.Not:
                    regs[ins.Arg0] = regs.GetValueOrDefault((byte)ins.Arg1) is long v ? v == 0 ? 1L : 0L : null;
                    break;
                case ScriptSteps.And:
                case ScriptSteps.Or:
                case ScriptSteps.Jz:
                    // And and Or keep the value in their target when they jump; Jz only jumps on false.
                    var at = ins.Op == ScriptSteps.Jz ? ins.Arg0 : ins.Arg2;
                    var jumpsOn = ins.Op == ScriptSteps.Or;
                    if (regs.GetValueOrDefault(at) is long known)
                    {
                        if ((known != 0) == jumpsOn)
                        {
                            Jump(s, ins);
                        }
                        break;
                    }
                    var jumped = s.Fork();
                    jumped.Registers[at] = jumpsOn ? 1L : 0L;
                    Jump(jumped, ins);
                    open.Push(jumped);
                    regs[at] = jumpsOn ? 0L : 1L;
                    break;
                case CalendarConditions.JCmp:
                    var taken = s.Fork();
                    taken.At += ins.Arg1;
                    open.Push(taken);
                    break;
                case ScriptSteps.Jmp:
                    s.At += ins.Arg1;
                    if (s.At < 0)
                    {
                        return new(DoorOutcome.Other, s.Assumed);
                    }
                    break;
                case ScriptSteps.Return:
                    return new(s.Outcome, s.Assumed);
                default:
                    regs.Remove(ins.Arg0);
                    break;
            }
        }
        return new(s.Outcome, s.Assumed);
    }

    private static void Jump(State s, SquirrelInstruction ins)
    {
        if (ins.Op != ScriptSteps.Jz)
        {
            s.Registers[ins.Arg0] = s.Registers.GetValueOrDefault(ins.Arg2);
        }
        s.At = Math.Max(0, s.At + ins.Arg1);
    }

    private static object? Constant(SquirrelFunction function, int index) =>
        index >= 0 && index < function.Constants.Count ? function.Constants[index] : null;
}
