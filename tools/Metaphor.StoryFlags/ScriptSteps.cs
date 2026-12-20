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

    /// <summary><c>SeqCallCalendar()</c>: the calendar moves to its next slot, whose scheduler function runs (#1870).
    /// </summary>
    Calendar,

    /// <summary>A call that asks the player to choose (<see cref="ScriptSteps.ChoiceCalls"/>); not an effect.</summary>
    Choice,

    /// <summary>A map load (<see cref="ScriptSteps.IsMapLoad"/>) with two integer constants, the map and the arrival
    /// position, in <see cref="ScriptStep.Load"/> (#2377); not an effect of its own.</summary>
    MapLoad,
}

/// <summary>A flag call whose flag a static read can't name: the call (<c>BitOn</c>, <c>BitOff</c>, <c>BitGet</c>),
/// its instruction, and <see cref="Parameter"/> when the flag is the function's own parameter of that number (1 is the
/// first after <c>this</c>), else 0 (#1870). <see cref="Via"/> names the helper whose parameter it passes, for a call
/// to one.</summary>
public readonly record struct UnknownFlag(string Call, int At, int Parameter = 0, string? Via = null);

/// <summary>One step of a function, at instruction <see cref="At"/>. A test's <see cref="On"/> is true when the flag
/// must be on, false when off, null when the script uses the value some other way; <see cref="Target"/> is a jump's
/// instruction index. <see cref="Register"/> is, for a test, the register its condition ends in (the comparison's or
/// the negation's result, or the call's), and for a conditional jump the register it tests.</summary>
public readonly record struct ScriptStep(
    int At, StepKind Kind, int Flag = 0, bool? On = null, string? Scene = null, int Target = 0, byte Register = 0)
{
    /// <summary>For a test, whether its condition is one side of an <c>&amp;&amp;</c> the compiler joined with
    /// <c>_OP_AND</c> and <c>_OP_MOVE</c>: the other side may be no flag test, so the test alone isn't the whole
    /// condition (#2326).</summary>
    public bool Joined { get; init; }

    /// <summary>For a <see cref="StepKind.MapLoad"/>, the map and arrival position it loads (#2377).</summary>
    public MapCall? Load { get; init; }
}

/// <summary>Turns a function's instructions into the steps the story order needs, using Squirrel 3's opcode numbers
/// and operand meanings (docs/raw-sources/squirrel-3-opcodes-2026-12-05.md).</summary>
public static partial class ScriptSteps
{
    /// <summary>The opcodes this reads, from <c>sqopcodes.h</c>.</summary>
    public const byte Load = 0x01, LoadInt = 0x02, TailCall = 0x05, Call = 0x06, PrepCallK = 0x08, Eq = 0x0f, Ne = 0x10,
        Return = 0x17, Jmp = 0x1c, Jz = 0x1e, And = 0x2b, Or = 0x2c, Not = 0x2e;

    private const int ArgumentWindow = 8;

    /// <summary>How far <see cref="Paired"/> looks for a call: far enough for a call with nested calls in its
    /// arguments.</summary>
    public const int PairWindow = 64;

    /// <summary>A scene id: a letter, two digits, then two groups of three digits, an optional <c>m</c> (a movie).
    /// </summary>
    [GeneratedRegex("^[a-z][0-9]{2}_[0-9]{3}_[0-9]{3}m?$", RegexOptions.CultureInvariant)]
    public static partial Regex SceneId();

    /// <summary>The calls that ask the player to choose, from the script inventory
    /// (docs/findings/script-inventory-for-the-flag-graph-static.md).</summary>
    public static readonly IReadOnlySet<string> ChoiceCalls = new HashSet<string>(StringComparer.Ordinal)
    {
        "MsgRequestSelect_Ex", "MsgGetSelectedID",
    };

    /// <summary>Whether <paramref name="name"/> loads a map: the names <see cref="HelperMapCalls.Loaders"/> lists and any
    /// starting <c>DNG_G_callfield</c>, the wrappers' family, as <c>HelperMapCalls</c> reads them
    /// (docs/findings/field-geometry-script-exits-static.md). Map 568's entry script loads map 566 with
    /// <c>DNG_G_callfield_areachange_eventend(566, 0)</c> (game build 548ddc95, #2377).</summary>
    public static bool IsMapLoad(string name) =>
        HelperMapCalls.Loaders.Contains(name) || name.StartsWith("DNG_G_callfield", StringComparison.Ordinal);

    /// <summary>The function's steps in instruction order. Flag calls whose flag isn't an integer constant (a
    /// variable) are counted in <paramref name="unresolved"/> and left out.</summary>
    public static IReadOnlyList<ScriptStep> Read(SquirrelFunction function, ref int unresolved) =>
        Read(function, null, null, ref unresolved);

    /// <summary>As <see cref="Read(SquirrelFunction, ref int)"/>, and a flag held in a register is followed through
    /// the function (<see cref="RegisterValues"/>); a call to one of <paramref name="helpers"/> (functions of the same
    /// script) takes the flags it sets with constants or with the arguments it is given (#1870). Flag calls still
    /// unnamed go to <paramref name="unknowns"/> as well as the count.</summary>
    public static IReadOnlyList<ScriptStep> Read(SquirrelFunction function, IReadOnlyDictionary<string, FlagHelper>? helpers,
        List<UnknownFlag>? unknowns, ref int unresolved)
    {
        ArgumentNullException.ThrowIfNull(function);
        var code = function.Code;
        var steps = new List<ScriptStep>();
        RegisterValues? values = null;
        RegisterValues Values() => values ??= RegisterValues.Of(function);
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
            // The first call a few instructions on, as the story order has always read it; else the call that uses the
            // closure this loads (a call with another call in its arguments).
            if (Constant(function, ins.Arg1) is not string called || (FindCall(code, i) ?? Paired(code, i)) is not { } call)
            {
                continue;
            }
            switch (called)
            {
                case "BitGet" or "BitOn" or "BitOff":
                    if (call - i == 2 && code[i + 1].Op == LoadInt)
                    {
                        steps.Add(FlagStep(code, i, call, called, code[i + 1].Arg1, polarity: true));
                        continue;
                    }
                    var paired = Paired(code, i);
                    var value = paired is { } c && code[c].Arg3 == 2
                        ? Values().At(c, code[c].Arg2 + 1)
                        : RegisterValue.Unknown;
                    if (!value.IsConstant)
                    {
                        unresolved++;
                        unknowns?.Add(new(called, i, value.Parameter));
                        continue;
                    }
                    // A test of one of several flags is no guard on any one of them.
                    steps.AddRange(value.Constants.Select(f =>
                        FlagStep(code, i, paired!.Value, called, f, polarity: value.Constants.Length == 1)));
                    break;
                case "SeqCallCalendar":
                    steps.Add(new(i, StepKind.Calendar));
                    break;
                case var choice when ChoiceCalls.Contains(choice):
                    steps.Add(new(i, StepKind.Choice));
                    break;
                case var helper when helpers is not null && helpers.TryGetValue(helper, out var effects):
                    steps.AddRange(effects.Fixed.Select(s => s with { At = i }));
                    if (effects.ByParameter.Count > 0)
                    {
                        var site = Paired(code, i);
                        foreach (var (flagCall, parameter, returned) in effects.ByParameter)
                        {
                            var passed = site is { } s && parameter < code[s].Arg3
                                ? Values().At(s, code[s].Arg2 + parameter)
                                : RegisterValue.Unknown;
                            if (!passed.IsConstant)
                            {
                                unresolved++;
                                unknowns?.Add(new(flagCall, i, passed.Parameter, helper));
                                continue;
                            }
                            steps.AddRange(passed.Constants.Select(f =>
                                FlagStep(code, i, site!.Value, flagCall, f, returned && passed.Constants.Length == 1)));
                        }
                    }
                    steps.AddRange(Scenes(function, i, call));
                    break;
                case var loader when IsMapLoad(loader):
                    // loader(map, position) with both integer constants, as SquirrelMapCalls reads a map call.
                    if (call - i == 3 && code[i + 1].Op == LoadInt && code[i + 2].Op == LoadInt)
                    {
                        steps.Add(new(i, StepKind.MapLoad) { Load = new(code[i + 1].Arg1, code[i + 2].Arg1) });
                    }
                    break;
                default:
                    steps.AddRange(Scenes(function, i, call));
                    break;
            }
        }
        return steps;
    }

    // The scene ids loaded as arguments between the PREPCALLK at `at` and its call.
    private static IEnumerable<ScriptStep> Scenes(SquirrelFunction function, int at, int call)
    {
        var code = function.Code;
        for (var j = at + 1; j < call; j++)
        {
            if (code[j].Op == Load && Constant(function, code[j].Arg1) is string text && SceneId().IsMatch(text))
            {
                yield return new(at, StepKind.Scene, Scene: text);
            }
        }
    }

    // A set, clear or test of `flag` by the PREPCALLK at `at` and its call; a test's polarity is read from how the call's
    // result is used when `polarity`, else unknown.
    private static ScriptStep FlagStep(IReadOnlyList<SquirrelInstruction> code, int at, int call, string called, int flag,
        bool polarity)
    {
        var (on, register, joined) = polarity ? Polarity(code, call) : (null, code[call].Arg0, false);
        return called switch
        {
            "BitOn" => new(at, StepKind.Set, flag),
            "BitOff" => new(at, StepKind.Clear, flag),
            _ => new(at, StepKind.Test, flag, on, Register: register) { Joined = joined },
        };
    }

    /// <summary>The CALL or TAILCALL that calls the closure the PREPCALLK at <paramref name="at"/> loads: the first
    /// whose <c>arg1</c> is that register, before another instruction loads a closure into it; null within
    /// <see cref="PairWindow"/> instructions.</summary>
    public static int? Paired(IReadOnlyList<SquirrelInstruction> code, int at)
    {
        ArgumentNullException.ThrowIfNull(code);
        var closure = code[at].Arg0;
        for (var j = at + 1; j < Math.Min(code.Count, at + 1 + PairWindow); j++)
        {
            if (code[j].Op is Call or TailCall && code[j].Arg1 == closure)
            {
                return j;
            }
            if (code[j].Op == PrepCallK && code[j].Arg0 == closure)
            {
                return null;
            }
        }
        return null;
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
    // has a null polarity. A condition whose result MOVEs then copy ends in the last MOVE's target: the compiler writes
    // the right side of an `&&` so, into the register the jump reads (#2326). `Joined`: the condition is a side of an
    // `&&` (an AND reads it, or it was moved so).
    private static (bool? On, byte Register, bool Joined) Polarity(IReadOnlyList<SquirrelInstruction> code, int call)
    {
        var (on, register, at) = Used(code, call);
        if (on is null)
        {
            return (on, register, false);
        }
        var joined = at + 1 < code.Count && code[at + 1].Op == And && code[at + 1].Arg2 == register;
        while (at + 1 < code.Count && code[at + 1].Op == RegisterValues.Move && code[at + 1].Arg1 == register)
        {
            at++;
            register = code[at].Arg0;
            joined = true;
        }
        return (on, register, joined);
    }

    // Polarity's reading before a MOVE, with the instruction the condition's register is written at.
    private static (bool? On, byte Register, int At) Used(IReadOnlyList<SquirrelInstruction> code, int call)
    {
        var result = code[call].Arg0;
        if (call + 1 >= code.Count)
        {
            return (null, result, call);
        }
        var next = code[call + 1];
        switch (next.Op)
        {
            case Jz when next.Arg0 == result:
            case And when next.Arg2 == result:
            case Or when next.Arg2 == result:
                return (true, result, call);
            case Not when next.Arg1 == result:
                return (false, next.Arg0, call + 1);
            case LoadInt when call + 2 < code.Count:
                var compare = code[call + 2];
                var loaded = next.Arg0;
                var operands = compare.Arg3 == 0 &&
                    ((compare.Arg1 == loaded && compare.Arg2 == result) || (compare.Arg1 == result && compare.Arg2 == loaded));
                if (!operands || (compare.Op != Eq && compare.Op != Ne) || next.Arg1 is not (0 or 1))
                {
                    return (null, result, call);
                }
                return ((next.Arg1 == 1) == (compare.Op == Eq), compare.Arg0, call + 2);
            default:
                return (null, result, call);
        }
    }

    private static object? Constant(SquirrelFunction function, int index) =>
        index >= 0 && index < function.Constants.Count ? function.Constants[index] : null;
}
