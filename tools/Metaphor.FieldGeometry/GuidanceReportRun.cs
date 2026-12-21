using System.Globalization;
using System.Text;
using static Metaphor.FieldGeometry.GeometryJson;

namespace Metaphor.FieldGeometry;

/// <summary>The <c>--guidance-report</c> run (#1869): <see cref="GuidanceReport"/> over the repository's files into
/// <see cref="ReportPath"/>, then the totals and each chapter's counts; with <c>--check</c>, whether that file is
/// current. Reads only the repository, never the archive, so the full check can run it; the <c>--all</c> pass writes it
/// too.</summary>
public static class GuidanceReportRun
{
    /// <summary>The report's file, from the repository root.</summary>
    public const string ReportPath = "data/fields/guidance-report.json";

    /// <summary>The report file's format.</summary>
    public const int Format = 1;

    /// <summary>The usage line.</summary>
    public const string Usage = "usage: field-geometry --guidance-report [--check] [--waypoints <file>], from the repository root";

    private const string Source = "tools/Metaphor.FieldGeometry --guidance-report, docs/findings/world-model-guidance-report-static.md";

    /// <summary>The inputs under <paramref name="root"/>, with the waypoints from <paramref name="waypoints"/> when
    /// given (to score the report against an older waypoint file).</summary>
    public static GuidanceInputs Inputs(string root, string? waypoints = null)
    {
        string? Read(string path) => File.Exists(Path.Combine(root, path)) ? File.ReadAllText(Path.Combine(root, path)) : null;
        var folder = Path.Combine(root, WorldModel.Folder);
        var models = Directory.EnumerateFiles(folder, "f_*.json").ToDictionary(
            f => Path.GetFileNameWithoutExtension(f), File.ReadAllText, StringComparer.Ordinal);
        return new(models, waypoints is null ? Read("data/objectives/waypoints.json") ?? """{"waypoints": []}""" : File.ReadAllText(waypoints),
            Read("data/fields/area-descriptions.json") ?? """{"chapters": []}""", Read("data/objectives/story-triggers.json"),
            Read("data/objectives/row-setters.json"), Read("data/objectives/chapters.json"), Edges(root),
            Read(DungeonMechanismsRun.DataPath),
            Read("data/calendar/time-gates.json"), Read(FailedMaps.DataPath), Read(FieldAmbienceRun.DataPath),
            Read(WorldCheckRun.ReleasedList), Read(QuestsRun.DataPath), Travel(root), Read(FieldEnemiesRun.DataPath));
    }

    // The travel network's files' text by name (#2241, grand for data/travel/grand.json); none when the folder is missing.
    private static Dictionary<string, string> Travel(string root)
    {
        var folder = Path.Combine(root, QuestsRun.TravelFolder);
        return Directory.Exists(folder)
            ? Directory.EnumerateFiles(folder, "*.json").ToDictionary(f => Path.GetFileNameWithoutExtension(f), File.ReadAllText,
                StringComparer.Ordinal)
            : new(StringComparer.Ordinal);
    }

    // Each released field's edges file (#2197) by field; none when the folder is missing.
    private static Dictionary<string, string> Edges(string root)
    {
        var folder = Path.Combine(root, FieldEdgesRun.Folder);
        return Directory.Exists(folder)
            ? Directory.EnumerateFiles(folder, "f_*.json").ToDictionary(f => Path.GetFileNameWithoutExtension(f), File.ReadAllText,
                StringComparer.Ordinal)
            : new(StringComparer.Ordinal);
    }

    /// <summary>The report's JSON: format, build and source, the totals by check, each chapter's counts, a line per
    /// flag, then a line per quest (#2241) when there are any.</summary>
    public static string Write(IReadOnlyList<GuidanceLine> lines) => Write(lines, []);

    /// <summary>The whole report over <paramref name="inputs"/>: its JSON, lines and quests.</summary>
    public static (string Json, IReadOnlyList<GuidanceLine> Lines, IReadOnlyList<QuestReach> Quests) Text(GuidanceInputs inputs)
    {
        var (lines, quests) = GuidanceReport.Report(inputs);
        return (Write(lines, quests, GuidanceEnemies.Areas(inputs)), lines, quests);
    }

    /// <summary>The report's JSON with <paramref name="quests"/>' loops (#2241) after the lines.</summary>
    public static string Write(IReadOnlyList<GuidanceLine> lines, IReadOnlyList<QuestReach> quests) => Write(lines, quests, []);

    /// <summary>The report's JSON with the quests' loops and then <paramref name="areas"/>' enemies (#2212).</summary>
    public static string Write(IReadOnlyList<GuidanceLine> lines, IReadOnlyList<QuestReach> quests,
        IReadOnlyList<EnemyArea> areas)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(quests);
        ArgumentNullException.ThrowIfNull(areas);
        var text = new StringBuilder("{\n");
        text.Append("  \"format\": ").Append(Int(Format)).Append(",\n");
        text.Append("  \"build\": ").Append(Str(Build)).Append(",\n");
        text.Append("  \"source\": ").Append(Str(Source)).Append(",\n");
        text.Append("  \"totals\": ").Append(Counts(lines)).Append(",\n");
        var chapters = lines.Where(l => l.Chapter is not null).GroupBy(l => l.Chapter!.Value).OrderBy(g => g.Key).ToList();
        text.Append("  \"chapters\": [");
        for (var i = 0; i < chapters.Count; i++)
        {
            text.Append(i == 0 ? "\n" : ",\n").Append("    {\"chapter\": ").Append(Int(chapters[i].Key))
                .Append(", \"counts\": ").Append(Counts([.. chapters[i]])).Append('}');
        }
        text.Append(chapters.Count == 0 ? "],\n" : "\n  ],\n");
        text.Append("  \"lines\": [");
        for (var i = 0; i < lines.Count; i++)
        {
            var l = lines[i];
            text.Append(i == 0 ? "\n" : ",\n").Append("    {\"field\": ").Append(Str(l.Field)).Append(", \"maps\": [")
                .Append(string.Join(", ", l.Maps.Select(Int))).Append("], \"chapter\": ").Append(Opt(l.Chapter))
                .Append(", \"check\": ").Append(Str(l.Check)).Append(", \"detail\": ").Append(Str(l.Detail)).Append('}');
        }
        text.Append(lines.Count == 0 ? "]" : "\n  ]");
        if (quests.Count > 0)
        {
            text.Append(",\n  \"questTargets\": ").Append(TargetCounts(quests));
            text.Append(",\n  \"quests\": [");
            for (var i = 0; i < quests.Count; i++)
            {
                var q = quests[i];
                text.Append(i == 0 ? "\n" : ",\n").Append("    {\"quest\": ").Append(Int(q.Quest)).Append(", \"kind\": ").Append(Str(q.Kind))
                    .Append(", \"chapter\": ").Append(Opt(q.Chapter)).Append(", \"dungeon\": ").Append(q.Dungeon ? "true" : "false")
                    .Append(", \"giver\": ").Append(End(q.Giver)).Append(", \"travel\": ").Append(OptStr(q.Travel))
                    .Append(", \"travelReleased\": ").Append(q.TravelReleased is { } r ? (r ? "true" : "false") : "null")
                    .Append(", \"target\": ").Append(End(q.Target)).Append(", \"turnIn\": ").Append(Str(q.TurnIn)).Append('}');
            }
            text.Append("\n  ]");
        }
        if (areas.Count > 0)
        {
            text.Append(",\n  \"enemyAreas\": [").AppendJoin(",", areas.Select(Area)).Append("\n  ]");
        }
        return text.Append("\n}\n").ToString();
    }

    /// <summary>Writes (or with <c>--check</c> compares) the report under <paramref name="root"/>; 0 done or current,
    /// 1 stale or no world model, 2 a usage error.</summary>
    public static int Run(IReadOnlyList<string> args, string root, TextWriter output, TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);
        var check = false;
        string? waypoints = null;
        for (var i = 0; i < args.Count; i++)
        {
            if (args[i] == "--check")
            {
                check = true;
            }
            else if (args[i] == "--waypoints" && i + 1 < args.Count)
            {
                waypoints = args[++i];
            }
            else
            {
                error.WriteLine(Usage);
                return 2;
            }
        }
        if (!Directory.Exists(Path.Combine(root, WorldModel.Folder)))
        {
            error.WriteLine($"no {WorldModel.Folder} under {root}");
            return 1;
        }
        var (json, lines, quests) = Text(Inputs(root, waypoints));
        var path = Path.Combine(root, ReportPath);
        if (check)
        {
            if (!File.Exists(path) || File.ReadAllText(path).ReplaceLineEndings("\n") != json)
            {
                error.WriteLine($"{ReportPath} is stale: run `dotnet run --project tools/Metaphor.FieldGeometry -c Release -- --guidance-report`");
                return 1;
            }
            output.WriteLine($"{ReportPath} is current");
            return 0;
        }
        if (waypoints is null)
        {
            File.WriteAllText(path, json, new UTF8Encoding(false));
        }
        foreach (var line in lines)
        {
            output.WriteLine(line);
        }
        foreach (var total in Totals(lines))
        {
            output.WriteLine(total);
        }
        output.WriteLine("quest targets: " + TargetCounts(quests));
        return 0;
    }

    /// <summary>The summary lines: a total per check, then per chapter.</summary>
    public static IEnumerable<string> Totals(IReadOnlyList<GuidanceLine> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        foreach (var check in GuidanceReport.Checks)
        {
            yield return string.Create(CultureInfo.InvariantCulture,
                $"total {check}: {lines.Count(l => l.Check == check)} lines on {lines.Where(l => l.Check == check).Select(l => l.Field).Distinct().Count()} fields");
        }
        foreach (var chapter in lines.Where(l => l.Chapter is not null).GroupBy(l => l.Chapter!.Value).OrderBy(g => g.Key))
        {
            yield return string.Create(CultureInfo.InvariantCulture, $"chapter {chapter.Key}: ") + string.Join(", ",
                GuidanceReport.Checks.Select(c => string.Create(CultureInfo.InvariantCulture, $"{c} {chapter.Count(l => l.Check == c)}")));
        }
    }

    private static string Area(EnemyArea a)
    {
        static string Names(IReadOnlyList<string> names) => "[" + string.Join(", ", names.Select(Str)) + "]";
        static string Range((int Min, int Max)? r) => r is { } x ? $"[{Int(x.Min)}, {Int(x.Max)}]" : "null";
        return $"\n    {{\"field\": {Str(a.Field)}, \"maps\": [{string.Join(", ", a.Maps.Select(Int))}], " +
            $"\"chapter\": {Opt(a.Chapter)}, \"area\": {Opt(a.Area)}, \"standing\": {Names(a.Standing)}, " +
            $"\"roaming\": {Names(a.Roaming)}, \"unfilled\": {Names(a.Unfilled)}, " +
            $"\"sightRadius\": {Range(a.Sight)}, \"levels\": {Range(a.Levels)}}}";
    }

    private static string End(QuestEnd e) =>
        $"{{\"field\": {OptStr(e.Field)}, \"status\": {Str(e.Status)}, \"released\": {(e.Released ? "true" : "false")}" +
        (e.Evidence is { } evidence ? $", \"evidence\": {Str(evidence)}}}" : "}");

    /// <summary>How many quests' targets each status holds, in the status order, as a JSON object.</summary>
    public static string TargetCounts(IReadOnlyList<QuestReach> quests)
    {
        ArgumentNullException.ThrowIfNull(quests);
        return "{" + string.Join(", ", quests.GroupBy(q => q.Target.Status).OrderBy(g => System.Array.IndexOf(GuidanceQuests.Order, g.Key))
            .Select(g => $"{Str(g.Key)}: {Int(g.Count())}")) + "}";
    }

    private static string Counts(IReadOnlyList<GuidanceLine> lines) => "{" + string.Join(", ",
        GuidanceReport.Checks.Select(c => $"{Str(c)}: {Int(lines.Count(l => l.Check == c))}")) + "}";
}
