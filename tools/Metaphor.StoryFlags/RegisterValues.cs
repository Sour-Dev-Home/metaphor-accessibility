using System.Collections.Immutable;
using Metaphor.Features.Field;

namespace Metaphor.StoryFlags;

/// <summary>What a register holds at an instruction, as far as a static read knows: one of a few integer constants,
/// the function's parameter <see cref="Parameter"/> unchanged (1 is the first after <c>this</c>), or unknown.</summary>
public readonly record struct RegisterValue(ImmutableArray<int> Constants, int Parameter)
{
    /// <summary>Nothing known.</summary>
    public static RegisterValue Unknown => default;

    /// <summary>Whether it is one of <see cref="Constants"/>.</summary>
    public bool IsConstant => !Constants.IsDefaultOrEmpty;

    /// <summary>Whether it is the parameter <see cref="Parameter"/> as the function was called with it.</summary>
    public bool IsParameter => Parameter > 0;

    /// <summary>One constant.</summary>
    public static RegisterValue Of(int constant) => new([constant], 0);

    /// <summary>The parameter <paramref name="index"/>.</summary>
    public static RegisterValue OfParameter(int index) => new(default, index);

    /// <summary>Either value, where two paths meet: the union of the constants (unknown past
    /// <see cref="RegisterValues.MaxConstants"/>), the parameter when both are it, else unknown.</summary>
    public RegisterValue Join(RegisterValue other)
    {
        if (IsParameter && other.Parameter == Parameter)
        {
            return this;
        }
        if (!IsConstant || !other.IsConstant)
        {
            return Unknown;
        }
        var union = Constants.Union(other.Constants).Order().ToImmutableArray();
        return union.Length > RegisterValues.MaxConstants ? Unknown : new(union, 0);
    }

    /// <summary>Whether both say the same.</summary>
    public bool Same(RegisterValue other) =>
        Parameter == other.Parameter && Constants.IsDefaultOrEmpty == other.Constants.IsDefaultOrEmpty &&
        (Constants.IsDefaultOrEmpty || Constants.SequenceEqual(other.Constants));
}

/// <summary>Tracks integer constants and parameters through a function's registers (#1870), over every path its jumps
/// allow, with Squirrel 3's opcode meanings (docs/raw-sources/squirrel-3-opcodes-2026-12-05.md and
/// docs/raw-sources/squirrel-3-register-writes-2026-12-09.md). Only <c>LOADINT</c>, <c>MOVE</c> and <c>DMOVE</c> carry
/// a value; every other register an instruction may write becomes unknown, so a value is never guessed.</summary>
public sealed class RegisterValues
{
    /// <summary>The most constants one register may hold before it counts as unknown.</summary>
    public const int MaxConstants = 4;

    /// <summary>Opcodes from <c>sqopcodes.h</c> beyond <see cref="ScriptSteps"/>' own.</summary>
    public const byte DLoad = 0x04, PrepCall = 0x07, Move = 0x0a, LoadNulls = 0x18, DMove = 0x1b, Jcmp = 0x1d,
        Incl = 0x25, Pincl = 0x27, Closure = 0x30, Foreach = 0x33, PostForeach = 0x34, PushTrap = 0x37, Throw = 0x39;

    private readonly Dictionary<int, RegisterValue>?[] before;

    private RegisterValues(Dictionary<int, RegisterValue>?[] before) => this.before = before;

    /// <summary>Runs the tracking over <paramref name="function"/>.</summary>
    public static RegisterValues Of(SquirrelFunction function)
    {
        ArgumentNullException.ThrowIfNull(function);
        var code = function.Code;
        var before = new Dictionary<int, RegisterValue>?[code.Count];
        if (code.Count == 0)
        {
            return new(before);
        }
        before[0] = Enumerable.Range(1, Math.Max(0, function.Parameters - 1))
            .ToDictionary(r => r, RegisterValue.OfParameter);
        var closures = code.Any(i => i.Op == Closure);
        var queue = new Queue<int>([0]);
        var queued = new bool[code.Count];
        queued[0] = true;
        while (queue.TryDequeue(out var at))
        {
            queued[at] = false;
            var after = Step(code[at], new(before[at]!), closures);
            foreach (var next in Next(code, at))
            {
                // A trap's handler may be reached from anywhere in its body, so nothing is known there.
                var incoming = code[at].Op == PushTrap && next != at + 1 ? new Dictionary<int, RegisterValue>() : after;
                if (Merge(ref before[next], incoming) && !queued[next])
                {
                    queued[next] = true;
                    queue.Enqueue(next);
                }
            }
        }
        return new(before);
    }

    /// <summary>What register <paramref name="register"/> holds just before instruction <paramref name="at"/>;
    /// unknown at an instruction no path reaches.</summary>
    public RegisterValue At(int at, int register) =>
        at >= 0 && at < before.Length && before[at] is { } state && state.TryGetValue(register, out var value)
            ? value
            : RegisterValue.Unknown;

    // The instructions that may run after the one at `at`.
    private static IEnumerable<int> Next(IReadOnlyList<SquirrelInstruction> code, int at)
    {
        var ins = code[at];
        var jump = at + 1 + ins.Arg1;
        IEnumerable<int> targets = ins.Op switch
        {
            ScriptSteps.Return or ScriptSteps.TailCall or Throw => [],
            ScriptSteps.Jmp => [jump],
            ScriptSteps.Jz or Jcmp or ScriptSteps.And or ScriptSteps.Or or PushTrap => [at + 1, jump],
            // FOREACH goes on to the next instruction or the one after it, or jumps out; POSTFOREACH jumps one short.
            Foreach => [at + 1, at + 2, jump],
            PostForeach => [at + 1, jump - 1],
            _ => [at + 1],
        };
        return targets.Where(t => t >= 0 && t < code.Count);
    }

    // The registers after one instruction, from those before it.
    // With `closures`, the function makes a closure, which may write its registers through an outer variable during any
    // call, so a call forgets them all.
    private static Dictionary<int, RegisterValue> Step(SquirrelInstruction ins, Dictionary<int, RegisterValue> state,
        bool closures)
    {
        RegisterValue Read(int r) => state.TryGetValue(r, out var v) ? v : RegisterValue.Unknown;
        void Write(int r, RegisterValue v)
        {
            if (v.IsConstant || v.IsParameter)
            {
                state[r] = v;
            }
            else
            {
                state.Remove(r);
            }
        }
        switch (ins.Op)
        {
            case ScriptSteps.LoadInt:
                Write(ins.Arg0, RegisterValue.Of(ins.Arg1));
                break;
            case Move:
                Write(ins.Arg0, Read(ins.Arg1));
                break;
            case DMove:
                // In order, as sqvm.cpp does: the second copy sees the first's write.
                Write(ins.Arg0, Read(ins.Arg1));
                Write(ins.Arg2, Read(ins.Arg3));
                break;
            case LoadNulls:
                for (int r = ins.Arg0; r < ins.Arg0 + ins.Arg1; r++)
                {
                    state.Remove(r);
                }
                break;
            // A call's frame starts at its argument base, so the callee may overwrite every register from there up.
            case ScriptSteps.Call:
                state.Remove(ins.Arg0);
                foreach (var r in state.Keys.Where(r => closures || r >= ins.Arg2).ToList())
                {
                    state.Remove(r);
                }
                break;
            case ScriptSteps.PrepCallK or PrepCall:
                state.Remove(ins.Arg0);
                state.Remove(ins.Arg3);
                break;
            case DLoad:
                state.Remove(ins.Arg0);
                state.Remove(ins.Arg2);
                break;
            case Foreach:
                state.Remove(ins.Arg0);
                for (int r = ins.Arg2; r <= ins.Arg2 + 2; r++)
                {
                    state.Remove(r);
                }
                break;
            case Incl:
                state.Remove(ins.Arg1);
                break;
            case Pincl:
                state.Remove(ins.Arg0);
                state.Remove(ins.Arg1);
                break;
            default:
                state.Remove(ins.Arg0);
                break;
        }
        return state;
    }

    // Joins `incoming` into the state before an instruction; true when that state changed.
    private static bool Merge(ref Dictionary<int, RegisterValue>? target, Dictionary<int, RegisterValue> incoming)
    {
        if (target is null)
        {
            target = new(incoming);
            return true;
        }
        var changed = false;
        foreach (var (register, value) in target.ToList())
        {
            var joined = incoming.TryGetValue(register, out var other) ? value.Join(other) : RegisterValue.Unknown;
            if (joined.Same(value))
            {
                continue;
            }
            changed = true;
            if (joined.IsConstant || joined.IsParameter)
            {
                target[register] = joined;
            }
            else
            {
                target.Remove(register);
            }
        }
        return changed;
    }
}
