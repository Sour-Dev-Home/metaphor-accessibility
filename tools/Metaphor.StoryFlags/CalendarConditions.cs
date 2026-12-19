using System.Globalization;
using Metaphor.Features.Field;

namespace Metaphor.StoryFlags;

/// <summary>One condition of a script function that tests the calendar (#2190): the conditional jump (<c>JZ</c>) at
/// <see cref="At"/> that ends it (or the <c>JCMP</c>, whose range test is the last, written <c>a range test</c>), its
/// tests in order (<c>time == yoru</c>, <c>weekday == 2</c>, <c>0x1174 on</c>, <c>not (time == hiru)</c>), and whether
/// an <c>||</c> joins at least two of them (<see cref="Any"/>; which ones isn't read), else all must hold.</summary>
public sealed record CalendarClause(int At, IReadOnlyList<string> Tests, bool Any);

/// <summary>A call with its arguments as far as a straight read knows them: an integer or string constant each, null
/// for anything else.</summary>
public sealed record ArgumentCall(int At, string Name, IReadOnlyList<object?> Arguments);

/// <summary>Reads the conditions of a compiled Squirrel function that test the calendar's time slot, weekday, month,
/// day, holiday or weather, with the story flags tested beside them (#2190). A straight read with Squirrel 3's opcode
/// meanings (docs/raw-sources/squirrel-3-opcodes-2026-12-05.md): registers hold what the last <c>LOADINT</c>,
/// <c>LOADBOOL</c>, <c>MOVE</c> or call put there, an <c>EQ</c> or <c>NE</c> of a getter's result with a constant is a
/// test, and the tests since the last jump or return make up the condition the next <c>JZ</c> takes. Jumps are not
/// followed, so a test whose value comes from another path is missed.</summary>
public static class CalendarConditions
{
    /// <summary><c>LOADBOOL</c>, <c>DMOVE</c> and <c>JCMP</c>, from <c>sqopcodes.h</c>
    /// (docs/raw-sources/squirrel-3-loadbool-dmove-cmp-2026-12-18.md).</summary>
    public const byte DLoad = 0x04, LoadBool = 0x1a, DMove = 0x1b, JCmp = 0x1d;

    /// <summary><c>MOVE</c>, from <c>sqopcodes.h</c>.</summary>
    public const byte Move = 0x0a;

    /// <summary>The script getters a calendar test reads, by the name the test uses
    /// (docs/raw-sources/squirrel-script-functions-all-2026-11-16.md).</summary>
    public static readonly IReadOnlyDictionary<string, string> Getters = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["GetCalendarTime"] = "time",
        ["GetCalendarDow"] = "weekday",
        ["GetMonth"] = "month",
        ["GetDay"] = "day",
        ["IsCalendarHoliday"] = "holiday",
        ["IsCalendarBadWeather"] = "bad weather",
        ["GetCalendarWeather"] = "weather",
    };

    private const string FlagGetter = "BitGet";

    // The getters that answer yes or no.
    private static readonly HashSet<string> Booleans = new(StringComparer.Ordinal) { "holiday", "bad weather" };

    /// <summary>The function's conditions that test the calendar, in instruction order.</summary>
    public static IReadOnlyList<CalendarClause> Read(SquirrelFunction function)
    {
        ArgumentNullException.ThrowIfNull(function);
        var clauses = new List<CalendarClause>();
        var regs = new Dictionary<byte, Held>();
        var closures = new Dictionary<byte, string>();
        var tests = new List<(string Text, bool Calendar)>();
        var any = false;
        var code = function.Code;
        for (var i = 0; i < code.Count; i++)
        {
            var ins = code[i];
            switch (ins.Op)
            {
                case ScriptSteps.PrepCallK:
                    regs.Remove(ins.Arg0);
                    if (Constant(function, ins.Arg1) is string name)
                    {
                        closures[ins.Arg0] = name;
                    }
                    break;
                case ScriptSteps.Call:
                    regs.Remove(ins.Arg0);
                    if (closures.Remove((byte)ins.Arg1, out var callee) && (Getters.ContainsKey(callee) || callee == FlagGetter))
                    {
                        var argument = ins.Arg3 == 2 && regs.TryGetValue((byte)(ins.Arg2 + 1), out var a) ? a.Constant : null;
                        regs[ins.Arg0] = new(null, callee, argument, null);
                    }
                    break;
                case ScriptSteps.LoadInt:
                case LoadBool:
                    regs[ins.Arg0] = new(ins.Arg1, null, null, null);
                    break;
                case Move:
                    Copy(regs, ins.Arg0, (byte)ins.Arg1);
                    break;
                case DMove:
                    Copy(regs, ins.Arg0, (byte)ins.Arg1);
                    Copy(regs, ins.Arg2, ins.Arg3);
                    break;
                case DLoad:
                    regs.Remove(ins.Arg0);
                    regs.Remove(ins.Arg2);
                    break;
                case ScriptSteps.Eq:
                case ScriptSteps.Ne:
                    var left = regs.GetValueOrDefault(ins.Arg2);
                    var right = ins.Arg3 != 0
                        ? new Held(Constant(function, ins.Arg1) is long k ? (int)k : null, null, null, null)
                        : regs.GetValueOrDefault((byte)ins.Arg1);
                    regs.Remove(ins.Arg0);
                    if ((Test(left, right, ins.Op == ScriptSteps.Eq) ?? Test(right, left, ins.Op == ScriptSteps.Eq)) is { } t)
                    {
                        tests.Add(t);
                        regs[ins.Arg0] = new(null, null, null, t.Text);
                    }
                    break;
                case ScriptSteps.Not:
                    var operand = regs.GetValueOrDefault((byte)ins.Arg1);
                    regs.Remove(ins.Arg0);
                    if (operand is { Source: not null, Test: null })
                    {
                        var negated = Bare(operand, on: false);
                        tests.Add(negated);
                        regs[ins.Arg0] = new(null, null, null, negated.Text);
                    }
                    else if (operand.Test is { } inner && tests.FindLastIndex(t => t.Text == inner) is var at and >= 0)
                    {
                        // `!(a == b)`: the comparison's test turned round in place.
                        tests[at] = ($"not ({inner})", tests[at].Calendar);
                        regs[ins.Arg0] = new(null, null, null, tests[at].Text);
                    }
                    break;
                case ScriptSteps.And:
                    break;
                case ScriptSteps.Or:
                    any = true;
                    break;
                case ScriptSteps.Jz:
                    if (regs.GetValueOrDefault(ins.Arg0) is { Source: not null, Test: null } bare)
                    {
                        tests.Add(Bare(bare, on: true));
                    }
                    if (tests.Any(t => t.Calendar))
                    {
                        clauses.Add(new(i, [.. tests.Select(t => t.Text)], any));
                    }
                    tests.Clear();
                    any = false;
                    break;
                case JCmp:
                    // A jump on `<`, `>` or their kin, read no further: the condition so far, then the range test.
                    if (tests.Any(t => t.Calendar))
                    {
                        clauses.Add(new(i, [.. tests.Select(t => t.Text), "a range test"], any));
                    }
                    tests.Clear();
                    any = false;
                    break;
                case ScriptSteps.Jmp:
                case ScriptSteps.Return:
                    tests.Clear();
                    any = false;
                    break;
                default:
                    regs.Remove(ins.Arg0);
                    break;
            }
        }
        return clauses;
    }

    /// <summary>The function's calls by constant name, each with its arguments where a constant was loaded straight into
    /// the argument's register (<c>Func_CallField_MapID(1, 21)</c>).</summary>
    public static IReadOnlyList<ArgumentCall> Calls(SquirrelFunction function)
    {
        ArgumentNullException.ThrowIfNull(function);
        var calls = new List<ArgumentCall>();
        var regs = new Dictionary<byte, object?>();
        var closures = new Dictionary<byte, string>();
        var code = function.Code;
        for (var i = 0; i < code.Count; i++)
        {
            var ins = code[i];
            switch (ins.Op)
            {
                case ScriptSteps.PrepCallK:
                    regs.Remove(ins.Arg0);
                    if (Constant(function, ins.Arg1) is string name)
                    {
                        closures[ins.Arg0] = name;
                    }
                    break;
                case ScriptSteps.Call:
                case ScriptSteps.TailCall:
                    if (closures.Remove((byte)ins.Arg1, out var callee))
                    {
                        var args = Enumerable.Range(1, Math.Max(0, ins.Arg3 - 1))
                            .Select(k => regs.GetValueOrDefault((byte)(ins.Arg2 + k))).ToList();
                        calls.Add(new(i, callee, args));
                    }
                    regs.Remove(ins.Arg0);
                    break;
                case ScriptSteps.LoadInt:
                    regs[ins.Arg0] = ins.Arg1;
                    break;
                case ScriptSteps.Load:
                    regs[ins.Arg0] = Literal(function, ins.Arg1);
                    break;
                case DLoad:
                    regs[ins.Arg0] = Literal(function, ins.Arg1);
                    regs[ins.Arg2] = Literal(function, ins.Arg3);
                    break;
                case DMove:
                    regs[ins.Arg0] = regs.GetValueOrDefault((byte)ins.Arg1);
                    regs[ins.Arg2] = regs.GetValueOrDefault(ins.Arg3);
                    break;
                case ScriptSteps.Jz:
                case ScriptSteps.Jmp:
                    break;
                default:
                    regs.Remove(ins.Arg0);
                    break;
            }
        }
        return calls;
    }

    private static void Copy(Dictionary<byte, Held> regs, byte to, byte from)
    {
        if (regs.TryGetValue(from, out var held))
        {
            regs[to] = held;
        }
        else
        {
            regs.Remove(to);
        }
    }

    // What a register holds: an integer constant, a getter's result (with its one constant argument), or a test's
    // result.
    private readonly record struct Held(int? Constant, string? Source, int? Argument, string? Test);

    private static (string Text, bool Calendar)? Test(Held source, Held constant, bool equal)
    {
        if (source.Source is null || constant.Constant is not { } value)
        {
            return null;
        }
        if (source.Source == FlagGetter)
        {
            if (source.Argument is not { } flag)
            {
                return null;
            }
            var on = (value != 0) == equal;
            return ($"0x{flag.ToString("x", CultureInfo.InvariantCulture)} {(on ? "on" : "off")}", false);
        }
        var what = Getters[source.Source];
        if (Booleans.Contains(what))
        {
            return ((value != 0) == equal ? what : $"not {what}", true);
        }
        var shown = what == "time" ? CalendarSlots.Name(value) : value.ToString(CultureInfo.InvariantCulture);
        return ($"{what} {(equal ? "==" : "!=")} {shown}", true);
    }

    // A getter's result taken as true or false by itself: `if (IsCalendarHoliday())`, `if (!BitGet(0x10))`.
    private static (string Text, bool Calendar) Bare(Held held, bool on)
    {
        if (held.Source == FlagGetter)
        {
            var flag = held.Argument is { } f ? $"0x{f.ToString("x", CultureInfo.InvariantCulture)}" : "a flag";
            return ($"{flag} {(on ? "on" : "off")}", false);
        }
        var what = Getters[held.Source!];
        return (on ? what : $"not {what}", true);
    }

    // A string or integer literal (a LOAD's or DLOAD's), else null.
    private static object? Literal(SquirrelFunction function, int index) => Constant(function, index) switch
    {
        string text => text,
        long n and >= int.MinValue and <= int.MaxValue => (int)n,
        _ => null,
    };

    private static object? Constant(SquirrelFunction function, int index) =>
        index >= 0 && index < function.Constants.Count ? function.Constants[index] : null;
}
