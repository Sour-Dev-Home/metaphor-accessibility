using System.Buffers.Binary;
using System.Globalization;
using Metaphor.Features.Field;
using Metaphor.ScriptTable;

namespace Metaphor.StoryFlags;

/// <summary>One file format under the folder: its extension, file count, the repository reader that reads it (null
/// when none does), how many it read, and why the rest failed.</summary>
public sealed record FormatRow(string Extension, int Files, string? Reader, int Read, IReadOnlyDictionary<string, int> Failures);

/// <summary>One callee by name across the distinct script functions: calls, how their argument reads, the scripts
/// calling it, and whether any script defines a function of that name (if none does, the engine provides it).</summary>
public sealed record CallRow(string Name, int Calls, int Numbers, int Text, int Other, int Scripts, bool Defined);

/// <summary>One kind of script (a field script folder such as <c>npc</c> or <c>collision</c>, or another script
/// folder): its scripts, and its distinct functions in all, setting a constant flag, and testing one.</summary>
public sealed record KindRow(string Kind, int Scripts, int Functions, int Setting, int Testing);

/// <summary>A callee's callers by script kind, for the calls that start story beats.</summary>
public sealed record CallerRow(string Name, IReadOnlyDictionary<string, int> ByKind);

/// <summary>What <see cref="ScriptInventory.Run"/> found.</summary>
public sealed record InventoryReport(
    IReadOnlyList<FormatRow> Formats,
    IReadOnlyList<CallRow> Calls,
    IReadOnlyList<KindRow> Kinds,
    IReadOnlyList<CallerRow> Callers,
    int Functions,
    int FunctionCopies,
    int Unnamed,
    IReadOnlyDictionary<int, string> FlagNames,
    IReadOnlyDictionary<string, IReadOnlySet<int>> Flags,
    IReadOnlyDictionary<string, int> VariableFlagFunctions)
{
    /// <summary>Every row of the hit tables read, for their trigger kinds and flag guards.</summary>
    public IReadOnlyList<HitRow> HitRows { get; init; } = [];
}

/// <summary>The script inventory (#1870's first step): every file format under a folder extracted from the archive,
/// what reads it, and for the compiled Squirrel scripts every call by name, so the calls that set, clear and test story
/// flags, and the calls a static read can't follow, can be counted. Ids and counts only; no game text.</summary>
public static class ScriptInventory
{
    /// <summary>The calls whose callers the report breaks down by script kind.</summary>
    public static readonly IReadOnlyList<string> TriggerCalls =
        ["BitOn", "BitOff", "BitGet", "SeqCallEvent", "SeqCallCalendar"];

    /// <summary>Reads every file under <paramref name="root"/>. The flag names come from <c>COMMON/event/Flags.dat</c>
    /// when it is there (<c>NAME = number,</c> lines).</summary>
    public static InventoryReport Run(string root)
    {
        var files = Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
            .Select(f => Path.GetRelativePath(root, f).Replace('\\', '/'))
            .Order(StringComparer.Ordinal)
            .ToList();
        var scripts = new List<(string Path, IReadOnlyList<SquirrelFunction> Functions)>();
        var formats = new List<FormatRow>();
        var hitRows = new List<HitRow>();
        foreach (var group in files.GroupBy(f => Path.GetExtension(f).ToLowerInvariant()).OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            var reader = ReaderName(group.Key);
            var failures = new Dictionary<string, int>(StringComparer.Ordinal);
            var read = 0;
            foreach (var path in group)
            {
                if (reader is null)
                {
                    continue;
                }
                var bytes = File.ReadAllBytes(Path.Combine(root, path));
                var failure = group.Key switch
                {
                    ".cnut" => ReadScript(bytes, path, scripts),
                    ".hittbl" => ReadTable(bytes, hitRows),
                    _ => EvtTimeline.Commands(bytes) is null ? EvtFailure(bytes) : null,
                };
                if (failure is null)
                {
                    read++;
                }
                else
                {
                    failures[failure] = failures.GetValueOrDefault(failure) + 1;
                }
            }
            formats.Add(new(group.Key, group.Count(), reader, read, failures));
        }
        var flagNames = File.Exists(Path.Combine(root, "COMMON/event/Flags.dat"))
            ? ParseFlagNames(File.ReadLines(Path.Combine(root, "COMMON/event/Flags.dat")))
            : new Dictionary<int, string>();
        return Tally(scripts, formats, flagNames) with { HitRows = hitRows };
    }

    /// <summary>The counts over <paramref name="scripts"/>. A function a shared library puts in many scripts, the same
    /// name with the same calls, counts once (<see cref="InventoryReport.FunctionCopies"/> counts every copy); its
    /// kind is its first script's.</summary>
    public static InventoryReport Tally(IReadOnlyList<(string Path, IReadOnlyList<SquirrelFunction> Functions)> scripts,
        IReadOnlyList<FormatRow> formats, IReadOnlyDictionary<int, string> flagNames)
    {
        ArgumentNullException.ThrowIfNull(scripts);
        var defined = scripts.SelectMany(s => s.Functions).Select(f => f.Name).OfType<string>().ToHashSet(StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var calls = new Dictionary<string, Count>(StringComparer.Ordinal);
        var kinds = new Dictionary<string, KindCount>(StringComparer.Ordinal);
        var callers = TriggerCalls.ToDictionary(n => n, _ => new Dictionary<string, int>(StringComparer.Ordinal), StringComparer.Ordinal);
        var flags = new Dictionary<string, HashSet<int>>(StringComparer.Ordinal);
        var variable = new Dictionary<string, int>(StringComparer.Ordinal);
        int copies = 0, unnamed = 0;
        foreach (var (path, functions) in scripts)
        {
            var kind = Kind(path);
            var row = kinds.TryGetValue(kind, out var k) ? k : kinds[kind] = new();
            row.Scripts.Add(path);
            foreach (var function in functions)
            {
                copies++;
                var read = ScriptCalls.Read(function);
                var key = function.Name + "|" + string.Join(',', read.Named) + "|" + read.Unnamed;
                if (!seen.Add(key))
                {
                    // A library copy: its calls are counted once, but this script calls them too.
                    foreach (var call in read.Named)
                    {
                        calls[call.Name].Scripts.Add(path);
                    }
                    continue;
                }
                unnamed += read.Unnamed;
                row.Functions++;
                row.Setting += read.Named.Any(c => c.Name is "BitOn" or "BitOff" && c.Argument == CallArgument.Number) ? 1 : 0;
                row.Testing += read.Named.Any(c => c.Name == "BitGet" && c.Argument == CallArgument.Number) ? 1 : 0;
                foreach (var call in read.Named)
                {
                    var c = calls.TryGetValue(call.Name, out var found) ? found : calls[call.Name] = new();
                    c.Calls++;
                    c.Numbers += call.Argument == CallArgument.Number ? 1 : 0;
                    c.Text += call.Argument == CallArgument.Text ? 1 : 0;
                    c.Other += call.Argument == CallArgument.Other ? 1 : 0;
                    c.Scripts.Add(path);
                    if (call.Argument == CallArgument.Number)
                    {
                        flags.TryAdd(call.Name, []);
                        flags[call.Name].Add(call.Number);
                    }
                    else if (call.Name is "BitGet" or "BitOn" or "BitOff")
                    {
                        var at = function.Name ?? "(unnamed)";
                        variable[at] = variable.GetValueOrDefault(at) + 1;
                    }
                }
                foreach (var name in read.Named.Select(c => c.Name).Distinct().Where(callers.ContainsKey))
                {
                    callers[name][kind] = callers[name].GetValueOrDefault(kind) + 1;
                }
            }
        }
        return new(
            formats,
            [.. calls.Select(c => new CallRow(c.Key, c.Value.Calls, c.Value.Numbers, c.Value.Text, c.Value.Other,
                    c.Value.Scripts.Count, defined.Contains(c.Key)))
                .OrderByDescending(c => c.Calls).ThenBy(c => c.Name, StringComparer.Ordinal)],
            [.. kinds.Select(k => new KindRow(k.Key, k.Value.Scripts.Count, k.Value.Functions, k.Value.Setting, k.Value.Testing))
                .OrderBy(k => k.Kind, StringComparer.Ordinal)],
            [.. TriggerCalls.Select(n => new CallerRow(n, callers[n]))],
            seen.Count, copies, unnamed, flagNames,
            flags.ToDictionary(f => f.Key, f => (IReadOnlySet<int>)f.Value, StringComparer.Ordinal), variable);
    }

    private sealed class Count
    {
        public int Calls { get; set; }

        public int Numbers { get; set; }

        public int Text { get; set; }

        public int Other { get; set; }

        public HashSet<string> Scripts { get; } = new(StringComparer.Ordinal);
    }

    private sealed class KindCount
    {
        public int Functions { get; set; }

        public int Setting { get; set; }

        public int Testing { get; set; }

        public HashSet<string> Scripts { get; } = new(StringComparer.Ordinal);
    }

    /// <summary>A script's kind: <c>field/&lt;folder&gt;</c> for a field script (<c>field/npc</c>,
    /// <c>field/collision</c>), else its archive folder without the language (<c>scheduler/script</c>,
    /// <c>ui/script</c>).</summary>
    public static string Kind(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        var parts = path.Split('/');
        var at = Array.IndexOf(parts, "script");
        if (parts is [_, "field", ..] && at >= 0 && at + 2 < parts.Length)
        {
            return "field/" + parts[at + 1];
        }
        // The folders after the first (COMMON or a language), at most two.
        var folders = parts[..^1].Skip(1).Take(2).ToList();
        return folders.Count == 0 ? "(root)" : string.Join('/', folders);
    }

    /// <summary>The names of <c>Flags.dat</c>'s <c>NAME = number,</c> lines by number; other lines are skipped.</summary>
    public static IReadOnlyDictionary<int, string> ParseFlagNames(IEnumerable<string> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        var names = new Dictionary<int, string>();
        foreach (var line in lines)
        {
            var parts = line.Trim().TrimEnd(',').Split('=', StringSplitOptions.TrimEntries);
            if (parts is [{ Length: > 0 } name, var number] &&
                int.TryParse(number, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
            {
                names.TryAdd(value, name);
            }
        }
        return names;
    }

    private static string? ReaderName(string extension) => extension switch
    {
        ".cnut" => "SquirrelScript",
        ".hittbl" => "FieldExits.ParseTable",
        ".evt" => "EvtTimeline",
        _ => null,
    };

    // Null when read (and the script kept), else why not.
    private static string? ReadScript(byte[] bytes, string path, List<(string, IReadOnlyList<SquirrelFunction>)> scripts)
    {
        if (SquirrelScript.Read(bytes) is { } functions)
        {
            scripts.Add((path, functions));
            return null;
        }
        if (bytes.Length < 18 || bytes[0] != 0xfa || bytes[1] != 0xfa)
        {
            return "not compiled Squirrel (starts " + Convert.ToHexString(bytes.AsSpan(0, Math.Min(4, bytes.Length))) + ")";
        }
        return BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(6)) != 1 || BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(10)) != 8
            ? "Squirrel header of another build"
            : "Squirrel body this reader doesn't follow";
    }

    // Null when read (and its rows kept), else why not: the table's magic, its leading printable ASCII.
    private static string? ReadTable(byte[] bytes, List<HitRow> rows)
    {
        if (FieldExits.ParseTable(bytes) is { } table)
        {
            rows.AddRange(table.Values);
            return null;
        }
        var magic = new string([.. bytes.Take(16).TakeWhile(b => b is > 0x20 and < 0x7f).Select(b => (char)b)]);
        return magic == "HITTBL" ? "HITTBL rows this reader doesn't follow" : $"another table (\"{magic}\")";
    }

    private static string EvtFailure(byte[] bytes) =>
        bytes.Length < 4 || !bytes.AsSpan(0, 4).SequenceEqual("EVT\0"u8) ? "not an EVT" : "EVT command table this reader doesn't follow";
}
