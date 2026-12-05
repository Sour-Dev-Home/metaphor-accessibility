using System.Globalization;
using System.Text;

namespace Metaphor.SpeechTimingReport;

/// <summary>The report's two breakdowns beyond the per-context table (#1462): why lines were cut or dropped, and one row
/// per session.</summary>
internal static class TimingReportBreakdowns
{
    /// <summary>The kind the game's own script is logged under; every other kind is a line the mod made up.</summary>
    private const string GameScriptKind = "Dialogue";

    /// <summary>Why each context's lines ended early: the player pressing on, a later line cutting in, the source, or
    /// the speech policy dropping the line unsaid.</summary>
    public static void WriteCauses(StringBuilder text, IReadOnlyList<TimingSession> sessions)
    {
        var lines = sessions.SelectMany(s => s.Lines).ToList();
        var causes = lines.Select(Cause).OfType<string>().Distinct().Order(StringComparer.Ordinal).ToList();
        if (causes.Count == 0)
        {
            return;
        }
        text.AppendLine().AppendLine("## Cuts and drops by cause").AppendLine();
        text.AppendLine(Row(["Context", .. causes])).AppendLine(Row(["---", .. causes.Select(_ => "--:")]));
        foreach (var context in lines.Select(l => l.Context).Distinct().Order(StringComparer.Ordinal))
        {
            var inContext = lines.Where(l => l.Context == context).ToList();
            text.AppendLine(Row([context, .. causes.Select(c => inContext.Count(l => Cause(l) == c).ToString(CultureInfo.InvariantCulture))]));
        }
    }

    /// <summary>One row per log: lines from the game's script against lines the mod made up, how they ended, the words
    /// lost (cut ones estimated), and the presses.</summary>
    public static void WriteSessions(StringBuilder text, IReadOnlyList<TimingSession> sessions)
    {
        text.AppendLine().AppendLine("## Per session").AppendLine();
        text.AppendLine("| Log | Game script lines | Mod lines | Heard in full | Cut | Dropped | Words lost (est) | Presses |");
        text.AppendLine("| --- | --: | --: | --: | --: | --: | --: | --: |");
        foreach (var session in sessions)
        {
            var lines = session.Lines;
            text.AppendLine(string.Create(CultureInfo.InvariantCulture,
                $"| {session.Name} | {lines.Count(l => l.Kind == GameScriptKind)} | {lines.Count(l => l.Kind != GameScriptKind)} "
                + $"| {lines.Count(l => l.Outcome == Outcome.Full)} | {lines.Count(l => l.Outcome == Outcome.Cut)} "
                + $"| {lines.Count(l => l.Outcome == Outcome.Dropped)} | {lines.Sum(l => l.WordsLost)} "
                + $"| {session.Presses.Sum(p => p.Count)} |"));
        }
    }

    private static string? Cause(TimedLine line) => line.Outcome switch
    {
        Outcome.Cut => "cut by " + (line.CutBy ?? "?").Split(':')[0],
        Outcome.Dropped => "dropped: " + (line.DroppedWhy ?? "?"),
        _ => null,
    };

    private static string Row(IEnumerable<string> cells) => "| " + string.Join(" | ", cells) + " |";
}
