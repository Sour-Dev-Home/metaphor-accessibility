using System.Globalization;

namespace Metaphor.SpeechTimingReport;

/// <summary>How a line ended, as far as the log and the estimates tell.</summary>
public enum Outcome
{
    /// <summary>Still waiting or speaking when the log ends: not counted.</summary>
    Pending,

    /// <summary>Heard to its end.</summary>
    Full,

    /// <summary>Cut while it was speaking.</summary>
    Cut,

    /// <summary>Never started: dropped by the speech policy, or cut before its turn in the backend's queue.</summary>
    Dropped,
}

/// <summary>One spoken line's life in a <c>speech-timing.txt</c> (#1462), with what the log states and what the report
/// estimates.</summary>
public sealed class TimedLine
{
    public required long Id { get; init; }
    public required long QueuedAt { get; init; }
    public required string Context { get; init; }
    public required string Kind { get; init; }
    public required string Text { get; init; }
    public required int Chars { get; init; }
    public required int Words { get; init; }

    /// <summary>When it was handed to the backend.</summary>
    public long? SentAt { get; set; }

    /// <summary>When it started: logged (<see cref="StartExact"/>) or estimated from the lines ahead of it.</summary>
    public long? StartAt { get; set; }
    public bool StartExact { get; set; }

    /// <summary>When the backend reported speech had ended, where it could tell: the end of the last line of the
    /// group it ended (<see cref="EndsFinishedGroup"/>), and no later than the end of the others.</summary>
    public long? FinishedAt { get; set; }
    public bool EndsFinishedGroup { get; set; }

    public long? CutAt { get; set; }
    public string? CutBy { get; set; }

    /// <summary>Its place among the lines one cut ended, and how many there were.</summary>
    public int CutPlace { get; set; }
    public int CutGroup { get; set; }

    /// <summary>Whether the backend was seen speaking just before the cut (<c>speaking=yes</c>).</summary>
    public bool CutSpeaking { get; set; }

    public string? DroppedWhy { get; set; }

    public Outcome Outcome { get; set; }

    /// <summary>Whether <see cref="Outcome"/> is estimated rather than stated by the log.</summary>
    public bool OutcomeEstimated { get; set; }

    /// <summary>When it stopped holding the player up: its end, cut or drop.</summary>
    public long EndAt { get; set; }

    /// <summary>Words not heard: whole for a dropped line, estimated from the time it had for a cut one.</summary>
    public int WordsLost { get; set; }
}

/// <summary>One run's <c>speech-timing.txt</c>, parsed and resolved: each line's start, end and outcome, estimating what
/// the log can't state at <see cref="MsPerChar"/>. Prism reports neither a line's start behind others nor its progress
/// (<c>docs/raw-sources/prism-speech-progress-2026-12-03.md</c>), so those are estimates.</summary>
public sealed class TimingSession
{
    private TimingSession(string name)
    {
        Name = name;
    }

    /// <summary>The log's file name, without its folder.</summary>
    public string Name { get; }

    public List<TimedLine> Lines { get; } = [];

    /// <summary>Each press read: when, and how many.</summary>
    public List<(long At, int Count)> Presses { get; } = [];

    /// <summary>Lines the parser couldn't read.</summary>
    public int Unreadable { get; private set; }

    /// <summary>The estimated speaking time per character, in ms.</summary>
    public double MsPerChar { get; private set; }

    /// <summary>The last stamp in the log.</summary>
    public long EndOfLog { get; private set; }

    /// <summary>Durations of lines that started and finished alone, per character, from which a rate can be measured.
    /// </summary>
    public IReadOnlyList<double> MeasuredMsPerChar { get; private set; } = [];

    /// <summary>The shortest line, in characters, whose measured time counts towards the rate: the backend reports an
    /// end only <c>PacedBackend.Settle</c> (300 ms) after a line starts, so a short line's time is mostly that.</summary>
    public const int MeasuredMinChars = 20;

    /// <summary>Parses <paramref name="lines"/>; call <see cref="Resolve"/> before reading outcomes.</summary>
    public static TimingSession Parse(string name, IEnumerable<string> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        var session = new TimingSession(name);
        var byId = new Dictionary<long, TimedLine>();
        var measured = new List<double>();
        foreach (var raw in lines)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                continue;
            }
            if (!TryRead(raw, out var at, out var kind, out var fields, out var text))
            {
                session.Unreadable++;
                continue;
            }
            session.EndOfLog = Math.Max(session.EndOfLog, at);
            switch (kind)
            {
                case "queued" when Long(fields, "id") is { } id:
                    var queued = new TimedLine
                    {
                        Id = id,
                        QueuedAt = at,
                        Context = fields.GetValueOrDefault("ctx", "other"),
                        Kind = fields.GetValueOrDefault("kind", "none"),
                        Text = text ?? "",
                        Chars = (int)(Long(fields, "chars") ?? (text?.Length ?? 0)),
                        Words = (int)(Long(fields, "words") ?? 0),
                    };
                    byId[id] = queued;
                    session.Lines.Add(queued);
                    break;
                case "started" when Find(byId, fields, "id") is { } line:
                    line.SentAt = at;
                    line.StartAt = at;
                    line.StartExact = true;
                    break;
                case "sent" when Find(byId, fields, "id") is { } line:
                    line.SentAt = at;
                    break;
                case "finished":
                    var finished = Ids(byId, fields);
                    for (var i = 0; i < finished.Count; i++)
                    {
                        finished[i].FinishedAt = at;
                        finished[i].EndsFinishedGroup = i == finished.Count - 1;
                    }
                    if (finished.Count == 1 && finished[0] is { StartExact: true, StartAt: { } start } alone
                        && alone.Chars >= MeasuredMinChars)
                    {
                        measured.Add((double)(at - start) / alone.Chars);
                    }
                    break;
                case "cut":
                    var cut = Ids(byId, fields);
                    for (var i = 0; i < cut.Count; i++)
                    {
                        cut[i].CutAt = at;
                        cut[i].CutBy = fields.GetValueOrDefault("by", "?");
                        cut[i].CutPlace = i;
                        cut[i].CutGroup = cut.Count;
                        cut[i].CutSpeaking = fields.GetValueOrDefault("speaking") == "yes";
                    }
                    break;
                case "dropped" when Find(byId, fields, "id") is { } line:
                    line.DroppedWhy = fields.GetValueOrDefault("why", "?");
                    line.EndAt = at;
                    break;
                case "press":
                    session.Presses.Add((at, (int)(Long(fields, "n") ?? 1)));
                    break;
                case "progress":
                    // Whether the backend can tell; each cut says what it saw.
                    break;
                default:
                    session.Unreadable++;
                    break;
            }
        }
        session.MeasuredMsPerChar = measured;
        return session;
    }

    /// <summary>Settles each line's start, end and outcome at <paramref name="msPerChar"/>.</summary>
    public void Resolve(double msPerChar)
    {
        MsPerChar = msPerChar;
        long freeAt = 0; // When the backend's line before the next one ends, estimated where not logged.
        foreach (var line in Lines.Where(l => l.SentAt is not null).OrderBy(l => l.SentAt).ThenBy(l => l.Id))
        {
            line.StartAt ??= Math.Max(line.SentAt!.Value, freeAt);
            freeAt = Ended(line) ?? Math.Min(line.StartAt.Value + Duration(line), line.CutAt ?? long.MaxValue);
        }
        foreach (var line in Lines)
        {
            Settle(line);
        }
        // A cut the backend saw while it was speaking ended some line: when the estimates say none was playing, it is
        // the last of the group that had started.
        foreach (var group in Lines.Where(l => l.CutAt is not null && l.CutSpeaking).GroupBy(l => (l.CutAt, l.CutBy)))
        {
            if (group.All(l => l.Outcome != Outcome.Cut) && group.LastOrDefault(l => l.StartAt < l.CutAt) is { } playing)
            {
                SetCut(playing);
            }
        }
    }

    /// <summary>The estimated speaking time of <paramref name="line"/>, in ms.</summary>
    public long Duration(TimedLine line)
    {
        ArgumentNullException.ThrowIfNull(line);
        return (long)Math.Round(line.Chars * MsPerChar);
    }

    // When a finished line ended: the logged end for the last of its group, else its estimated end, no later than that.
    private long? Ended(TimedLine line) => line.FinishedAt is not { } finished ? null
        : line.EndsFinishedGroup || line.StartAt is not { } start ? finished : Math.Min(start + Duration(line), finished);

    private void Settle(TimedLine line)
    {
        if (line.DroppedWhy is not null)
        {
            line.Outcome = Outcome.Dropped;
            // An exact repeat dropped unsaid was just heard, and a folded one is said in the line it joined (#1091), so
            // neither loses words.
            line.WordsLost = line.DroppedWhy is "repeat" or "folded" ? 0 : line.Words;
            return;
        }
        if (line.StartAt is not { } start)
        {
            line.Outcome = Outcome.Pending;
            line.EndAt = EndOfLog;
            return;
        }
        if (Ended(line) is { } finished)
        {
            line.Outcome = Outcome.Full;
            line.EndAt = finished;
            return;
        }
        if (line.CutAt is { } cutAt)
        {
            var exact = line.CutSpeaking && line.CutGroup == 1 && line.StartExact;
            if (exact || (start < cutAt && start + Duration(line) > cutAt))
            {
                SetCut(line);
                line.OutcomeEstimated = !exact;
                return;
            }
            line.OutcomeEstimated = true;
            if (start >= cutAt)
            {
                line.Outcome = Outcome.Dropped;
                line.DroppedWhy = "cut-before-start";
                line.WordsLost = line.Words;
                line.EndAt = cutAt;
                return;
            }
            line.Outcome = Outcome.Full;
            line.EndAt = start + Duration(line);
            return;
        }
        var end = start + Duration(line);
        line.Outcome = end <= EndOfLog ? Outcome.Full : Outcome.Pending;
        line.OutcomeEstimated = true;
        line.EndAt = end;
    }

    private void SetCut(TimedLine line)
    {
        var cutAt = line.CutAt!.Value;
        var heard = Math.Max(0, cutAt - line.StartAt!.Value);
        var duration = Math.Max(1, Duration(line));
        line.Outcome = Outcome.Cut;
        line.OutcomeEstimated = true;
        line.EndAt = cutAt;
        line.WordsLost = Math.Clamp(
            (int)Math.Round(line.Words * (1 - ((double)heard / duration))), Math.Min(heard < duration ? 1 : 0, line.Words), line.Words);
    }

    // "<ms> <event> key=value ... text="...""; the text, when there, is last and may hold spaces.
    private static bool TryRead(
        string raw, out long at, out string kind, out Dictionary<string, string> fields, out string? text)
    {
        fields = new Dictionary<string, string>(StringComparer.Ordinal);
        text = null;
        kind = "";
        var textAt = raw.IndexOf(" text=\"", StringComparison.Ordinal);
        if (textAt >= 0)
        {
            text = Unescape(raw[(textAt + 7)..].TrimEnd().TrimEnd('"'));
            raw = raw[..textAt];
        }
        var parts = raw.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2 || !long.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out at))
        {
            at = 0;
            return false;
        }
        kind = parts[1];
        foreach (var part in parts.Skip(2))
        {
            var equals = part.IndexOf('=', StringComparison.Ordinal);
            if (equals > 0)
            {
                fields[part[..equals]] = part[(equals + 1)..];
            }
        }
        return true;
    }

    // The log escapes quotes, backslashes and control characters as \xNN (LogText.Escaped).
    private static string Unescape(string text) => System.Text.RegularExpressions.Regex.Replace(
        text, @"\\x([0-9a-f]{2})", match => ((char)int.Parse(match.Groups[1].Value, NumberStyles.HexNumber,
            CultureInfo.InvariantCulture)).ToString(), System.Text.RegularExpressions.RegexOptions.None,
        TimeSpan.FromSeconds(1));

    private static long? Long(Dictionary<string, string> fields, string key) =>
        fields.TryGetValue(key, out var value)
        && long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : null;

    private static TimedLine? Find(Dictionary<long, TimedLine> byId, Dictionary<string, string> fields, string key) =>
        Long(fields, key) is { } id ? byId.GetValueOrDefault(id) : null;

    private static List<TimedLine> Ids(Dictionary<long, TimedLine> byId, Dictionary<string, string> fields) =>
        [.. fields.GetValueOrDefault("ids", "").Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(id => long.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? byId.GetValueOrDefault(n) : null)
            .OfType<TimedLine>()];
}
