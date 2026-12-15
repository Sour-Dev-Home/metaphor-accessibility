using Metaphor.Features.Field;

namespace Metaphor.ChoiceCatalogue;

/// <summary>A script that names a choice at a call (#1946): the game's script function that puts it up, the script's
/// own function it passes the label through (<see cref="Via"/>, null when it calls the game's function itself), how
/// many scripts call it so, and the first of them by path.</summary>
public sealed record ScriptSite(string Call, string? Via, int Scripts, string First);

/// <summary>What the scripts say of the choices: the sites by choice id, how many scripts hold each choice's label as a
/// constant at no call read (it reaches a call through a variable or a table), how many calls ask for a choice by
/// number (<c>MsgRequestSelectID</c>), which names no label, and the scripts that hold them, by path.</summary>
public sealed record ScriptChoices(
    IReadOnlyDictionary<string, IReadOnlyList<ScriptSite>> Sites,
    IReadOnlyDictionary<string, int> Constants,
    int SelectByIdCalls,
    IReadOnlyList<string> SelectByIdScripts);

/// <summary>Reads the choice calls of compiled Squirrel scripts with Squirrel 3's opcode meanings
/// (docs/raw-sources/squirrel-3-opcodes-2026-12-05.md, docs/raw-sources/squirrel-3-dmove-and-parameters-2026-12-09.md):
/// a <c>PREPCALLK</c> names the callee, and the <c>CALL</c> or <c>TAILCALL</c> on its register passes <c>arg3</c>
/// arguments from register <c>arg2</c>, <c>this</c> first. An argument is a string constant when the last write to its
/// register between the two is a <c>LOAD</c> or <c>DLOAD</c> of one, and the function's parameter when it is a
/// <c>MOVE</c> or <c>DMOVE</c> from that parameter's register; anything else is unknown. A named function that passes its
/// own parameter on as a choice call's argument is a wrapper, found to a fixed point, as
/// <c>SquirrelMapCalls.ParseWithWrappers</c> finds map-call wrappers. That a parameter's register still holds the
/// parameter at the move is not checked. Only reads the bytes; nothing runs.</summary>
public static class ScriptChoiceSites
{
    /// <summary>The yes/no choice, which <c>MsgSystemConfirm</c> puts up with its question
    /// (docs/findings/battle-event-confirm-question-static.md).</summary>
    public const string YesNo = "System_Choice_YESNO";

    /// <summary>The confirm call: its argument is the question, and its choice is always <see cref="YesNo"/>.</summary>
    public const string Confirm = "MsgSystemConfirm";

    /// <summary>The call that asks for a choice by number.</summary>
    public const string SelectById = "MsgRequestSelectID";

    /// <summary>The script functions that put up a choice by its label; every one calls <c>MsgRequestSelectByName</c>
    /// (<c>0x9f8d70</c>) on game build 548ddc95… (docs/findings/choice-catalogue.md).</summary>
    public static IReadOnlySet<string> SelectCalls { get; } = new HashSet<string>(StringComparer.Ordinal)
    {
        "MsgRequestSelect", "MsgRequestSelect_Ex", "MsgRequestSelect_CancelExit", "MsgRequestSelect_Shop",
        "MsgRequestSelectAccessSpot", "MsgRequestSelectAccessSpot_Ex", "MsgRequestSystemMessageSelect",
        "MsgRequestSystemMessageSelect_Ex",
    };

    private const byte Load = 0x01, DLoad = 0x04, TailCall = 0x05, Call = 0x06, PrepCallK = 0x08, Move = 0x0a, DMove = 0x1b;

    /// <summary>One call by constant name and what each argument after <c>this</c> holds: a string, the caller's
    /// parameter as <c>int</c> (1 is the first after <c>this</c>), or null.</summary>
    public readonly record struct ReadCall(string Name, IReadOnlyList<object?> Arguments);

    /// <summary>The calls of <paramref name="function"/> by constant name, in order.</summary>
    public static IReadOnlyList<ReadCall> Calls(SquirrelFunction function)
    {
        ArgumentNullException.ThrowIfNull(function);
        var code = function.Code;
        var pending = new Dictionary<byte, int>();
        var calls = new List<ReadCall>();
        for (var i = 0; i < code.Count; i++)
        {
            var ins = code[i];
            if (ins.Op == PrepCallK)
            {
                pending[ins.Arg0] = i;
                continue;
            }
            if (ins.Op is not (Call or TailCall) || !pending.Remove((byte)ins.Arg1, out var prep)
                || Constant(function, code[prep].Arg1) is not string name)
            {
                continue;
            }
            var arguments = new object?[Math.Max(ins.Arg3 - 1, 0)];
            void Set(int register, object? value)
            {
                var at = register - ins.Arg2 - 1;
                if (at >= 0 && at < arguments.Length)
                {
                    arguments[at] = value;
                }
            }
            object? Parameter(int register) => register >= 1 && register < function.Parameters ? register : null;
            for (var j = prep + 1; j < i; j++)
            {
                var write = code[j];
                switch (write.Op)
                {
                    case Load:
                        Set(write.Arg0, Constant(function, write.Arg1) as string);
                        break;
                    case DLoad:
                        Set(write.Arg0, Constant(function, write.Arg1) as string);
                        Set(write.Arg2, Constant(function, write.Arg3) as string);
                        break;
                    case Move:
                        Set(write.Arg0, Parameter(write.Arg1));
                        break;
                    case DMove:
                        Set(write.Arg0, Parameter(write.Arg1));
                        Set(write.Arg2, Parameter(write.Arg3));
                        break;
                    default:
                        Set(write.Arg0, null);
                        break;
                }
            }
            calls.Add(new(name, arguments));
        }
        return calls;
    }

    /// <summary>The sites, constants and select-by-number calls of <paramref name="scripts"/> (path, then functions)
    /// for the choices <paramref name="choices"/> names.</summary>
    public static ScriptChoices Find(
        IReadOnlyList<(string Script, IReadOnlyList<SquirrelFunction> Functions)> scripts, IReadOnlySet<string> choices)
    {
        ArgumentNullException.ThrowIfNull(scripts);
        ArgumentNullException.ThrowIfNull(choices);
        var read = scripts.SelectMany(s => s.Functions.Select(f => (s.Script, Function: f, Calls: Calls(f)))).ToList();
        var labelWrappers = Wrappers(read, SelectCalls);
        var idWrappers = Wrappers(read, new HashSet<string>(StringComparer.Ordinal) { SelectById });
        var found = new Dictionary<(string Id, string Call, string? Via), SortedSet<string>>();
        var named = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        var selectById = 0;
        var selectByIdScripts = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var (script, function, calls) in read)
        {
            var inScript = named.TryGetValue(script, out var set) ? set : named[script] = new(StringComparer.Ordinal);
            foreach (var call in calls)
            {
                if ((call.Name == SelectById || idWrappers.ContainsKey(call.Name))
                    && !(function.Name is { } own && idWrappers.ContainsKey(own)))
                {
                    selectById++;
                    selectByIdScripts.Add(script);
                }
                if (call.Name == Confirm && choices.Contains(YesNo))
                {
                    Add(found, (YesNo, Confirm, null), script);
                    inScript.Add(YesNo);
                    continue;
                }
                var (game, via, places) = SelectCalls.Contains(call.Name)
                    ? (call.Name, (string?)null, Enumerable.Range(1, call.Arguments.Count).ToHashSet())
                    : labelWrappers.TryGetValue(call.Name, out var wrapper)
                        ? (wrapper.Call, call.Name, wrapper.Parameters)
                        : (null, null, []);
                if (game is null)
                {
                    continue;
                }
                foreach (var place in places.Where(p => p <= call.Arguments.Count))
                {
                    if (call.Arguments[place - 1] is string label && choices.Contains(label))
                    {
                        Add(found, (label, game, via), script);
                        inScript.Add(label);
                    }
                }
            }
        }
        var constants = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var group in read.GroupBy(r => r.Script))
        {
            var held = group.SelectMany(r => r.Function.Constants.OfType<string>()).Where(choices.Contains)
                .Where(label => !named[group.Key].Contains(label)).ToHashSet(StringComparer.Ordinal);
            foreach (var label in held)
            {
                constants[label] = constants.GetValueOrDefault(label) + 1;
            }
        }
        var sites = found.GroupBy(pair => pair.Key.Id, StringComparer.Ordinal).ToDictionary(
            group => group.Key,
            group => (IReadOnlyList<ScriptSite>)[.. group
                .Select(pair => new ScriptSite(pair.Key.Call, pair.Key.Via, pair.Value.Count, pair.Value.Min!))
                .OrderBy(site => site.Call, StringComparer.Ordinal).ThenBy(site => site.Via ?? "", StringComparer.Ordinal)],
            StringComparer.Ordinal);
        return new(sites, constants, selectById, [.. selectByIdScripts]);
    }

    // Named functions that pass a parameter on to one of the calls (or to a wrapper of one), to a fixed point: each
    // wrapper's game call and the parameters (1 first) that reach a label place. The first call found wins a name.
    private static Dictionary<string, (string Call, HashSet<int> Parameters)> Wrappers(
        List<(string Script, SquirrelFunction Function, IReadOnlyList<ReadCall> Calls)> read, IReadOnlySet<string> calls)
    {
        var wrappers = new Dictionary<string, (string Call, HashSet<int> Parameters)>(StringComparer.Ordinal);
        for (var changed = true; changed;)
        {
            changed = false;
            foreach (var (_, function, functionCalls) in read)
            {
                if (function.Name is not { } name || calls.Contains(name))
                {
                    continue;
                }
                foreach (var call in functionCalls)
                {
                    var (game, places) = calls.Contains(call.Name)
                        ? (call.Name, Enumerable.Range(1, call.Arguments.Count).ToHashSet())
                        : wrappers.TryGetValue(call.Name, out var inner) && call.Name != name ? (inner.Call, inner.Parameters) : (null, []);
                    if (game is null)
                    {
                        continue;
                    }
                    foreach (var place in places.Where(p => p <= call.Arguments.Count))
                    {
                        if (call.Arguments[place - 1] is int parameter)
                        {
                            if (!wrappers.TryGetValue(name, out var mine))
                            {
                                wrappers[name] = mine = (game, []);
                            }
                            changed |= mine.Parameters.Add(parameter);
                        }
                    }
                }
            }
        }
        return wrappers;
    }

    private static void Add(Dictionary<(string, string, string?), SortedSet<string>> found, (string, string, string?) key, string script)
    {
        if (!found.TryGetValue(key, out var set))
        {
            found[key] = set = new SortedSet<string>(StringComparer.Ordinal);
        }
        set.Add(script);
    }

    private static object? Constant(SquirrelFunction function, int index) =>
        index >= 0 && index < function.Constants.Count ? function.Constants[index] : null;
}
