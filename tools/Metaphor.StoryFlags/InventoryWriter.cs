using System.Globalization;
using System.Text;

namespace Metaphor.StoryFlags;

/// <summary>Writes an <see cref="InventoryReport"/> as Markdown: formats, script kinds, the flag calls, the trigger
/// calls' callers, and the most called names. Ids, names the scripts call and counts only; no game text.</summary>
public static class InventoryWriter
{
    /// <summary>The flag calls the report details: the ones the story graph reads.</summary>
    public static readonly IReadOnlyList<string> FlagCalls = ["BitGet", "BitOn", "BitOff"];

    /// <summary>The name prefix of the story progress flags in <c>Flags.dat</c>.</summary>
    public const string StoryPrefix = "SNR_PROGRESS";

    /// <summary>The report; <paramref name="top"/> caps the table of most called names.</summary>
    public static string Markdown(InventoryReport report, int top = 40)
    {
        ArgumentNullException.ThrowIfNull(report);
        var text = new StringBuilder();
        Line(text, "## Formats");
        Line(text, "");
        Line(text, "| Format | Files | Reader | Read | Failures |");
        Line(text, "|---|---|---|---|---|");
        foreach (var f in report.Formats)
        {
            var failures = string.Join("; ", f.Failures.OrderByDescending(p => p.Value).Select(p => $"{p.Value} {p.Key}"));
            Line(text, $"| `{f.Extension}` | {f.Files} | {(f.Reader is null ? "none" : $"`{f.Reader}`")} | " +
                $"{(f.Reader is null ? "" : f.Read.ToString(CultureInfo.InvariantCulture))} | {failures} |");
        }
        Line(text, "");
        Line(text, $"Distinct functions {report.Functions} ({report.FunctionCopies} with every library copy); " +
            $"calls whose callee isn't a constant name {report.Unnamed}.");
        Line(text, "");
        var rows = report.HitRows;
        Line(text, $"Hit table rows {rows.Count}: by kind at `+0x2c` " + string.Join(", ",
            rows.GroupBy(r => r.Kind).OrderBy(g => g.Key ?? -1)
                .Select(g => $"{(g.Key is { } k ? k.ToString(CultureInfo.InvariantCulture) : "none")} {g.Count()}")) +
            $"; with a needed flag at `+0x30` {rows.Count(r => r.Requires is not null)}, " +
            $"with a done flag at `+0x32` {rows.Count(r => r.Done is not null)}.");
        Line(text, "");
        Line(text, "## Script kinds");
        Line(text, "");
        Line(text, "| Kind | Scripts | Functions | Set or clear a constant flag | Test a constant flag |");
        Line(text, "|---|---|---|---|---|");
        foreach (var k in report.Kinds)
        {
            Line(text, $"| `{k.Kind}` | {k.Scripts} | {k.Functions} | {k.Setting} | {k.Testing} |");
        }
        Line(text, "");
        Line(text, "## Flag calls");
        Line(text, "");
        Line(text, "| Call | Calls | Constant flag | Variable flag | Distinct flags | Named in Flags.dat |");
        Line(text, "|---|---|---|---|---|---|");
        foreach (var name in FlagCalls)
        {
            var row = report.Calls.FirstOrDefault(c => c.Name == name);
            var flags = report.Flags.GetValueOrDefault(name) ?? new HashSet<int>();
            Line(text, $"| `{name}` | {row?.Calls ?? 0} | {row?.Numbers ?? 0} | {(row?.Other ?? 0) + (row?.Text ?? 0)} | " +
                $"{flags.Count} | {flags.Count(report.FlagNames.ContainsKey)} |");
        }
        Line(text, "");
        Line(text, "Functions holding the most flag calls with a variable flag: " + string.Join(", ",
            report.VariableFlagFunctions.OrderByDescending(p => p.Value).ThenBy(p => p.Key, StringComparer.Ordinal).Take(10)
                .Select(p => $"`{p.Key}` {p.Value}")) + $" ({report.VariableFlagFunctions.Count} functions in all).");
        Line(text, "");
        Line(text, $"Flags.dat names {report.FlagNames.Count} flags. Flags set by a constant `BitOn`, by name prefix:");
        Line(text, "");
        var prefixes = (report.Flags.GetValueOrDefault("BitOn") ?? new HashSet<int>())
            .GroupBy(f => report.FlagNames.TryGetValue(f, out var n) ? Prefix(n) : "(no name)")
            .OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal);
        Line(text, string.Join(", ", prefixes.Select(g => $"`{g.Key}` {g.Count()}")));
        Line(text, "");
        var story = report.FlagNames.Where(p => Prefix(p.Value) == StoryPrefix).Select(p => p.Key).Order().ToList();
        var set = report.Flags.GetValueOrDefault("BitOn") ?? new HashSet<int>();
        var unset = story.Where(f => !set.Contains(f)).ToList();
        Line(text, $"`{StoryPrefix}` flags named: {story.Count}" +
            (story.Count == 0 ? "" : $" (0x{story[0]:x} to 0x{story[^1]:x})") +
            $"; set by a constant `BitOn`: {story.Count - unset.Count}; not: " +
            (unset.Count == 0 ? "none" : string.Join(", ", unset.Select(f => $"0x{f:x}"))) + ".");
        Line(text, "");
        Line(text, "## Trigger calls by script kind");
        Line(text, "");
        Line(text, "Distinct functions making the call, by the kind of script they are in.");
        Line(text, "");
        foreach (var c in report.Callers)
        {
            Line(text, $"- `{c.Name}`: " + (c.ByKind.Count == 0 ? "none" :
                string.Join(", ", c.ByKind.OrderByDescending(p => p.Value).ThenBy(p => p.Key, StringComparer.Ordinal)
                    .Select(p => $"`{p.Key}` {p.Value}"))));
        }
        Line(text, "");
        Line(text, $"## The {top} most called names");
        Line(text, "");
        Line(text, "Defined: a script defines a function of that name; otherwise the engine provides it.");
        Line(text, "");
        Line(text, "| Name | Calls | Number argument | Text argument | Other arguments | Defined |");
        Line(text, "|---|---|---|---|---|---|");
        foreach (var c in report.Calls.Take(top))
        {
            Line(text, $"| `{c.Name}` | {c.Calls} | {c.Numbers} | {c.Text} | {c.Other} | {(c.Defined ? "yes" : "no")} |");
        }
        var engine = report.Calls.Where(c => !c.Defined).ToList();
        Line(text, "");
        Line(text, $"Engine-provided names: {engine.Count}, called {engine.Sum(c => c.Calls)} times; " +
            $"script-defined names: {report.Calls.Count - engine.Count}, called {report.Calls.Where(c => c.Defined).Sum(c => c.Calls)} times.");
        return text.ToString();
    }

    /// <summary>Every called name, one per line, tab-separated: name, calls, number, text and other arguments, scripts,
    /// and <c>engine</c> or <c>script</c> for who defines it.</summary>
    public static string CallsTable(InventoryReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        var text = new StringBuilder("name\tcalls\tnumber\ttext\tother\tscripts\tdefined\n");
        foreach (var c in report.Calls)
        {
            Line(text, string.Join('\t', c.Name, c.Calls, c.Numbers, c.Text, c.Other, c.Scripts, c.Defined ? "script" : "engine"));
        }
        return text.ToString();
    }

    /// <summary>A flag name's prefix: its words up to the first one holding a digit, at most two
    /// (<c>SNR_PROGRESS_E01_START</c> gives <c>SNR_PROGRESS</c>).</summary>
    public static string Prefix(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        var words = name.Split('_').TakeWhile(w => !w.Any(char.IsAsciiDigit)).Take(2).ToList();
        return words.Count == 0 ? name : string.Join('_', words);
    }

    private static void Line(StringBuilder text, string line) => text.Append(line).Append('\n');
}
