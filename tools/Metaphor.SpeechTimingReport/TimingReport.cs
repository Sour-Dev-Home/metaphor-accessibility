using System.Globalization;
using System.Text;

namespace Metaphor.SpeechTimingReport;

/// <summary>The speech timing report (#1462): per context, how much is said, how long lines wait, how far speech runs
/// behind the player and what is lost, over one or more runs' logs, as a short Markdown page.</summary>
public static class TimingReport
{
    /// <summary>The speaking rate used when none is given and the logs can't measure one: #1326's working estimate,
    /// itself unmeasured <c>[NEEDS VERIFICATION]</c>.</summary>
    public const double AssumedMsPerChar = 65;

    /// <summary>The fewest lines heard alone to their end from which the rate is measured rather than assumed.</summary>
    public const int MinMeasured = 5;

    /// <summary>The longest gap between two lines counted as time spent in the first one's context.</summary>
    public const long MaxGapMs = 30_000;

    /// <summary>A line queued again this soon after the same text in the same context is a repeat (#1326).</summary>
    public const long RepeatWithinMs = 5_000;

    /// <summary>Speech this far ahead at a press counts as the player waiting on it.</summary>
    public const long BehindMs = 1_000;

    private const int TopLines = 5;

    /// <summary>What the top lines show for a dialogue line: the game's script stays out of a report that may go into
    /// an issue (rule 4).</summary>
    public const string DialogueLine = "(a dialogue line)";

    /// <summary>The report over <paramref name="sessions"/>, at <paramref name="msPerChar"/> when given, else at the rate
    /// the logs measure, else at <see cref="AssumedMsPerChar"/>.</summary>
    public static string Write(IReadOnlyList<TimingSession> sessions, double? msPerChar = null)
    {
        ArgumentNullException.ThrowIfNull(sessions);
        var measured = sessions.SelectMany(s => s.MeasuredMsPerChar).Order().ToList();
        var (rate, why) = msPerChar is { } given ? (given, "as given")
            : measured.Count >= MinMeasured
                ? (Median(measured), Invariant($"measured from {measured.Count} lines heard alone to their end"))
                : (AssumedMsPerChar, Invariant($"assumed: only {measured.Count} lines could measure it (#1326's estimate, unverified)"));
        foreach (var session in sessions)
        {
            session.Resolve(rate);
        }
        var text = new StringBuilder();
        text.AppendLine("# Speech timing report").AppendLine();
        text.AppendLine(Invariant(
            $"Logs: {string.Join(", ", sessions.Select(s => s.Name))}. Speaking rate: {rate:0} ms per character, {why}."));
        if (sessions.Sum(s => s.Unreadable) is > 0 and var unreadable)
        {
            text.AppendLine(Invariant($"{unreadable} log lines couldn't be read and were skipped."));
        }
        text.AppendLine().AppendLine(
            "`est` marks an estimate: the speech library reports neither when a line queued behind others starts nor how "
            + "far a cut line got, so those come from the speaking rate. Words lost in a cut are always estimated.");
        var contexts = sessions.SelectMany(s => s.Lines).Select(l => l.Context).Distinct().Order(StringComparer.Ordinal)
            .ToList();
        var stats = contexts.Select(c => Stats.Of(c, sessions)).ToList();
        WriteSummary(text, stats);
        WriteBehind(text, stats);
        WriteTop(text, stats);
        TimingReportBreakdowns.WriteCauses(text, sessions);
        TimingReportBreakdowns.WriteSessions(text, sessions);
        return text.ToString();
    }

    private static void WriteSummary(StringBuilder text, List<Stats> stats)
    {
        text.AppendLine().AppendLine("## Per context").AppendLine();
        text.AppendLine("| Context | Lines | Lines per minute | Wait, median | Wait, 90th percentile | Longest backlog | Heard in full | Cut (words lost) | Dropped (words) |");
        text.AppendLine("| --- | --: | --: | --: | --: | --: | --: | --: | --: |");
        foreach (var s in stats)
        {
            var est = s.WaitsEstimated ? " est" : "";
            text.AppendLine(Invariant(
                $"| {s.Context} | {s.Lines} | {s.PerMinute:0.0} | {Seconds(s.WaitMedian)}{est} | {Seconds(s.WaitP90)}{est} | {Seconds(s.LongestBacklog)} est | {s.HeardInFull:0%} | {s.Cut} ({s.CutExact} exact), ~{s.CutWords} words est | {s.Dropped} ({s.DroppedEstimated} est), {s.DroppedWords} words |"));
        }
    }

    private static void WriteBehind(StringBuilder text, List<Stats> stats)
    {
        text.AppendLine().AppendLine("## Speech behind the player").AppendLine();
        text.AppendLine(Invariant(
            $"Speech still to come at each press, estimated: the backlog the player pressed through. A press belongs to the context of the line before it."));
        text.AppendLine().AppendLine(Invariant(
            $"| Context | Presses | With {BehindMs / 1000.0:0.#} s or more ahead | Median ahead at a press | Most ahead at a press |"));
        text.AppendLine("| --- | --: | --: | --: | --: |");
        foreach (var s in stats.Where(s => s.Presses > 0))
        {
            text.AppendLine(Invariant(
                $"| {s.Context} | {s.Presses} | {s.PressesBehind} | {Seconds(s.MedianAhead)} | {Seconds(s.MostAhead)} |"));
        }
    }

    private static void WriteTop(StringBuilder text, List<Stats> stats)
    {
        text.AppendLine().AppendLine("## Lines most often cut, dropped or repeated");
        foreach (var s in stats.Where(s => s.Top.Count > 0))
        {
            text.AppendLine().AppendLine(Invariant($"### {s.Context}")).AppendLine();
            text.AppendLine("| Line | Cut | Dropped | Repeated |").AppendLine("| --- | --: | --: | --: |");
            foreach (var (line, cut, dropped, repeated) in s.Top)
            {
                text.AppendLine(Invariant($"| {Cell(line)} | {cut} | {dropped} | {repeated} |"));
            }
        }
    }

    private static string Cell(string line) => line.Replace("|", "\\|", StringComparison.Ordinal);

    private static string Seconds(double ms) => Invariant($"{ms / 1000:0.0} s");

    private static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);

    internal static double Median(IReadOnlyList<double> sorted) => Percentile(sorted, 0.5);

    // Nearest rank on a sorted list; 0 for none.
    internal static double Percentile(IReadOnlyList<double> sorted, double share) =>
        sorted.Count == 0 ? 0 : sorted[Math.Clamp((int)Math.Ceiling(share * sorted.Count) - 1, 0, sorted.Count - 1)];

    /// <summary>One context's figures over every run.</summary>
    private sealed record Stats(string Context)
    {
        public int Lines { get; private init; }
        public double PerMinute { get; private init; }
        public double WaitMedian { get; private init; }
        public double WaitP90 { get; private init; }
        public bool WaitsEstimated { get; private init; }
        public double LongestBacklog { get; private init; }
        public double HeardInFull { get; private init; }
        public int Cut { get; private init; }
        public int CutExact { get; private init; }
        public int CutWords { get; private init; }
        public int Dropped { get; private init; }
        public int DroppedEstimated { get; private init; }
        public int DroppedWords { get; private init; }
        public int Presses { get; private init; }
        public int PressesBehind { get; private init; }
        public double MedianAhead { get; private init; }
        public double MostAhead { get; private init; }
        public List<(string Line, int Cut, int Dropped, int Repeated)> Top { get; private init; } = [];

        public static Stats Of(string context, IReadOnlyList<TimingSession> sessions)
        {
            var lines = sessions.SelectMany(s => s.Lines).Where(l => l.Context == context).ToList();
            var settled = lines.Where(l => l.Outcome != Outcome.Pending).ToList();
            var waits = lines.Where(l => l.StartAt is not null && l.Outcome != Outcome.Dropped).ToList();
            var waitTimes = waits.Select(l => (double)(l.StartAt!.Value - l.QueuedAt)).Order().ToList();
            var minutes = sessions.Sum(s => MinutesIn(s, context));
            var aheadAtPresses = new List<double>();
            long longest = 0;
            var repeats = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var session in sessions)
            {
                var ordered = session.Lines.OrderBy(l => l.QueuedAt).ThenBy(l => l.Id).ToList();
                foreach (var line in ordered.Where(l => l.Context == context))
                {
                    longest = Math.Max(longest, Backlog(ordered, line.QueuedAt));
                }
                foreach (var (at, count) in session.Presses)
                {
                    if ((ordered.LastOrDefault(l => l.QueuedAt <= at)?.Context ?? "other") == context)
                    {
                        aheadAtPresses.AddRange(Enumerable.Repeat((double)Backlog(ordered, at), count));
                    }
                }
                var lastSaid = new Dictionary<string, long>(StringComparer.Ordinal);
                foreach (var line in ordered.Where(l => l.Context == context))
                {
                    if (lastSaid.TryGetValue(line.Text, out var before) && line.QueuedAt - before <= RepeatWithinMs)
                    {
                        repeats[Shown(line)] = repeats.GetValueOrDefault(Shown(line)) + 1;
                    }
                    lastSaid[line.Text] = line.QueuedAt;
                }
            }
            aheadAtPresses.Sort();
            var cut = settled.Where(l => l.Outcome == Outcome.Cut).ToList();
            var dropped = settled.Where(l => l.Outcome == Outcome.Dropped).ToList();
            var top = lines.Select(Shown).Distinct(StringComparer.Ordinal)
                .Select(t => (Line: t, Cut: cut.Count(l => Shown(l) == t), Dropped: dropped.Count(l => Shown(l) == t),
                    Repeated: repeats.GetValueOrDefault(t)))
                .Where(t => t.Cut + t.Dropped + t.Repeated > 0)
                .OrderByDescending(t => t.Cut + t.Dropped + t.Repeated).ThenBy(t => t.Line, StringComparer.Ordinal)
                .Take(TopLines).ToList();
            return new Stats(context)
            {
                Lines = lines.Count,
                PerMinute = minutes > 0 ? lines.Count / minutes : 0,
                WaitMedian = Median(waitTimes),
                WaitP90 = Percentile(waitTimes, 0.9),
                WaitsEstimated = waits.Any(l => !l.StartExact),
                LongestBacklog = longest,
                HeardInFull = settled.Count == 0 ? 0 : (double)settled.Count(l => l.Outcome == Outcome.Full) / settled.Count,
                Cut = cut.Count,
                CutExact = cut.Count(l => !l.OutcomeEstimated),
                CutWords = cut.Sum(l => l.WordsLost),
                Dropped = dropped.Count,
                DroppedEstimated = dropped.Count(l => l.OutcomeEstimated),
                DroppedWords = dropped.Sum(l => l.WordsLost),
                Presses = aheadAtPresses.Count,
                PressesBehind = aheadAtPresses.Count(ms => ms >= BehindMs),
                MedianAhead = Median(aheadAtPresses),
                MostAhead = aheadAtPresses.Count == 0 ? 0 : aheadAtPresses[^1],
                Top = top,
            };
        }

        private static string Shown(TimedLine line) => line.Kind == "Dialogue" ? DialogueLine : line.Text;

        // How long until every line queued by then and not yet over has ended.
        private static long Backlog(List<TimedLine> ordered, long at)
        {
            var end = at;
            foreach (var line in ordered)
            {
                if (line.QueuedAt > at)
                {
                    break;
                }
                // A dropped line was never going to be said: its EndAt is the drop, which for a held line that went
                // stale is long after it queued, and is not speech the player waited on.
                if (line.Outcome != Outcome.Dropped && line.EndAt > end)
                {
                    end = line.EndAt;
                }
            }
            return end - at;
        }

        // Minutes spent in the context: each gap between lines, capped, counts towards the earlier line's context.
        private static double MinutesIn(TimingSession session, string context)
        {
            var ordered = session.Lines.OrderBy(l => l.QueuedAt).ThenBy(l => l.Id).ToList();
            long total = 0;
            for (var i = 0; i < ordered.Count; i++)
            {
                if (ordered[i].Context != context)
                {
                    continue;
                }
                var next = i + 1 < ordered.Count ? ordered[i + 1].QueuedAt : session.EndOfLog;
                total += Math.Clamp(next - ordered[i].QueuedAt, 0, MaxGapMs);
            }
            return total / 60_000.0;
        }
    }
}
