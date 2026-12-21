namespace Metaphor.Features.Field;

/// <summary>A script's map calls with those a function reaches through its script's own named functions (#1869): a
/// function <see cref="SquirrelMapCalls.ParseThroughWrappers"/> finds no call in leads where the functions it calls by
/// constant name, and theirs, up to <see cref="Depth"/> calls deep, lead, when that is one map and position for sure.
/// It stays unresolved when they lead to several, when one of them calls a map loader (<see cref="Loaders"/>) more than
/// once, or when one calls a loader with arguments the static read can't name (a destination picked at run time, such
/// as the travel menu's). On game build 548ddc95… (Steam build 18330018) this resolves a collision trigger such as
/// <c>f_0001_003</c>'s <c>Col_InnToDungeon04</c>, which calls <c>InnToDungeon04_OK</c>
/// (docs/findings/world-model-exits-through-helpers-static.md).</summary>
public static class HelperMapCalls
{
    /// <summary>How many calls deep a helper may be.</summary>
    public const int Depth = 3;

    private const byte PrepCallK = 8;

    /// <summary>The functions that load a map: the two map calls and the scripts' wrappers of them
    /// (docs/findings/field-geometry-script-exits-static.md), and any name starting <c>DNG_G_callfield</c>, the
    /// wrappers' family there. Not followed into: their arguments are what counts.</summary>
    public static IReadOnlySet<string> Loaders { get; } = new HashSet<string>(StringComparer.Ordinal)
    {
        "Func_CallField_MapID", "SeqCallField_MapID", "MAP_CHANGE", "DOOR_MAP_CHANGE",
    };

    /// <summary>Each named function's map call, its own or its helpers' one, or null when
    /// <paramref name="bytes"/> aren't a whole script.</summary>
    public static IReadOnlyDictionary<string, MapCall>? Parse(ReadOnlySpan<byte> bytes) =>
        SquirrelScript.Read(bytes) is { } functions ? From(functions) : null;

    /// <summary><see cref="Parse"/>'s calls, from a script's <paramref name="functions"/> already read.</summary>
    internal static IReadOnlyDictionary<string, MapCall> From(IReadOnlyList<SquirrelFunction> functions)
    {
        var own = SquirrelMapCalls.ThroughWrappers(functions);
        var named = new Dictionary<string, SquirrelFunction>(StringComparer.Ordinal);
        foreach (var function in functions)
        {
            if (function.Name is { } name)
            {
                named.TryAdd(name, function);
            }
        }
        var calls = new Dictionary<string, MapCall>(own, StringComparer.Ordinal);
        foreach (var (name, function) in named)
        {
            if (!own.ContainsKey(name) && Reached(name, function, named, own) is { } one)
            {
                calls[name] = one;
            }
        }
        return calls;
    }

    /// <summary>The call that makes <paramref name="function"/>'s map call <paramref name="call"/> (#2440): the map
    /// call, or the script's own wrapper of it (a ferry's <c>MAP_CHANGE_BOAT</c>), that loads that map and position in
    /// the function itself or in the named functions it calls, up to <see cref="Depth"/> calls deep, nearest first; null
    /// when none of them does.</summary>
    public static string? LoaderOf(IReadOnlyList<SquirrelFunction> functions, string function, MapCall call)
    {
        ArgumentNullException.ThrowIfNull(functions);
        var loads = SquirrelMapCalls.Loads(functions).Where(l => l.Map == call.Map && l.Position == call.Position)
            .ToLookup(l => l.Function, StringComparer.Ordinal);
        var named = new Dictionary<string, SquirrelFunction>(StringComparer.Ordinal);
        foreach (var each in functions)
        {
            if (each.Name is { } name)
            {
                named.TryAdd(name, each);
            }
        }
        var seen = new HashSet<string>(StringComparer.Ordinal) { function };
        var frontier = new List<string> { function };
        for (var depth = 0; depth <= Depth && frontier.Count > 0; depth++)
        {
            if (frontier.SelectMany(at => loads[at]).FirstOrDefault() is { Callee: { } loader })
            {
                return loader;
            }
            frontier = [.. frontier.Where(named.ContainsKey).SelectMany(at => Callees(named[at]))
                .Where(c => !IsLoader(c) && named.ContainsKey(c) && seen.Add(c))];
        }
        return null;
    }

    // The one map call the function reaches within Depth calls, or null for none, several or one it can't name.
    private static MapCall? Reached(string name, SquirrelFunction start,
        Dictionary<string, SquirrelFunction> named, Dictionary<string, MapCall> own)
    {
        var found = new HashSet<MapCall>();
        var seen = new HashSet<string>(StringComparer.Ordinal) { name };
        var frontier = new List<(string Name, SquirrelFunction Body)> { (name, start) };
        for (var depth = 0; frontier.Count > 0; depth++)
        {
            var next = new List<(string, SquirrelFunction)>();
            foreach (var (at, function) in frontier)
            {
                var callees = Callees(function).ToList();
                var loads = callees.Count(IsLoader);
                // Its own constant call is the one it has; a second load, or one with unnamed arguments, isn't known.
                if (own.TryGetValue(at, out var call) ? loads > 1 : loads > 0)
                {
                    return null;
                }
                if (own.ContainsKey(at))
                {
                    found.Add(call);
                }
                if (depth == Depth)
                {
                    continue;
                }
                foreach (var callee in callees.Where(c => !IsLoader(c) && seen.Add(c)))
                {
                    if (named.TryGetValue(callee, out var body))
                    {
                        next.Add((callee, body));
                    }
                }
            }
            frontier = next;
        }
        return found.Count == 1 ? found.First() : null;
    }

    private static bool IsLoader(string name) =>
        Loaders.Contains(name) || name.StartsWith("DNG_G_callfield", StringComparison.Ordinal);

    private static IEnumerable<string> Callees(SquirrelFunction function) => function.Code
        .Where(i => i.Op == PrepCallK && i.Arg1 >= 0 && i.Arg1 < function.Constants.Count)
        .Select(i => function.Constants[i.Arg1]).OfType<string>();
}
