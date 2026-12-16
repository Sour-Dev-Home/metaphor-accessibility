using System.Globalization;
using System.Text.Json;
using Metaphor.Core.Menus;
using Metaphor.Core.Recording;

namespace Metaphor.Replay;

/// <summary>One pass over a recording for <see cref="ScreenDiff"/>: it cuts the drawn text into the focuses it was drawn
/// on and the text drawn with no focus open, then judges each against what was said near it.</summary>
internal sealed class ScreenScan
{
    // A pane that drew this many distinct texts is a dialogue box or a button prompt row, not a screen of its own.
    private const int BusyTexts = 25;

    private const string FocusedSuffix = ".Focused";

    private readonly ScreenDiffOptions options;
    private readonly List<(long Ms, string Text)> said = [];
    private readonly List<Draw> loose = [];
    private readonly List<Span> spans = [];
    private readonly Dictionary<string, string?> onScreen = new(StringComparer.Ordinal);
    private readonly List<ScreenDiffFinding> findings = [];
    private readonly HashSet<long> classless = [];
    private readonly Dictionary<string, HashSet<string>> texts = new(StringComparer.Ordinal);
    private Span? open;
    private int focuses;
    private int skipped;
    private long lastMs;

    private ScreenScan(ScreenDiffOptions options) => this.options = options;

    private sealed record Draw(long Ms, string Pane, string Text);

    // A focus: where it starts and ends, what was drawn on it, the panes it holds, and the numbers shown as it ended.
    private sealed class Span(long start, string screen, string at, List<Draw> drawn)
    {
        public long Start { get; } = start;

        public long End { get; set; }

        public string Screen { get; } = screen;

        public string At { get; } = at;

        public List<Draw> Drawn { get; } = drawn;

        public HashSet<string> Panes { get; } = [.. drawn.Select(draw => draw.Pane)];

        public HashSet<string> Retired { get; } = [];

        public HashSet<string> Shown { get; set; } = [];
    }

    /// <summary>The diff of <paramref name="entries"/>.</summary>
    public static ScreenDiffResult Run(IReadOnlyList<RecordEntry> entries, ScreenDiffOptions options)
    {
        var scan = new ScreenScan(options);
        foreach (var entry in entries)
        {
            scan.lastMs = entry.Milliseconds;
            scan.Take(entry);
        }
        return scan.Finish();
    }

    private void Take(RecordEntry entry)
    {
        if (entry is { Kind: RecordKind.Read, Name: DrawnText.Read, Args: { } pane })
        {
            Pane(entry.Milliseconds, pane, entry.Value is null ? null : Parse<string?>(entry.Value));
        }
        else if (entry is { Kind: RecordKind.Spoken, Value: { } line } && Parse<string>(line) is { } text)
        {
            said.Add((entry.Milliseconds, text));
        }
        else if (entry is { Kind: RecordKind.Read, Value: { } focused } && entry.Name.EndsWith(FocusedSuffix, StringComparison.Ordinal))
        {
            var at = IsDigits(focused) || focused == "null" ? focused : ScreenDiff.Hash(focused);
            Enter(entry.Milliseconds, entry.Name[..^FocusedSuffix.Length], at);
        }
        else if (entry is { Kind: RecordKind.Event, Name: RecordedEvents.Cursor, Value: { } json })
        {
            // An event written damaged (#2013) can't be read: counted and skipped, as the replay does.
            if (Parse<CursorInput>(json) is not { } input)
            {
                skipped++;
            }
            else if (input.ScreenClass is { } screen)
            {
                if (!input.IsMove)
                {
                    Enter(entry.Milliseconds, screen, input.Index.ToString(CultureInfo.InvariantCulture));
                }
            }
            else if (!input.IsMove && (options.All || classless.Add(input.ClassRva ?? 0)))
            {
                findings.Add(new(
                    entry.Milliseconds, ScreenDiffFinding.Outside, input.Index.ToString(CultureInfo.InvariantCulture),
                    ScreenDiffFinding.NoClass, (input.ClassRva ?? 0).ToString(CultureInfo.InvariantCulture)));
            }
        }
    }

    private static T? Parse<T>(string json)
    {
        try
        {
            return RecordJson.Read<T>(json);
        }
        catch (JsonException)
        {
            return default;
        }
    }

    private static bool IsDigits(string text) => text.Length > 0 && text.All(char.IsAsciiDigit);

    private void Pane(long ms, string pane, string? text)
    {
        onScreen[pane] = text;
        if (text is null)
        {
            // A focus is over when every pane drawn on it is gone.
            if (open is { } span && span.Panes.Remove(pane))
            {
                span.Retired.Add(pane);
                if (span.Panes.Count == 0)
                {
                    Close(ms);
                }
            }
            return;
        }
        var draw = new Draw(ms, pane, text);
        if (!texts.TryGetValue(pane, out var seen))
        {
            texts[pane] = seen = [];
        }
        seen.Add(text);
        if (open is { } on && !on.Retired.Contains(pane))
        {
            on.Drawn.Add(draw);
            on.Panes.Add(pane);
        }
        else
        {
            loose.Add(draw);
        }
    }

    private void Enter(long ms, string screen, string at)
    {
        if (open is { } same && same.Screen == screen && same.At == at)
        {
            return;
        }
        // A pane drawn just before the focus was read belongs to it: from the focus it ends, and from what is loose.
        var lead = ms - ScreenDiff.LeadMs;
        var carried = loose.Where(draw => draw.Ms >= lead).ToList();
        loose.RemoveAll(draw => draw.Ms >= lead);
        if (open is { } closing)
        {
            carried = [.. closing.Drawn.Where(draw => draw.Ms >= lead), .. carried];
            closing.Drawn.RemoveAll(draw => draw.Ms >= lead);
            Close(ms);
        }
        open = new Span(ms, screen, at, carried);
        focuses++;
    }

    private void Close(long ms)
    {
        if (open is not { } span)
        {
            return;
        }
        span.End = ms;
        span.Shown = [.. onScreen.Values.OfType<string>().SelectMany(Numbers)];
        spans.Add(span);
        open = null;
    }

    private ScreenDiffResult Finish()
    {
        Close(lastMs);
        var found = new List<ScreenDiffFinding>(findings);
        var busy = new Dictionary<string, (long Ms, HashSet<string> Values)>(StringComparer.Ordinal);
        // A finding is stamped with when its text was first drawn; one on a busy pane is counted, not listed.
        void Add(IEnumerable<Draw> drawn, IEnumerable<string> values, string screen, string at, string kind)
        {
            foreach (var value in values)
            {
                var first = drawn.Where(draw => (Collapse(draw.Text).Contains(value, StringComparison.Ordinal) || Collapse(draw.Text).Replace(",", "", StringComparison.Ordinal).Contains(value, StringComparison.Ordinal))).MinBy(draw => draw.Ms);
                if (first is not null && !options.All && texts[first.Pane].Count >= BusyTexts)
                {
                    var (ms, values2) = busy.GetValueOrDefault(first.Pane, (first.Ms, []));
                    values2.Add(value);
                    busy[first.Pane] = (Math.Min(ms, first.Ms), values2);
                }
                else
                {
                    found.Add(new(first?.Ms ?? 0, screen, at, kind, value));
                }
            }
        }
        foreach (var span in spans)
        {
            var heard = Heard(span.Start - ScreenDiff.SaidLeadMs, span.End + ScreenDiff.LeadMs);
            Add(span.Drawn, ScreenDiff.Unspoken(span.Drawn.Select(draw => draw.Text), heard), span.Screen, span.At, ScreenDiffFinding.Unspoken);
            if (options.NotOnScreen)
            {
                var shown = span.Shown.Concat(span.Drawn.SelectMany(draw => ScreenDiff.Numbers(draw.Text))).ToHashSet(StringComparer.Ordinal);
                foreach (var number in heard.Select(ScreenDiff.WithoutPositions).SelectMany(Numbers).Distinct(StringComparer.Ordinal).Where(n => !shown.Contains(n)))
                {
                    found.Add(new(span.Start, span.Screen, span.At, ScreenDiffFinding.NotOnScreen, number));
                }
            }
        }
        foreach (var draw in loose)
        {
            var heard = Heard(draw.Ms - ScreenDiff.SaidLeadMs, draw.Ms + ScreenDiff.SaidTailMs);
            Add([draw], ScreenDiff.Unspoken([draw.Text], heard), ScreenDiffFinding.Outside, "-", ScreenDiffFinding.NoFocus);
        }
        foreach (var (pane, (ms, values)) in busy)
        {
            found.Add(new(
                ms, ScreenDiffFinding.Outside, values.Count.ToString(CultureInfo.InvariantCulture), ScreenDiffFinding.BusyPane, pane));
        }
        var shownOnce = new HashSet<(string, string)>();
        var kept = options.All
            ? found.OrderBy(finding => finding.Milliseconds).ToList()
            : [.. found.OrderBy(finding => finding.Milliseconds).Where(finding => shownOnce.Add((finding.Kind is ScreenDiffFinding.Unspoken or ScreenDiffFinding.NoFocus ? "" : finding.Kind, finding.Value)))];
        return new(focuses, kept, skipped, found.Count - kept.Count, options.NotOnScreen);
    }

    private List<string> Heard(long from, long to) => [.. said.Where(line => line.Ms >= from && line.Ms <= to).Select(line => line.Text)];

    private static IEnumerable<string> Numbers(string text) => ScreenDiff.Numbers(text);

    private static string Collapse(string text) => ScreenDiff.Collapse(text);
}
