using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Metaphor.StoryFlags;

/// <summary>Two neighbouring objective rows as the trails played them: <c>in order</c> (some stretch saw the first's
/// ending flag set before the second's, none the other way), <c>out of order</c> (some stretch saw the second's
/// first), <c>together</c> (only in one snapshot), or <c>not seen</c>; and how many trails gave that verdict.</summary>
public sealed record RowPair(int From, int To, string Verdict, int Trails);

/// <summary>The pairs of rows <see cref="First"/> to <see cref="Last"/> over <see cref="TrailCount"/> trails.</summary>
public sealed record PlayedPairsResult(int First, int Last, int TrailCount, IReadOnlyList<RowPair> Pairs);

/// <summary>Validation (b) of #1870 across many sessions. One new-game trail rarely covers a chapter, but each session
/// that plays on from a save still sees some rows end live, in order. This splits each trail into stretches of live play
/// (a load, a clear of a row's flag or a falling row ends one) and orders each pair of neighbouring rows by when a
/// stretch first saw their ending flags set. Trails are local only (they hold game text); this reads ids and times.
/// </summary>
public static class PlayedPairs
{
    /// <summary>A snapshot that sets more of the rows' flags than this at once is read as a load: trails before #1923
    /// tag a load's sets with the last scene. Three, because <c>door_0153_004</c>'s <c>door_0004</c> ends rows 11 to
    /// 13 at once (docs/findings/chapter2-story-steps-static.md); that no script ends more is
    /// [NEEDS VERIFICATION]. A load one to three rows ahead in such a trail still reads as live.</summary>
    public const int MostSetLive = 3;

    // The verdicts, strongest first: one trail out of order outweighs any in order.
    private static readonly string[] Strength = ["out of order", "in order", "together"];

    /// <summary>The flags that end <paramref name="rows"/>.</summary>
    public static IReadOnlySet<int> Flags(IReadOnlyList<PredictedRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        return rows.Select(r => r.Ends).ToHashSet();
    }

    /// <summary>A trail's stretches of live play: for each, the time each of <paramref name="flags"/> was first seen
    /// set. Its <c>storyflag</c> lines (#1889) when it has any, else its <c>story</c> lines (#1598), whose cut snapshot
    /// (<c>more</c>) or falling row is a load.</summary>
    public static IReadOnlyList<IReadOnlyDictionary<int, long>> Stretches(IEnumerable<string> lines, IReadOnlySet<int> flags)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(flags);
        List<Snapshot> flagLines = [], storyLines = [];
        foreach (var line in lines)
        {
            if (Read(line, flags) is not { } read)
            {
                continue;
            }
            (read.FromFlagLine ? flagLines : storyLines).Add(read);
        }
        var snapshots = flagLines.Count > 0 ? Merge(flagLines) : storyLines;
        List<IReadOnlyDictionary<int, long>> stretches = [];
        Dictionary<int, long> current = [];
        int? lastRow = null;
        foreach (var snapshot in snapshots)
        {
            var falls = snapshot.Row is { } row && lastRow is { } before && row < before;
            lastRow = snapshot.Row ?? lastRow;
            if (snapshot.Load || snapshot.Cleared || falls || snapshot.Set.Count > MostSetLive)
            {
                if (current.Count > 0)
                {
                    stretches.Add(current);
                }
                current = [];
                continue;
            }
            foreach (var flag in snapshot.Set)
            {
                current.TryAdd(flag, snapshot.Ms);
            }
        }
        if (current.Count > 0)
        {
            stretches.Add(current);
        }
        return stretches;
    }

    /// <summary>Each pair of neighbouring rows from <paramref name="first"/> to <paramref name="last"/> against every
    /// trail's stretches.</summary>
    public static PlayedPairsResult Compare(IReadOnlyList<PredictedRow> rows, int first, int last,
        IReadOnlyList<IReadOnlyList<IReadOnlyDictionary<int, long>>> trails)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(trails);
        var range = rows.Where(r => r.Row >= first && r.Row <= last).OrderBy(r => r.Row).ToList();
        List<RowPair> pairs = [];
        foreach (var (a, b) in range.Zip(range.Skip(1)))
        {
            var verdicts = trails.Select(stretches => Verdict(stretches, a.Ends, b.Ends)).ToList();
            var verdict = Strength.FirstOrDefault(verdicts.Contains) ?? "not seen";
            pairs.Add(new(a.Row, b.Row, verdict, verdict == "not seen" ? 0 : verdicts.Count(v => v == verdict)));
        }
        return new(first, last, trails.Count, pairs);
    }

    /// <summary>One line per pair, then the counts.</summary>
    public static string Report(PlayedPairsResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        var text = new StringBuilder();
        foreach (var pair in result.Pairs)
        {
            text.Append(CultureInfo.InvariantCulture,
                $"row {pair.From} -> row {pair.To}: {pair.Verdict} ({pair.Trails} of {result.TrailCount} trails)\n");
        }
        text.Append(CultureInfo.InvariantCulture,
            $"rows {result.First} to {result.Last}: pairs in order {Count(result, "in order")}, " +
            $"out of order {Count(result, "out of order")}, together {Count(result, "together")}, " +
            $"not seen {Count(result, "not seen")}\n");
        return text.ToString();
    }

    private static int Count(PlayedPairsResult result, string verdict) => result.Pairs.Count(p => p.Verdict == verdict);

    // One trail's verdict for the flags a and b: out of order beats in order beats together.
    private static string Verdict(IReadOnlyList<IReadOnlyDictionary<int, long>> stretches, int a, int b)
    {
        var seen = stretches.Where(s => s.ContainsKey(a) && s.ContainsKey(b)).Select(s => s[a].CompareTo(s[b])).ToList();
        return seen.Contains(1) ? "out of order" : seen.Contains(-1) ? "in order" : seen.Count > 0 ? "together" : "not seen";
    }

    // storyflag lines come one flag per line; the lines of one time are one snapshot.
    private static List<Snapshot> Merge(List<Snapshot> lines) =>
        [.. lines.GroupBy(l => l.Ms).Select(g => new Snapshot(g.Key, null, g.SelectMany(l => l.Set).ToHashSet(),
            g.Any(l => l.Load), g.Any(l => l.Cleared), true))];

    private static Snapshot? Read(string line, IReadOnlySet<int> flags)
    {
        if (!line.Contains("\"story", StringComparison.Ordinal))
        {
            return null;
        }
        try
        {
            using var document = JsonDocument.Parse(line);
            var root = document.RootElement;
            var why = PlayedOrder.Text(root, "why");
            if (why is not ("story" or "storyflag") || !root.TryGetProperty("ms", out var msValue) ||
                !msValue.TryGetInt64(out var ms))
            {
                return null;
            }
            var data = root.TryGetProperty("data", out var d) && d.ValueKind == JsonValueKind.Object ? d : default;
            var hasData = data.ValueKind == JsonValueKind.Object;
            if (why == "storyflag")
            {
                // A load's line ends the stretch whatever its flag; only the rows' flags are set or cleared here.
                var ours = PlayedOrder.TryFlag(PlayedOrder.Text(root, "what") ?? "", out var flag) && flags.Contains(flag);
                var on = hasData ? PlayedOrder.Text(data, "on") : null;
                // "last" stays "load" until the next interaction (StoryFlagLog.Heard), so a live set after a load
                // carries it too; StoryFlagLog.Raise adds "row" only to a live set of a row's flag.
                var load = hasData && PlayedOrder.Text(data, "last") == "load" && !data.TryGetProperty("row", out _);
                return new(ms, null, ours && on == "1" && !load ? new HashSet<int> { flag } : [], load, ours && on == "0", true);
            }
            var set = new HashSet<int>();
            foreach (var name in (hasData ? PlayedOrder.Text(data, "set") : null)?.Split(',') ?? [])
            {
                if (PlayedOrder.TryFlag(name, out var flag) && flags.Contains(flag))
                {
                    set.Add(flag);
                }
            }
            var row = root.TryGetProperty("row", out var r) && r.ValueKind == JsonValueKind.Number ? r.GetInt32() : (int?)null;
            return new(ms, row, set, hasData && data.TryGetProperty("more", out _), false, false);
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or FormatException)
        {
            // Not a trail line, or one of another shape.
            return null;
        }
    }

    private sealed record Snapshot(long Ms, int? Row, IReadOnlySet<int> Set, bool Load, bool Cleared, bool FromFlagLine);
}
