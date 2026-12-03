using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace Metaphor.ScriptTable;

/// <summary>Writes the table as JSON Lines and CSV, and its summary as text, into one folder.</summary>
public static class ScriptTableWriter
{
    /// <summary>The table's columns, in the CSV's order and the JSON's property names.</summary>
    public const string Header = "scene,source,order,label,speakerId,speakerName,text,startFrame,voice";

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        // A local file for people and scripts to read; the text keeps its own characters.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>Writes <c>script-table.jsonl</c>, <c>script-table.csv</c>, <c>evt-timeline.jsonl</c> (one
    /// <see cref="TimelineRow"/> per command, #1016) and <c>summary.txt</c> into <paramref name="folder"/>, replacing
    /// them.</summary>
    public static void Write(ScriptTableResult table, string folder)
    {
        ArgumentNullException.ThrowIfNull(table);
        var utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
        WriteJsonLines(Path.Combine(folder, "script-table.jsonl"), table.Rows, utf8);
        WriteJsonLines(Path.Combine(folder, "evt-timeline.jsonl"), table.Timeline, utf8);
        using (var csv = new StreamWriter(Path.Combine(folder, "script-table.csv"), false, utf8))
        {
            csv.Write(Header + "\n");
            foreach (var row in table.Rows)
            {
                string?[] fields =
                [
                    row.Scene, row.Source, row.Order.ToString(CultureInfo.InvariantCulture), row.Label, row.SpeakerId,
                    row.SpeakerName, row.Text, row.StartFrame?.ToString(CultureInfo.InvariantCulture), row.Voice,
                ];
                csv.Write(string.Join(',', fields.Select(CsvField)) + "\n");
            }
        }
        File.WriteAllText(Path.Combine(folder, "summary.txt"), Summary(table.Summary), utf8);
    }

    private static void WriteJsonLines<T>(string file, IEnumerable<T> rows, Encoding encoding)
    {
        using var jsonl = new StreamWriter(file, false, encoding);
        foreach (var row in rows)
        {
            jsonl.Write(JsonSerializer.Serialize(row, Json));
            jsonl.Write('\n');
        }
    }

    /// <summary>A CSV field: quoted, with quotes doubled, when it holds a comma, quote or line break; empty for null.
    /// </summary>
    public static string CsvField(string? value) =>
        value is null ? "" :
        value.AsSpan().IndexOfAny(",\"\r\n") >= 0 ? "\"" + value.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"" :
        value;

    /// <summary>The summary as text: counts only, never a line of the game's text.</summary>
    public static string Summary(ScriptSummary summary)
    {
        ArgumentNullException.ThrowIfNull(summary);
        var text = new StringBuilder();
        var scenes = string.Join(", ", summary.ScenesBySource.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p =>
            string.Create(CultureInfo.InvariantCulture, $"{p.Key} {p.Value}")));
        text.Append(CultureInfo.InvariantCulture, $"scenes: {summary.ScenesBySource.Values.Sum()} ({scenes})\n");
        text.Append(CultureInfo.InvariantCulture, $"lines: {summary.Lines}\n");
        text.Append(CultureInfo.InvariantCulture, $"with timing: {summary.WithTiming}, without: {summary.Lines - summary.WithTiming}\n");
        text.Append(CultureInfo.InvariantCulture, $"with speaker: {summary.WithSpeaker}, without: {summary.Lines - summary.WithSpeaker}\n");
        text.Append(CultureInfo.InvariantCulture, $"with voice: {summary.WithVoice}, without: {summary.Lines - summary.WithVoice}\n");
        text.Append(CultureInfo.InvariantCulture, $"evt lines no timeline command shows: {summary.MessagesNotInTimeline}\n");
        text.Append(CultureInfo.InvariantCulture, $"timeline lines with no message: {summary.TimelineLinesWithNoMessage}\n");
        text.Append(CultureInfo.InvariantCulture, $"EVT or msg files that couldn't be read or parsed: {summary.UnreadableFiles}\n");
        text.Append(CultureInfo.InvariantCulture, $"timeline commands (evt-timeline.jsonl): {summary.TimelineCommands}\n");
        text.Append("msg-only and movie scenes have no timeline: file order, no start frame.\n");
        text.Append("startFrame is in timeline frames; their length in seconds is unverified, so none is given.\n");
        return text.ToString();
    }
}
