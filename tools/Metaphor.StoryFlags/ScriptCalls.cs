using Metaphor.Features.Field;

namespace Metaphor.StoryFlags;

/// <summary>How a call's argument reads statically: no argument, one integer constant (<c>BitOn(0x1166)</c>), one
/// string constant (<c>SeqCallEvent("e01_004_001")</c>), or anything else (a variable, an expression, several
/// arguments), which a static read can't follow.</summary>
public enum CallArgument
{
    None,
    Number,
    Text,
    Other,
}

/// <summary>One call by name in a function: the callee's name, how its argument reads, and the constant when it is
/// one. <paramref name="First"/>: for a call of several arguments, the first when it is a string constant
/// (<c>FldEntryEnemyCheckScript_Register("e_2", 0)</c>, #2397).</summary>
public readonly record struct NamedCall(string Name, CallArgument Argument, int Number = 0, string? Text = null, string? First = null);

/// <summary>A function's calls: those by constant name in order, and the count of calls whose callee is not a
/// constant name (a closure in a variable, a method fetched some other way), which a static read can't name.</summary>
public sealed record FunctionCalls(IReadOnlyList<NamedCall> Named, int Unnamed);

/// <summary>Reads the calls of a compiled Squirrel function with Squirrel 3's opcode meanings
/// (docs/raw-sources/squirrel-3-opcodes-2026-12-05.md): a <c>PREPCALLK</c> puts the closure named by its constant into
/// register <c>arg0</c>; the <c>CALL</c> or <c>TAILCALL</c> whose <c>arg1</c> is that register calls it with
/// <c>arg3</c> arguments from register <c>arg2</c>. That the count includes <c>this</c> in <c>arg2</c>, so a one-argument
/// call has <c>arg3</c> 2 and its argument in <c>arg2 + 1</c>, is read from the game's scripts (every constant
/// <c>BitOn(n)</c> is so), not from the source: <c>[NEEDS VERIFICATION]</c> against <c>sqvm.cpp</c>. Pairing by register keeps a call nested in another's arguments
/// (<c>f(g(1))</c>) apart from it.</summary>
public static class ScriptCalls
{
    /// <summary>The function's calls; see <see cref="FunctionCalls"/>.</summary>
    public static FunctionCalls Read(SquirrelFunction function)
    {
        ArgumentNullException.ThrowIfNull(function);
        var code = function.Code;
        var named = new List<NamedCall>();
        var pending = new Dictionary<byte, int>();
        var unnamed = 0;
        for (var i = 0; i < code.Count; i++)
        {
            var ins = code[i];
            if (ins.Op == ScriptSteps.PrepCallK)
            {
                pending[ins.Arg0] = i;
                continue;
            }
            if (ins.Op is not (ScriptSteps.Call or ScriptSteps.TailCall))
            {
                continue;
            }
            if (!pending.Remove((byte)ins.Arg1, out var prep) || Constant(function, code[prep].Arg1) is not string name)
            {
                unnamed++;
                continue;
            }
            // One argument after `this`, loaded into the register after the call's base (`arg2`) by the one instruction
            // between the lookup and the call.
            var single = i - prep == 2 ? code[prep + 1] : default;
            var one = ins.Arg3 == 2 && i - prep == 2 && single.Arg0 == ins.Arg2 + 1;
            // The first argument, loaded into the register after `this` by the instruction after the lookup.
            var load = i - prep >= 2 ? code[prep + 1] : default;
            var first = ins.Arg3 >= 2 && load.Op == ScriptSteps.Load && load.Arg0 == ins.Arg2 + 1
                ? Constant(function, load.Arg1) as string : null;
            named.Add(ins.Arg3 <= 1 ? new(name, CallArgument.None)
                : one && single.Op == ScriptSteps.LoadInt ? new(name, CallArgument.Number, single.Arg1)
                : one && single.Op == ScriptSteps.Load && Constant(function, single.Arg1) is string text
                    ? new(name, CallArgument.Text, Text: text)
                : new(name, CallArgument.Other, First: first));
        }
        return new(named, unnamed);
    }

    private static object? Constant(SquirrelFunction function, int index) =>
        index >= 0 && index < function.Constants.Count ? function.Constants[index] : null;
}
