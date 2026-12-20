using Metaphor.Features.Field;

namespace Metaphor.StoryFlags;

/// <summary>What reading a folder of scripts gave: the nodes, the files read and skipped, and the flag calls whose flag
/// is a variable (not a constant), which the graph can't place.</summary>
public sealed record ScriptFolderResult(IReadOnlyList<StoryNode> Nodes, int Files, int Unreadable, int Unresolved);

/// <summary>Reads every <c>.cnut</c> under a folder (extracted with Metaphor.CpkExtract) into story nodes.</summary>
public static class ScriptFolder
{
    /// <summary>The nodes of every function of every script, by path relative to <paramref name="root"/> with
    /// forward slashes. A function name a script holds twice (a shared library included twice) keeps its first copy,
    /// and a block found the same in several scripts (a library each field's script includes) is one node, see
    /// <see cref="Shared"/>.</summary>
    public static ScriptFolderResult Read(string root)
    {
        var nodes = new List<StoryNode>();
        int files = 0, unreadable = 0, unresolved = 0;
        foreach (var file in Directory.EnumerateFiles(root, "*.cnut", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            files++;
            var script = Path.GetRelativePath(root, file).Replace('\\', '/');
            var functions = SquirrelScript.Read(File.ReadAllBytes(file));
            if (functions is null)
            {
                unreadable++;
                continue;
            }
            var table = TablePath(root, script) is { } path && File.Exists(path)
                ? FieldExits.ParseTable(File.ReadAllBytes(path))
                : null;
            nodes.AddRange(FromScript(script, functions, table, ref unresolved));
        }
        return new(Shared(nodes), files, unreadable, unresolved);
    }

    /// <summary>The hit table beside a collision script: <c>layout/collision/f_x.hittbl</c> for
    /// <c>script/collision/f_x.cnut</c>; null for any other script.</summary>
    public static string? TablePath(string root, string script)
    {
        const string Scripts = "/script/collision/";
        var at = script.IndexOf(Scripts, StringComparison.Ordinal);
        return at < 0 ? null : Path.Combine(root, script[..at] + "/layout/collision/" +
            Path.ChangeExtension(script[(at + Scripts.Length)..], ".hittbl"));
    }

    /// <summary>Merges blocks that are the same function with the same flags, scenes and slot in more than one script
    /// into one node whose script is <c>*</c>, which keeps the scripts in <see cref="StoryNode.SharedBy"/>; the rest stay
    /// as they are, in their order.</summary>
    public static IReadOnlyList<StoryNode> Shared(IReadOnlyList<StoryNode> nodes)
    {
        ArgumentNullException.ThrowIfNull(nodes);
        static string Key(StoryNode n) => string.Join('|', n.Function, n.Id[(n.Script.Length + n.Function.Length + 1)..],
            string.Join(',', n.Needs), string.Join(',', n.NeedsOff), string.Join(',', n.Sets), string.Join(',', n.Clears),
            string.Join(',', n.Scenes), n.When, n.Calendar, n.CalendarAlways, n.AfterChoice, string.Join(';', n.Branches.Select(b =>
                $"{string.Join(',', b.Sets)}/{string.Join(',', b.Clears)}/{string.Join(',', b.Scenes)}/{b.Calendar}")));
        var scripts = nodes.GroupBy(Key).ToDictionary(g => g.Key,
            g => (IReadOnlyList<string>)[.. g.Select(n => n.Script).Distinct().Order(StringComparer.Ordinal)]);
        var merged = new List<StoryNode>();
        var emitted = new HashSet<string>();
        foreach (var node in nodes)
        {
            var key = Key(node);
            if (scripts[key].Count == 1)
            {
                merged.Add(node);
            }
            else if (emitted.Add(key))
            {
                // Two variants of one library function, each shared, get ids "*:f" and "*:f~2".
                var id = "*:" + node.Id[(node.Script.Length + 1)..];
                var variant = merged.Count(m => m.Id == id || m.Id.StartsWith(id + "~", StringComparison.Ordinal));
                merged.Add(node with { Script = "*", Id = variant == 0 ? id : $"{id}~{variant + 1}", SharedBy = scripts[key] });
            }
        }
        return merged;
    }

    /// <summary>One script's nodes; see <see cref="Read"/>. With a hit <paramref name="table"/>, a function its rows
    /// name also needs the rows' <c>+0x30</c> flag on and their <c>+0x32</c> flag off, when every row naming it holds the
    /// same one (docs/findings/field-script-exits-open-by-story-flags-static.md).</summary>
    /// <remarks>Flags are followed through registers and one hop into the script's helpers (<see cref="FlagHelpers"/>,
    /// #1870). A flag call still unnamed goes to <paramref name="unknowns"/> and the count, except a helper's call with
    /// its own parameter when the script calls the helper: its callers name the flag, or are unknown themselves.
    /// </remarks>
    public static IReadOnlyList<StoryNode> FromScript(string script, IReadOnlyList<SquirrelFunction> functions,
        IReadOnlyDictionary<string, HitRow>? table, ref int unresolved, List<UnknownSetter>? unknowns = null)
    {
        ArgumentNullException.ThrowIfNull(functions);
        var rows = (table?.Values ?? []).ToLookup(r => r.Function, StringComparer.Ordinal);
        var helpers = FlagHelpers.Of(functions);
        var called = functions.SelectMany(f => ScriptCalls.Read(f).Named.Select(c => c.Name)).ToHashSet(StringComparer.Ordinal);
        var nodes = new List<StoryNode>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var function in functions)
        {
            if (function.Name is not { } name || !seen.Add(name))
            {
                continue;
            }
            var found = new List<UnknownFlag>();
            var ignored = 0;
            var steps = ScriptSteps.Read(function, helpers, found, ref ignored);
            foreach (var unknown in found.Where(u => !(u.Parameter > 0 && u.Via is null && called.Contains(name))))
            {
                unresolved++;
                unknowns?.Add(new(script, name, unknown) { Code = Fingerprint(function) });
            }
            var built = StoryNodes.Build(script, name, steps, StoryGraph.When(script, name));
            var requires = Agreed(rows[name].Select(r => r.Requires));
            var done = Agreed(rows[name].Select(r => r.Done));
            nodes.AddRange(built.Select(n => n with
            {
                Needs = requires is { } on ? [.. n.Needs.Append(on).Distinct().Order()] : n.Needs,
                NeedsOff = done is { } off ? [.. n.NeedsOff.Append(off).Distinct().Order()] : n.NeedsOff,
            }));
        }
        return nodes;
    }

    // A hash of the function's instructions and constants, the same in every script that includes it.
    private static int Fingerprint(SquirrelFunction function)
    {
        var hash = new HashCode();
        foreach (var ins in function.Code)
        {
            hash.Add(ins);
        }
        foreach (var constant in function.Constants)
        {
            hash.Add(constant);
        }
        return hash.ToHashCode();
    }

    // The one flag every row holds, or null when there are no rows, a row holds none, or rows differ.
    private static int? Agreed(IEnumerable<int?> flags)
    {
        var distinct = flags.Distinct().ToList();
        return distinct is [{ } one] ? one : null;
    }
}
