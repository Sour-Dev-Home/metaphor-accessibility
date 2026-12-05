using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace Metaphor.BgmCues;

/// <summary>Writes the cue table as <c>bgm-cues.csv</c> (one row per cue, the first waveform's figures, and an empty
/// <c>soundtrack_track</c> column the maintainer fills) and <c>bgm-cues.jsonl</c> (every field and waveform).
/// <c>two_loops_s</c> is the intro plus the loop twice, a guess at a soundtrack cut's length to match against before
/// its fade-out.</summary>
public static class BgmCueWriter
{
    /// <summary>The CSV's header row.</summary>
    public const string CsvHeader =
        "cue_id,cue_name,length_ms,waveforms,stream_awb_ids,sample_rate,duration_s,loop_start_s,loop_end_s,two_loops_s,bpm,beats_per_bar,soundtrack_track";

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>Writes both files into <paramref name="folder"/>.</summary>
    public static void Write(IReadOnlyList<BgmCue> cues, string folder)
    {
        ArgumentNullException.ThrowIfNull(cues);
        var utf8 = new UTF8Encoding(false);
        File.WriteAllText(Path.Combine(folder, "bgm-cues.csv"), Csv(cues), utf8);
        File.WriteAllText(Path.Combine(folder, "bgm-cues.jsonl"),
            string.Concat(cues.Select(cue => JsonSerializer.Serialize(cue, Json) + "\n")), utf8);
    }

    /// <summary>The CSV text, header first, one line per cue, <c>\n</c> line ends.</summary>
    public static string Csv(IReadOnlyList<BgmCue> cues)
    {
        ArgumentNullException.ThrowIfNull(cues);
        var text = new StringBuilder(CsvHeader).Append('\n');
        foreach (var cue in cues)
        {
            var wave = cue.Waves.Count > 0 ? cue.Waves[0] : null;
            string? Seconds(long? samples) =>
                samples is { } s && wave is { SampleRate: > 0 } w ? (s / (double)w.SampleRate).ToString("0.000", CultureInfo.InvariantCulture) : null;
            string?[] fields =
            [
                Invariant(cue.CueId),
                cue.Name,
                Invariant(cue.LengthMs),
                Invariant(cue.Waves.Count),
                string.Join(';', cue.Waves.Select(w => w.StreamAwbId is { } id ? Invariant(id) : "-")),
                Invariant(wave?.SampleRate),
                Seconds(wave?.Samples),
                Seconds(wave?.LoopStart),
                Seconds(wave?.LoopEnd),
                Seconds(wave?.LoopStart + 2 * (wave?.LoopEnd - wave?.LoopStart)),
                cue.Beat?.Bpm.ToString("0.###", CultureInfo.InvariantCulture),
                Invariant(cue.Beat?.BeatsPerBar),
                null,
            ];
            text.Append(string.Join(',', fields.Select(CsvField))).Append('\n');
        }
        return text.ToString();
    }

    /// <summary>A CSV field, quoted when it holds a comma, quote or line break.</summary>
    public static string CsvField(string? value) =>
        value is null ? "" :
        value.AsSpan().IndexOfAny(",\"\n\r") >= 0 ? "\"" + value.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"" :
        value;

    /// <summary>A one-paragraph summary: how many cues, named, with waveforms, looping and with a tempo.</summary>
    public static string Summary(IReadOnlyList<BgmCue> cues)
    {
        ArgumentNullException.ThrowIfNull(cues);
        return string.Create(CultureInfo.InvariantCulture,
            $"cues: {cues.Count}\nnamed: {cues.Count(c => c.Name is not null)}\nwith waveforms: {cues.Count(c => c.Waves.Count > 0)}\n" +
            $"with loop points: {cues.Count(c => c.Waves.Any(w => w.LoopEnd is not null))}\nwith a tempo: {cues.Count(c => c.Beat is not null)}\n");
    }

    private static string? Invariant(long? value) => value?.ToString(CultureInfo.InvariantCulture);
}
