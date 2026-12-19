using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Metaphor.StoryFlags;

/// <summary>A row of <c>row-setters.json</c> as the played order needs it: the row, the flag whose set ends it
/// (<c>later</c> when it has one, else <c>endedBy</c>), and its setters' fields and triggers.</summary>
public sealed record PredictedRow(int Row, int Ends, IReadOnlyList<string> Fields, IReadOnlyList<string> Triggers);

/// <summary>One <c>story</c> line of a dev trail (#1598): the flags it says were set since the last snapshot, what took
/// it (a scene id, or <c>map</c>), the field and objective row the trail's header gave, and whether the list was cut
/// short (<c>more</c>).</summary>
public sealed record TrailStory(long Ms, string What, string? Field, int? Row, IReadOnlySet<int> Set, bool Cut);

/// <summary>A predicted row's end as played: the snapshot whose list first held its flag, and whether that snapshot's
/// field is a setter's (<c>field</c>), none of them (<c>elsewhere</c>), or the setters name no field
/// (<c>unplaced</c>).</summary>
public sealed record PlayedRow(PredictedRow Row, TrailStory Seen, string Verdict);

/// <summary>The comparison: the rows seen ended, in the order seen, and how many snapshots were cut short.</summary>
public sealed record PlayedOrderResult(int Rows, IReadOnlyList<PlayedRow> Ended, int CutSnapshots)
{
    /// <summary>Whether the rows ended in the predicted order (row numbers rising as seen; two in one snapshot count as
    /// in order).</summary>
    public bool InOrder => Ended.Zip(Ended.Skip(1)).All(p => p.First.Row.Row <= p.Second.Row.Row || p.First.Seen == p.Second.Seen);
}

/// <summary>Step 6 of #1870: compares the order <c>row-setters.json</c> predicts with a played new game's story flag
/// changes, as a dev trail's <c>story</c> lines record them. A trail is local only (it holds game text); this reads
/// one and prints numbers and ids.</summary>
public static class PlayedOrder
{
    /// <summary>The rows of a <c>row-setters.json</c> document.</summary>
    public static IReadOnlyList<PredictedRow> Rows(string json)
    {
        using var document = JsonDocument.Parse(json);
        List<PredictedRow> rows = [];
        foreach (var row in document.RootElement.GetProperty("rows").EnumerateArray())
        {
            var ends = Text(row, "later") ?? Text(row, "endedBy");
            if (ends is null || !TryFlag(ends, out var flag))
            {
                continue;
            }
            var setters = row.GetProperty("setters").EnumerateArray().ToList();
            rows.Add(new(row.GetProperty("row").GetInt32(), flag,
                [.. setters.Select(s => Text(s, "field")).OfType<string>().Distinct(StringComparer.Ordinal)],
                [.. setters.Select(s => Text(s, "trigger")).OfType<string>().Distinct(StringComparer.Ordinal)]));
        }
        return rows;
    }

    /// <summary>The <c>story</c> lines of a trail's JSON lines; lines that aren't JSON or aren't <c>story</c> are
    /// skipped.</summary>
    public static IReadOnlyList<TrailStory> Story(IEnumerable<string> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        List<TrailStory> story = [];
        foreach (var line in lines)
        {
            if (!line.Contains("\"story\"", StringComparison.Ordinal))
            {
                continue;
            }
            try
            {
                using var document = JsonDocument.Parse(line);
                var root = document.RootElement;
                if (Text(root, "why") != "story")
                {
                    continue;
                }
                var data = root.TryGetProperty("data", out var d) && d.ValueKind == JsonValueKind.Object ? d : default;
                var set = new HashSet<int>();
                foreach (var name in (data.ValueKind == JsonValueKind.Object ? Text(data, "set") : null)?.Split(',') ?? [])
                {
                    if (TryFlag(name, out var flag))
                    {
                        set.Add(flag);
                    }
                }
                var row = root.TryGetProperty("row", out var r) && r.ValueKind == JsonValueKind.Number ? r.GetInt32() : (int?)null;
                story.Add(new(root.GetProperty("ms").GetInt64(), Text(root, "what") ?? "", Text(root, "field"), row, set,
                    data.ValueKind == JsonValueKind.Object && data.TryGetProperty("more", out _)));
            }
            catch (JsonException)
            {
                // Not a trail line.
            }
        }
        return story;
    }

    /// <summary>The new game in <paramref name="story"/>: each run of lines from an objective row 0 while the row
    /// neither falls nor passes the last predicted row and no snapshot is cut short (a load does one of these; the
    /// new game's own reset, the run's first line, may be cut), and of those the one that ends the most rows (the
    /// last, on a tie); compared with <paramref name="rows"/>.</summary>
    public static PlayedOrderResult Compare(IReadOnlyList<PredictedRow> rows, IReadOnlyList<TrailStory> story)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(story);
        var last = rows.Count == 0 ? 0 : rows.Max(r => r.Row) + 1;
        PlayedOrderResult best = new(rows.Count, [], 0);
        for (var start = 0; start < story.Count; start++)
        {
            if (story[start].Row != 0 || (start > 0 && story[start - 1].Row == 0))
            {
                continue;
            }
            var end = start + 1;
            while (end < story.Count && story[end].Row is { } row && row >= story[end - 1].Row && row <= last &&
                !story[end].Cut)
            {
                end++;
            }
            var run = story.Skip(start).Take(end - start).ToList();
            var ended = Ended(rows, run);
            if (ended.Count >= best.Ended.Count)
            {
                best = new(rows.Count, ended, run.Count(s => s.Cut));
            }
        }
        return best;
    }

    private static List<PlayedRow> Ended(IReadOnlyList<PredictedRow> rows, List<TrailStory> run)
    {
        List<PlayedRow> ended = [];
        foreach (var row in rows)
        {
            if (run.FirstOrDefault(s => s.Set.Contains(row.Ends)) is not { } seen)
            {
                continue;
            }
            var verdict = row.Fields.Count == 0 ? "unplaced"
                : seen.Field is not null && row.Fields.Contains(seen.Field, StringComparer.Ordinal) ? "field" : "elsewhere";
            ended.Add(new(row, seen, verdict));
        }
        return [.. ended.OrderBy(e => e.Seen.Ms).ThenBy(e => e.Row.Row)];
    }

    /// <summary>One line per row seen ended, then the summary.</summary>
    public static string Report(PlayedOrderResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        var text = new StringBuilder();
        foreach (var e in result.Ended)
        {
            text.Append(CultureInfo.InvariantCulture,
                $"row {e.Row.Row} ended by 0x{e.Row.Ends:x} at {e.Seen.What} on {e.Seen.Field ?? "?"}: {e.Verdict}");
            text.Append(e.Verdict == "field" ? "" : $" (setters: {Join(e.Row.Fields)}; {Join(e.Row.Triggers)})").Append('\n');
        }
        text.Append(CultureInfo.InvariantCulture,
            $"rows ended {result.Ended.Count} of {result.Rows}; in predicted order: {(result.InOrder ? "yes" : "no")}; " +
            $"at a setter's field {Count(result, "field")}, elsewhere {Count(result, "elsewhere")}, " +
            $"unplaced {Count(result, "unplaced")}; snapshots cut short {result.CutSnapshots}\n");
        return text.ToString();
    }

    private static int Count(PlayedOrderResult result, string verdict) => result.Ended.Count(e => e.Verdict == verdict);

    private static string Join(IReadOnlyList<string> names) => names.Count == 0 ? "none" : string.Join(',', names);

    internal static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    internal static bool TryFlag(string text, out int flag) =>
        int.TryParse(text.StartsWith("0x", StringComparison.Ordinal) ? text[2..] : "", NumberStyles.HexNumber,
            CultureInfo.InvariantCulture, out flag);
}
