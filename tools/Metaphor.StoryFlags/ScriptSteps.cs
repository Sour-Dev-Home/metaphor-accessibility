using System.Text.RegularExpressions;
using Metaphor.Features.Field;

namespace Metaphor.StoryFlags;

/// <summary>What a step does: tests a story flag, sets or clears one, starts a scene, or jumps.</summary>
public enum StepKind
{
    /// <summary><c>BitGet(flag)</c> used as a condition; <see cref="ScriptStep.On"/> says the polarity.</summary>
    Test,

    /// <summary><c>BitOn(flag)</c>.</summary>
    Set,

    /// <summary><c>BitOff(flag)</c>.</summary>
    Clear,

    /// <summary>A call whose string argument is a scene id, such as <c>SeqCallEvent("e01_004_001")</c>.</summary>
    Scene,

    /// <summary>A conditional jump (<c>JZ</c>): <see cref="ScriptStep.Target"/> is skipped to when the condition is false.</summary>
    JumpIfFalse,

    /// <summary>An unconditional jump (<c>JMP</c>) to <see cref="ScriptStep.Target"/>.</summary>
    Jump,

    /// <summary>A return.</summary>
    Return,

    /// <summary>An <c>||</c> (<c>OR</c>): the condition it is part of is "any of", not "all of".</summary>
    Or,
}

/// <summary>One step of a function, at instruction <see cref="At"/>. A test's <see cref="On"/> is true when the flag
/// must be on, false when off, null when the script uses the value some other way; <see cref="Target"/> is a jump's
/// instruction index. <see cref="Register"/> is, for a test, the register its condition ends in (the comparison's or
/// the negation's result, or the call's), and for a conditional jump the register it tests.</summary>
public readonly record struct ScriptStep(
    int At, StepKind Kind, int Flag = 0, bool? On = null, string? Scene = null, int Target = 0, byte Register = 0);

/// <summary>Turns a function's instructions into the steps the story order needs, using Squirrel 3's opcode numbers
/// and operand meanings (docs/raw-sources/squirrel-3-opcodes-2026-12-05.md).</summary>
public static partial class ScriptSteps
{
    /// <summary>The opcodes this reads, from <c>sqopcodes.h</c>.</summary>
    public const byte Load = 0x01, LoadInt = 0x02, TailCall = 0x05, Call = 0x06, PrepCallK = 0x08, Eq = 0x0f, Ne = 0x10,
        Return = 0x17, Jmp = 0x1c, Jz = 0x1e, And = 0x2b, Or = 0x2c, Not = 0x2e;

    private const int ArgumentWindow = 8;

    /// <summary>A scene id: a letter, two digits, then two groups of three digits, an optional <c>m</c> (a movie).
    /// </summary>
    [GeneratedRegex("^[a-z][0-9]{2}_[0-9]{3}_[0-9]{3}m?$", RegexOptions.CultureInvariant)]
    public static partial Regex SceneId();

    /// <summary>The function's steps in instruction order. Flag calls whose flag isn't an integer constant (a
    /// variable) are counted in <paramref name="unresolved"/> and left out.</summary>
    public static IReadOnlyList<ScriptStep> Read(SquirrelFunction function, ref int unresolved)
    {
        var code = function.Code;
        var steps = new List<ScriptStep>();
        for (var i = 0; i < code.Count; i++)
        {
            var ins = code[i];
            switch (ins.Op)
            {
                case Jz:
                    steps.Add(new(i, StepKind.JumpIfFalse, Target: i + 1 + ins.Arg1, Register: ins.Arg0));
                    continue;
                case Jmp:
                    steps.Add(new(i, StepKind.Jump, Target: i + 1 + ins.Arg1));
                    continue;
                case Or:
                    steps.Add(new(i, StepKind.Or));
                    continue;
                // `return f(...)` compiles to a tail call: the call and the return in one.
                case Return or TailCall:
                    steps.Add(new(i, StepKind.Return));
                    continue;
                case PrepCallK:
                    break;
                default:
                    continue;
            }
            if (Constant(function, ins.Arg1) is not string called || FindCall(code, i) is not { } call)
            {
                continue;
            }
            switch (called)
            {
                case "BitGet" or "BitOn" or "BitOff":
                    if (call - i != 2 || code[i + 1].Op != LoadInt)
                    {
                        unresolved++;
                        continue;
                    }
                    var flag = code[i + 1].Arg1;
                    var (on, register) = Polarity(code, call);
                    steps.Add(called switch
                    {
                        "BitOn" => new(i, StepKind.Set, flag),
                        "BitOff" => new(i, StepKind.Clear, flag),
                        _ => new(i, StepKind.Test, flag, on, Register: register),
                    });
                    break;
                default:
                    for (var j = i + 1; j < call; j++)
                    {
                        if (code[j].Op == Load && Constant(function, code[j].Arg1) is string text && SceneId().IsMatch(text))
                        {
                            steps.Add(new(i, StepKind.Scene, Scene: text));
                        }
                    }
                    break;
            }
        }
        return steps;
    }

    // The call that closes the PREPCALLK at `at`: the first CALL or TAILCALL within a few instructions.
    private static int? FindCall(IReadOnlyList<SquirrelInstruction> code, int at)
    {
        for (var j = at + 1; j < Math.Min(code.Count, at + 1 + ArgumentWindow); j++)
        {
            if (code[j].Op is Call or TailCall)
            {
                return j;
            }
            if (code[j].Op == PrepCallK)
            {
                return null;
            }
        }
        return null;
    }

    // How the result of BitGet, in the CALL's target register, is used: compared with an integer (== or !=), negated,
    // or tested as is by a jump or && / ||; with the register the condition ends in. Anything else (stored, passed on)
    // has a null polarity.
    private static (bool? On, byte Register) Polarity(IReadOnlyList<SquirrelInstruction> code, int call)
    {
        var result = code[call].Arg0;
        if (call + 1 >= code.Count)
        {
            return (null, result);
        }
        var next = code[call + 1];
        switch (next.Op)
        {
            case Jz when next.Arg0 == result:
            case And when next.Arg2 == result:
            case Or when next.Arg2 == result:
                return (true, result);
            case Not when next.Arg1 == result:
                return (false, next.Arg0);
            case LoadInt when call + 2 < code.Count:
                var compare = code[call + 2];
                var loaded = next.Arg0;
                var operands = compare.Arg3 == 0 &&
                    ((compare.Arg1 == loaded && compare.Arg2 == result) || (compare.Arg1 == result && compare.Arg2 == loaded));
                if (!operands || (compare.Op != Eq && compare.Op != Ne) || next.Arg1 is not (0 or 1))
                {
                    return (null, result);
                }
                return ((next.Arg1 == 1) == (compare.Op == Eq), compare.Arg0);
            default:
                return (null, result);
        }
    }

    private static object? Constant(SquirrelFunction function, int index) =>
        index >= 0 && index < function.Constants.Count ? function.Constants[index] : null;
}
