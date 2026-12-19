using System.Globalization;
using System.Text.Json;

namespace Metaphor.StoryFlags;

/// <summary>The story flag graph's command line.</summary>
public static class StoryFlagsCommand
{
    /// <summary>Chapter 1's objective rows 1 to 28 have the flags 0x1166 to 0x1193
    /// (docs/findings/objective-guidance-gaps-chapter-1-static.md).</summary>
    public const int ChapterOneFrom = 0x1166, ChapterOneTo = 0x1193;

    public const string Usage =
        "usage: story-flags <scripts folder> [--from 0x1166] [--to 0x1193] [--out <folder>] [--check <evidence.txt>]" +
        " [--objectives <story-triggers.json>]\n" +
        "       story-flags --inventory <extracted folder> [--out <folder>]\n" +
        "       story-flags --events <extracted folder> [--out <folder>] [--rows <row-setters.json>]\n" +
        "       story-flags --played <trail.txt> <row-setters.json>\n" +
        "       story-flags --played-pairs <row-setters.json> <first>-<last> <trail.txt>...\n" +
        "       story-flags --calendar <extracted folder> [--out <folder>] [--check]\n" +
        "       story-flags --people <extracted folder> [--maps <folder>] [--chapters <chapters.json>] [--out <folder>] [--check]";

    /// <summary>The first objective row <c>--rows</c> writes; it writes every row from there to the table's last, the
    /// end of the game (#2226, docs/findings/chapters-whole-game-static.md). Row 0 starts before the first main
    /// mission.</summary>
    public const int FirstRow = 1;

    /// <summary>Runs the tool; returns its exit code: 0, or 2 on a usage error or a missing folder.</summary>
    public static int Run(IReadOnlyList<string> args, TextWriter output, TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);
        if (args is ["--calendar", ..])
        {
            return CalendarRun.Run(args, output, error);
        }
        if (args is ["--people", ..])
        {
            return PeopleRun.Run(args, output, error);
        }
        if (args is ["--played-pairs", ..])
        {
            return PlayedPairsCommand(args, output, error);
        }
        if (args is ["--played", var trail, var rowSetters])
        {
            if (!File.Exists(trail) || !File.Exists(rowSetters))
            {
                error.WriteLine($"no such file: {Path.GetFileName(File.Exists(trail) ? rowSetters : trail)}");
                return 2;
            }
            try
            {
                output.Write(PlayedOrder.Report(PlayedOrder.Compare(
                    PlayedOrder.Rows(File.ReadAllText(rowSetters)), PlayedOrder.Story(File.ReadLines(trail)))));
                return 0;
            }
            catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
            {
                error.WriteLine($"{Path.GetFileName(rowSetters)} or {Path.GetFileName(trail)} isn't in the expected shape: {e.Message}");
                return 2;
            }
        }
        string? root = null, outDir = null, evidence = null, objectives = null;
        int from = ChapterOneFrom, to = ChapterOneTo;
        var inventory = false;
        var events = false;
        string? rowsOut = null;
        for (var i = 0; i < args.Count; i++)
        {
            switch (args[i])
            {
                case "--inventory":
                    inventory = true;
                    break;
                case "--events":
                    events = true;
                    break;
                case "--rows" when i + 1 < args.Count:
                    rowsOut = args[++i];
                    events = true;
                    break;
                case "--from" when i + 1 < args.Count && TryHex(args[i + 1], out from):
                case "--to" when i + 1 < args.Count && TryHex(args[i + 1], out to):
                    i++;
                    break;
                case "--out" when i + 1 < args.Count:
                    outDir = args[++i];
                    break;
                case "--check" when i + 1 < args.Count:
                    evidence = args[++i];
                    break;
                case "--objectives" when i + 1 < args.Count:
                    objectives = args[++i];
                    break;
                case var arg when arg.StartsWith("--", StringComparison.Ordinal) || root is not null:
                    error.WriteLine(Usage);
                    return 2;
                default:
                    root = args[i];
                    break;
            }
        }
        if (root is null || from > to)
        {
            error.WriteLine(Usage);
            return 2;
        }
        // Only the last folder name or file name: output can go into an issue, which holds no local paths.
        if (!Directory.Exists(root))
        {
            error.WriteLine($"no folder named {Path.GetFileName(root)} there");
            return 2;
        }
        if (evidence is not null && !File.Exists(evidence))
        {
            error.WriteLine($"no file named {Path.GetFileName(evidence)} there");
            return 2;
        }
        if (events)
        {
            return Events(root, outDir, rowsOut, output, error);
        }
        if (inventory)
        {
            return Inventory(root, outDir, output);
        }
        var read = ScriptFolder.Read(root);
        var graph = StoryGraph.Build(read.Nodes, from, to);
        output.WriteLine($"scripts {read.Files}, unreadable {read.Unreadable}, flag calls with a variable flag " +
            $"{read.Unresolved}; graph {graph.Nodes.Count} nodes, {graph.Edges.Count} edges");
        if (outDir is not null)
        {
            Directory.CreateDirectory(outDir);
            var utf8 = new System.Text.UTF8Encoding(false);
            File.WriteAllText(Path.Combine(outDir, "story-graph.json"), GraphWriter.Json(graph), utf8);
            File.WriteAllText(Path.Combine(outDir, "story-graph.md"), GraphWriter.Markdown(graph, from, to), utf8);
            output.WriteLine("wrote story-graph.json and story-graph.md");
        }
        if (objectives is not null)
        {
            File.WriteAllText(objectives, TriggerWriter.Json(graph, from, to), new System.Text.UTF8Encoding(false));
            output.WriteLine($"wrote {Path.GetFileName(objectives)}");
        }
        if (evidence is not null)
        {
            output.Write(GraphWriter.Check(EvidenceCheck.Run(graph, File.ReadLines(evidence))));
        }
        return 0;
    }

    // The script inventory (#1870): the Markdown report to --out's script-inventory.md, or to the output.
    private static int Inventory(string root, string? outDir, TextWriter output)
    {
        var report = ScriptInventory.Run(root);
        var markdown = InventoryWriter.Markdown(report);
        var scripts = report.Formats.FirstOrDefault(f => f.Extension == ".cnut");
        output.WriteLine($"files {report.Formats.Sum(f => f.Files)} in {report.Formats.Count} formats; " +
            $"scripts {scripts?.Files ?? 0}, read {scripts?.Read ?? 0}; distinct functions {report.Functions}");
        if (outDir is null)
        {
            output.Write(markdown);
            return 0;
        }
        Directory.CreateDirectory(outDir);
        var utf8 = new System.Text.UTF8Encoding(false);
        File.WriteAllText(Path.Combine(outDir, "script-inventory.md"), markdown, utf8);
        File.WriteAllText(Path.Combine(outDir, "script-calls.tsv"), InventoryWriter.CallsTable(report), utf8);
        output.WriteLine("wrote script-inventory.md and script-calls.tsv");
        return 0;
    }

    // The story events (#1870): the summary line and validation (a)'s count, story-events.json to --out, and the
    // objective rows' setters to --rows (from the field objective table under the folder).
    private static int Events(string root, string? outDir, string? rowsOut, TextWriter output, TextWriter error)
    {
        var result = EventFolder.Read(root);
        output.WriteLine(EventWriter.Summary(result));
        var testedUnset = RowSetters.TestedUnset(result.Events);
        output.WriteLine($"tested flags no event sets: {testedUnset.Count}");
        if (rowsOut is not null)
        {
            var table = Path.Combine(root, Metaphor.Features.Field.FieldTables.ObjectivesPath);
            if (!File.Exists(table) ||
                Metaphor.Features.Field.FieldTables.ParseObjectives(File.ReadAllBytes(table)) is not { } objectives)
            {
                error.WriteLine($"no field objective table named {Path.GetFileName(table)} there");
                return 2;
            }
            var rows = RowSetters.ToEnd([.. objectives.Select(o => o.Flag)], result.Events, FirstRow);
            var needed = RowSetters.Needed(rows, result.Events);
            File.WriteAllText(rowsOut, RowWriter.Json(rows, needed, result.Unknowns, testedUnset,
                RowSetters.AlsoSet(result.Events, rows)), new System.Text.UTF8Encoding(false));
            output.WriteLine($"rows {rows.Count}: {rows.Count(r => r.Setters.Count > 0)} with a setter, " +
                $"{rows.Count(r => r.Setters.Count == 0)} unknown, {rows.Count(r => RowSetters.Proof(r) == "proven")} proven; needed flags {needed.Set.Count} set, {needed.Unset.Count} unset; " +
                $"wrote {Path.GetFileName(rowsOut)}");
        }
        if (outDir is null)
        {
            return 0;
        }
        var flags = Path.Combine(root, "COMMON/event/Flags.dat");
        var names = File.Exists(flags) ? ScriptInventory.ParseFlagNames(File.ReadLines(flags)) : new Dictionary<int, string>();
        Directory.CreateDirectory(outDir);
        File.WriteAllText(Path.Combine(outDir, "story-events.json"), EventWriter.Json(result, names),
            new System.Text.UTF8Encoding(false));
        output.WriteLine("wrote story-events.json");
        return 0;
    }

    // --played-pairs <row-setters.json> <first>-<last> <trail.txt>...: neighbouring rows ordered across every trail.
    private static int PlayedPairsCommand(IReadOnlyList<string> args, TextWriter output, TextWriter error)
    {
        var range = args.Count > 2 ? args[2].Split('-') : [];
        if (args.Count < 4 || range.Length != 2 || !int.TryParse(range[0], CultureInfo.InvariantCulture, out var first) ||
            !int.TryParse(range[1], CultureInfo.InvariantCulture, out var last) || first >= last)
        {
            error.WriteLine(Usage);
            return 2;
        }
        if (args.Skip(1).Where((_, i) => i != 1).FirstOrDefault(path => !File.Exists(path)) is { } missing)
        {
            error.WriteLine($"no such file: {Path.GetFileName(missing)}");
            return 2;
        }
        try
        {
            var rows = PlayedOrder.Rows(File.ReadAllText(args[1]));
            var flags = PlayedPairs.Flags(rows);
            output.Write(PlayedPairs.Report(PlayedPairs.Compare(rows, first, last,
                [.. args.Skip(3).Select(trail => PlayedPairs.Stretches(File.ReadLines(trail), flags))])));
            return 0;
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            error.WriteLine($"{Path.GetFileName(args[1])} isn't in the expected shape: {e.Message}");
            return 2;
        }
        catch (IOException e)
        {
            error.WriteLine($"can't read a file: {e.Message}");
            return 2;
        }
    }

    private static bool TryHex(string text, out int value) =>
        int.TryParse(text.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? text[2..] : text,
            NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value);
}
