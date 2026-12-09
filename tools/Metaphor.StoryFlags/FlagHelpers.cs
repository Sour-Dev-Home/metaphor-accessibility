using Metaphor.Features.Field;

namespace Metaphor.StoryFlags;

/// <summary>A flag call a helper makes with its own parameter: the call (<c>BitOn</c>, <c>BitOff</c>,
/// <c>BitGet</c>), the parameter's number (1 is the first after <c>this</c>), and whether the helper returns the
/// call's result as it is (<c>return BitGet(flag)</c>), so a caller's use of the helper's result is a test of the flag.
/// </summary>
public readonly record struct ParameterFlag(string Call, int Parameter, bool Returned);

/// <summary>What calling a helper does to flags, one hop (#1870): <see cref="Fixed"/>, the constant sets and clears it
/// makes before its first jump or return, so on every call; and <see cref="ByParameter"/>, the flag calls it makes
/// with a parameter, which a caller names by the constant it passes.</summary>
public sealed record FlagHelper(IReadOnlyList<ScriptStep> Fixed, IReadOnlyList<ParameterFlag> ByParameter);

/// <summary>Finds a script's helpers: its functions that set or clear a flag on every call, or make a flag call with a
/// parameter.</summary>
public static class FlagHelpers
{
    /// <summary>The helpers among <paramref name="functions"/>, by name; a name held twice keeps its first copy, as
    /// <see cref="ScriptFolder.FromScript"/> does.</summary>
    public static IReadOnlyDictionary<string, FlagHelper> Of(IReadOnlyList<SquirrelFunction> functions)
    {
        ArgumentNullException.ThrowIfNull(functions);
        var helpers = new Dictionary<string, FlagHelper>(StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var function in functions)
        {
            if (function.Name is not { } name || !seen.Add(name))
            {
                continue;
            }
            var unknowns = new List<UnknownFlag>();
            var unresolved = 0;
            var steps = ScriptSteps.Read(function, null, unknowns, ref unresolved);
            var straight = StraightLength(function.Code);
            var fixedSteps = steps.Where(s => s.Kind is StepKind.Set or StepKind.Clear && s.At < straight).ToList();
            var byParameter = unknowns.Where(u => u.Parameter > 0)
                .Select(u => new ParameterFlag(u.Call, u.Parameter, Returned(function.Code, u.At))).ToList();
            if (fixedSteps.Count > 0 || byParameter.Count > 0)
            {
                helpers[name] = new(fixedSteps, byParameter);
            }
        }
        return helpers;
    }

    // How many instructions run before the first that may jump, return or throw.
    private static int StraightLength(IReadOnlyList<SquirrelInstruction> code)
    {
        for (var i = 0; i < code.Count; i++)
        {
            if (code[i].Op is ScriptSteps.Jz or ScriptSteps.Jmp or ScriptSteps.And or ScriptSteps.Or or ScriptSteps.Return
                or ScriptSteps.TailCall or RegisterValues.Jcmp or RegisterValues.Foreach or RegisterValues.PostForeach
                or RegisterValues.PushTrap or RegisterValues.Throw)
            {
                return i;
            }
        }
        return code.Count;
    }

    // Whether the call the PREPCALLK at `at` loads returns its result at once: a TAILCALL, or a RETURN of its register
    // with a value (arg0 not 0xff) right after it.
    private static bool Returned(IReadOnlyList<SquirrelInstruction> code, int at)
    {
        if (ScriptSteps.Paired(code, at) is not { } call)
        {
            return false;
        }
        if (code[call].Op == ScriptSteps.TailCall)
        {
            return true;
        }
        return call + 1 < code.Count && code[call + 1] is { Op: ScriptSteps.Return, Arg0: not 0xff } ret &&
            ret.Arg1 == code[call].Arg0;
    }
}
