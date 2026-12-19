using System.Globalization;
using System.Text;
using System.Text.Json;
using Metaphor.Core.Music;

namespace Metaphor.BgmCues;

/// <summary>One 10-s-window run of the soundtrack analysis' key estimate: <paramref name="Tonic"/> 0 (C) to 11 (B), and
/// <paramref name="Margin"/>, its smallest lead over the runner-up key.</summary>
public sealed record KeySegment(double StartS, double EndS, int Tonic, bool Minor, double Margin);

/// <summary>One soundtrack track as the #1159 analysis measured it: its length, librosa's tempo for the whole track and
/// per 10-s window, its key and its key segments, in seconds from the track's start
/// (docs/raw-sources/metaphor-soundtrack-analysis-per-track-2026-12-18.md).</summary>
public sealed record SoundtrackTrack(
    int Track, double DurationS, double Bpm, IReadOnlyList<double> WindowBpms, int Tonic, bool Minor,
    IReadOnlyList<KeySegment> Segments);

/// <summary>A <c>bgm.acb</c> cue matched to soundtrack track <paramref name="Track"/>, as sure as
/// <paramref name="Match"/> says.</summary>
public sealed record SoundtrackMatch(int Cue, int Track, string Match);

/// <summary>A row of <c>data/music/bgm-tempo.json</c>. <paramref name="TempoFrom"/> is <c>acb</c> for a
/// <c>BeatSyncInfoTable</c> tempo, <c>soundtrack</c> for one this tool worked out from a matched track and the loop.
/// </summary>
public sealed record TempoRow(
    int Cue, double Bpm, int BeatsPerBar, double BeatStartS, double LoopStartS, double LoopEndS, double LoopBars,
    bool Sync, IReadOnlyList<MusicKey>? Keys, string TempoFrom);

/// <summary>Puts the soundtrack analysis' tempo and keys on the <c>bgm.acb</c> cues they were matched to (#1615,
/// docs/findings/bgm-cue-soundtrack-keys.md). Soundtrack time is taken as cue time from the cue's start, so only the
/// first pass up to the loop's end is read; what plays after it repeats the loop.</summary>
public static class SoundtrackKeys
{
    /// <summary>A key segment whose margin is under this is weak (the producer's caveat); the track's key stands in.</summary>
    public const double StrongMargin = 0.05;

    /// <summary>A loop within this many bars of a whole number keeps its beat grid (the beat-grid finding's rule).</summary>
    public const double WholeBars = 0.01;

    /// <summary>The looser fit for an ACB tempo the matched track's own tempo agrees with: a second source.</summary>
    public const double WholeBarsAgreed = 0.025;

    /// <summary>A soundtrack-derived grid assumes this many beats a bar <c>[NEEDS VERIFICATION]</c>.</summary>
    public const int BeatsPerBar = 4;

    // librosa's tempo is 60 × 22,050 / 512 / lag: the figure stands for a lag, so for any tempo within half a lag of it.
    private const double FramesPerMinute = 60.0 * 22050 / 512;

    private static readonly string[] Names = ["C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B"];

    /// <summary>Whether <paramref name="bpm"/>, or twice or half it, is within librosa's step of any of
    /// <paramref name="figures"/>; only <paramref name="bpm"/> itself when not <paramref name="octaves"/>.</summary>
    public static bool TempoFits(double bpm, IEnumerable<double> figures, bool octaves = true)
    {
        ArgumentNullException.ThrowIfNull(figures);
        foreach (var figure in figures)
        {
            if (figure <= 0)
            {
                continue;
            }
            var lag = Math.Round(FramesPerMinute / figure);
            var low = FramesPerMinute / (lag + 0.5);
            var high = FramesPerMinute / (lag - 0.5);
            if ((octaves ? new[] { bpm, bpm * 2, bpm / 2 } : [bpm]).Any(b => b >= low && b <= high))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>The whole-number tempos from 60 to 200 BPM at which a loop of <paramref name="loopS"/> seconds is a
    /// whole number of bars of <paramref name="beatsPerBar"/>, within <see cref="WholeBars"/>.</summary>
    public static IReadOnlyList<int> WholeBarTempos(double loopS, int beatsPerBar) =>
        [.. Enumerable.Range(60, 141).Where(bpm => Math.Abs(Bars(loopS, bpm, beatsPerBar) - Math.Round(Bars(loopS, bpm, beatsPerBar))) <= WholeBars)];

    /// <summary>The track's tempo for a loop: the one whole-bar tempo at the track's own tempo figure, else the one
    /// that fits any of its figures or an octave of one; null when none or several do.</summary>
    public static int? LoopTempo(SoundtrackTrack track, double loopS)
    {
        ArgumentNullException.ThrowIfNull(track);
        var whole = WholeBarTempos(loopS, BeatsPerBar);
        var direct = whole.Where(bpm => TempoFits(bpm, [track.Bpm], octaves: false)).ToList();
        if (direct.Count == 1)
        {
            return direct[0];
        }
        var figures = Figures(track);
        var fitting = whole.Where(bpm => TempoFits(bpm, figures)).ToList();
        return fitting.Count == 1 ? fitting[0] : null;
    }

    /// <summary>The cue's keys over its first pass (0 to <paramref name="loopEndS"/>): each segment's own key where its
    /// margin is at least <see cref="StrongMargin"/>, else the track's key, with runs of one key merged.</summary>
    public static IReadOnlyList<MusicKey> Keys(SoundtrackTrack track, double loopEndS)
    {
        ArgumentNullException.ThrowIfNull(track);
        var keys = new List<MusicKey>();
        foreach (var segment in track.Segments.Where(s => s.StartS < loopEndS).OrderBy(s => s.StartS))
        {
            var key = segment.Margin >= StrongMargin
                ? new MusicKey(segment.StartS, segment.Tonic, segment.Minor)
                : new MusicKey(segment.StartS, track.Tonic, track.Minor);
            if (keys.Count == 0 || keys[^1].Tonic != key.Tonic || keys[^1].Minor != key.Minor)
            {
                keys.Add(keys.Count == 0 ? key with { AtS = 0 } : key);
            }
        }
        return keys;
    }

    /// <summary>How often, second by second, the track's estimated tonic after the loop's end equals the one a loop
    /// earlier: near 1 when the track repeats the cue's loop where the cue does. Null with under 10 seconds to compare.
    /// </summary>
    public static double? LoopRepeat(SoundtrackTrack track, double loopStartS, double loopEndS, double fadeS = 6)
    {
        ArgumentNullException.ThrowIfNull(track);
        var loop = loopEndS - loopStartS;
        int compared = 0, same = 0;
        for (var s = loopEndS; s < track.DurationS - fadeS; s++)
        {
            if (TonicAt(track, s) is { } now && TonicAt(track, s - loop) is { } before)
            {
                compared++;
                same += now == before ? 1 : 0;
            }
        }
        return compared >= 10 ? (double)same / compared : null;
    }

    /// <summary>The share of other loop lengths, every 2 s from 30 s to 25 s short of the track's end, at which the
    /// track's tonics repeat less often than at this loop's (<see cref="LoopRepeat"/>): near 1 when the cue's loop
    /// stands out, about a half when any length would do as well. Null when there is nothing to compare.</summary>
    public static double? LoopRepeatRank(SoundtrackTrack track, double loopStartS, double loopEndS)
    {
        ArgumentNullException.ThrowIfNull(track);
        if (LoopRepeat(track, loopStartS, loopEndS) is not { } repeat)
        {
            return null;
        }
        var others = new List<double>();
        for (var loop = 30; loop < track.DurationS - 25; loop += 2)
        {
            if (LoopRepeat(track, 0, loop) is { } other)
            {
                others.Add(other);
            }
        }
        return others.Count == 0 ? null : (double)others.Count(o => o < repeat) / others.Count;
    }

    /// <summary>The tempo table with the matches applied: the ACB rows keep their tempo and loop, take the matched
    /// track's keys, and sync under the looser fit when the track's tempo agrees; a matched cue with no ACB row gets a
    /// row when exactly one whole-bar tempo fits its track, its first beat on the loop start. Earlier
    /// <c>soundtrack</c> rows are dropped and made again, so a rerun gives the same table.</summary>
    public static IReadOnlyList<TempoRow> Apply(
        IEnumerable<TempoRow> table, IEnumerable<SoundtrackMatch> matches, IReadOnlyDictionary<int, SoundtrackTrack> tracks,
        IReadOnlyDictionary<int, (double LoopStartS, double LoopEndS)> loops)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(matches);
        ArgumentNullException.ThrowIfNull(tracks);
        ArgumentNullException.ThrowIfNull(loops);
        var byCue = matches.Where(m => tracks.ContainsKey(m.Track)).ToDictionary(m => m.Cue, m => tracks[m.Track]);
        var rows = new List<TempoRow>();
        foreach (var row in table.Where(r => r.TempoFrom != "soundtrack"))
        {
            if (!byCue.TryGetValue(row.Cue, out var track))
            {
                rows.Add(row with { Sync = Off(row.LoopBars) <= WholeBars, Keys = null });
                continue;
            }
            var agreed = TempoFits(row.Bpm, Figures(track));
            var sync = Off(row.LoopBars) <= (agreed ? WholeBarsAgreed : WholeBars);
            rows.Add(row with { Sync = sync, Keys = Keys(track, row.LoopEndS) });
        }
        foreach (var (cue, track) in byCue.OrderBy(m => m.Key))
        {
            if (rows.Any(r => r.Cue == cue) || !loops.TryGetValue(cue, out var loop) || loop.LoopEndS <= loop.LoopStartS ||
                LoopTempo(track, loop.LoopEndS - loop.LoopStartS) is not { } bpm)
            {
                continue;
            }
            var bars = Math.Round(Bars(loop.LoopEndS - loop.LoopStartS, bpm, BeatsPerBar), 3);
            rows.Add(new(cue, bpm, BeatsPerBar, loop.LoopStartS, loop.LoopStartS, loop.LoopEndS, bars, true,
                Keys(track, loop.LoopEndS), "soundtrack"));
        }
        return [.. rows.OrderBy(r => r.Cue)];
    }

    /// <summary>The tracks in a <c>soundtrack-analysis.json</c> export, by track number; a track without a number,
    /// a duration, a tempo or a key is left out, and so is a segment without a known key.</summary>
    public static IReadOnlyDictionary<int, SoundtrackTrack> ParseAnalysis(Stream json)
    {
        ArgumentNullException.ThrowIfNull(json);
        using var document = JsonDocument.Parse(json);
        var tracks = new Dictionary<int, SoundtrackTrack>();
        if (!document.RootElement.TryGetProperty("tracks", out var list) || list.ValueKind != JsonValueKind.Array)
        {
            return tracks;
        }
        foreach (var t in list.EnumerateArray())
        {
            if (Number(t, "track") is not { } number || Number(t, "duration_s") is not { } duration ||
                Number(t, "bpm") is not { } bpm || Tonic(t, "key") is not { } tonic)
            {
                continue;
            }
            var windows = Array(t, "tempo_windows_10s").Select(w => Number(w, "bpm")).OfType<double>().ToList();
            var segments = Array(t, "key_segments")
                .Select(s => Number(s, "start_s") is { } start && Number(s, "end_s") is { } end && Tonic(s, "key") is { } key
                    ? new KeySegment(start, end, key, Minor(s), Number(s, "margin_min") ?? 0)
                    : null)
                .OfType<KeySegment>()
                .ToList();
            tracks[(int)number] = new((int)number, duration, bpm, windows, tonic, Minor(t), segments);
        }
        return tracks;
    }

    /// <summary>The matches in <c>data/music/bgm-soundtrack-map.json</c>.</summary>
    public static IReadOnlyList<SoundtrackMatch> ParseMatches(Stream json)
    {
        ArgumentNullException.ThrowIfNull(json);
        using var document = JsonDocument.Parse(json);
        return [.. Array(document.RootElement, "matches")
            .Select(m => Number(m, "cue") is { } cue && Number(m, "track") is { } track
                ? new SoundtrackMatch((int)cue, (int)track, m.TryGetProperty("match", out var x) ? x.GetString() ?? "" : "")
                : null)
            .OfType<SoundtrackMatch>()];
    }

    /// <summary>The rows of <c>data/music/bgm-tempo.json</c>, with its header properties other than <c>cues</c>.</summary>
    public static (IReadOnlyList<(string Name, string Json)> Header, IReadOnlyList<TempoRow> Rows) ParseTable(Stream json)
    {
        ArgumentNullException.ThrowIfNull(json);
        using var document = JsonDocument.Parse(json);
        var header = document.RootElement.EnumerateObject().Where(p => p.Name != "cues")
            .Select(p => (p.Name, p.Value.GetRawText())).ToList();
        var shipped = MusicTracks.Parse(new MemoryStream(Encoding.UTF8.GetBytes(document.RootElement.GetRawText())));
        var rows = new List<TempoRow>();
        foreach (var row in Array(document.RootElement, "cues"))
        {
            if (Number(row, "cue") is not { } cue || !shipped.TryGetValue((int)cue, out var track))
            {
                continue;
            }
            var from = row.TryGetProperty("tempoFrom", out var f) && f.GetString() is { } source ? source : "acb";
            rows.Add(new(track.Cue, track.Bpm, track.BeatsPerBar, track.BeatStartS, track.LoopStartS ?? 0,
                track.LoopEndS ?? 0, Number(row, "loopBars") ?? 0, track.Sync, track.Keys.Count > 0 ? track.Keys : null, from));
        }
        return (header, rows);
    }

    /// <summary>The tempo table as the repository keeps it: the header, then one cue a line.</summary>
    public static string Write(IEnumerable<(string Name, string Json)> header, IEnumerable<TempoRow> rows)
    {
        ArgumentNullException.ThrowIfNull(header);
        ArgumentNullException.ThrowIfNull(rows);
        var text = new StringBuilder("{\n");
        foreach (var (name, json) in header)
        {
            text.Append("  \"").Append(name).Append("\": ").Append(json).Append(",\n");
        }
        text.Append("  \"cues\": [\n");
        text.AppendJoin(",\n", rows.Select(Row));
        return text.Append("\n  ]\n}\n").ToString();
    }

    private static string Row(TempoRow row)
    {
        var keys = row.Keys is { Count: > 0 } list
            ? "[" + string.Join(", ", list.Select(k => $"{{ \"atS\": {F(k.AtS, "0.###")}, \"tonic\": {k.Tonic}, \"minor\": {B(k.Minor)} }}")) + "]"
            : "null";
        return $"    {{ \"cue\": {row.Cue}, \"bpm\": {F(row.Bpm, "0.###")}, \"beatsPerBar\": {row.BeatsPerBar}, " +
            $"\"beatStartS\": {F(row.BeatStartS, "0.###")}, \"loopStartS\": {F(row.LoopStartS, "0.000")}, " +
            $"\"loopEndS\": {F(row.LoopEndS, "0.000")}, \"loopBars\": {F(row.LoopBars, "0.000")}, \"sync\": {B(row.Sync)}, " +
            $"\"tempoFrom\": \"{row.TempoFrom}\", \"keys\": {keys} }}";
    }

    private static double Bars(double loopS, double bpm, int beatsPerBar) => loopS * bpm / 60 / beatsPerBar;

    private static double Off(double bars) => Math.Abs(bars - Math.Round(bars));

    private static IEnumerable<double> Figures(SoundtrackTrack track) => track.WindowBpms.Prepend(track.Bpm);

    private static int? TonicAt(SoundtrackTrack track, double s) =>
        track.Segments.FirstOrDefault(g => g.StartS <= s && s < g.EndS)?.Tonic;

    private static string F(double value, string format) => value.ToString(format, CultureInfo.InvariantCulture);

    private static string B(bool value) => value ? "true" : "false";

    private static List<JsonElement> Array(JsonElement element, string property) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(property, out var list) &&
        list.ValueKind == JsonValueKind.Array ? [.. list.EnumerateArray()] : [];

    private static double? Number(JsonElement element, string property) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(property, out var value) &&
        value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out var number) && double.IsFinite(number) ? number : null;

    private static int? Tonic(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String &&
        System.Array.IndexOf(Names, value.GetString()) is var index and >= 0 ? index : null;

    private static bool Minor(JsonElement element) =>
        element.TryGetProperty("mode", out var mode) && mode.ValueKind == JsonValueKind.String && mode.GetString() == "minor";
}
