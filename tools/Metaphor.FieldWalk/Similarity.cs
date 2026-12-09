using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Metaphor.FieldWalk;

/// <summary>One stretch of a real session's trail (#1871): the player on one map while one objective row was current,
/// in order, with the time of each point.</summary>
public sealed record TrailStretch(string Session, int Row, int Map, IReadOnlyList<(long Ms, float X, float Y, float Z)> Points)
{
    /// <summary>How long the stretch lasted.</summary>
    public long Milliseconds => Points.Count < 2 ? 0 : Points[^1].Ms - Points[0].Ms;

    /// <summary>How far the player walked across the ground.</summary>
    public double Length => Similarity.PathLength(Points.Select(point => (point.X, point.Z)).ToList());
}

/// <summary>How one virtual walk compares with one real stretch (#1871).</summary>
/// <param name="Stretch">The real stretch.</param>
/// <param name="Reached">Whether the virtual walk reached the row's target.</param>
/// <param name="VirtualMilliseconds">How long the virtual walk took on the stretch's map.</param>
/// <param name="VirtualLength">How far it walked there.</param>
/// <param name="Overlap">The share of each trace within <see cref="Similarity.Near"/> of the other, averaged over both
/// ways: 1 when the walks follow the same ground, 0 when they share none.</param>
public sealed record StretchScore(TrailStretch Stretch, bool Reached, long VirtualMilliseconds, double VirtualLength, double Overlap);

/// <summary>The chapter 1 similarity score (#1871): each real session's trail (the dev-mode <c>trail.txt</c>, one JSON
/// object per line with <c>ms</c>, <c>why</c>, <c>map</c>, <c>row</c> and <c>x</c>, <c>y</c>, <c>z</c>) cut into stretches of
/// one row on one map; each stretch whose row has a field walk is walked again by the follow-the-mod player from the
/// stretch's first point, and the two traces are compared. Local only: session logs stay on the maintainer's
/// machine.</summary>
public static class Similarity
{
    /// <summary>How near a point of one trace must be to the other to count as shared ground.</summary>
    public const float Near = 300;

    /// <summary>The fewest moves a stretch needs to be compared.</summary>
    public const int MinPoints = 5;

    /// <summary>Every stretch of the trails under <paramref name="sessions"/> with <see cref="MinPoints"/> or more
    /// positions, for rows of <paramref name="rows"/>.</summary>
    public static IReadOnlyList<TrailStretch> Stretches(string sessions, IReadOnlySet<int> rows)
    {
        ArgumentNullException.ThrowIfNull(sessions);
        ArgumentNullException.ThrowIfNull(rows);
        var stretches = new List<TrailStretch>();
        foreach (var file in Directory.EnumerateFiles(sessions, "trail.txt", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            var session = Path.GetFileName(Path.GetDirectoryName(file)) ?? "?";
            (int Row, int Map)? current = null;
            var points = new List<(long, float, float, float)>();
            foreach (var line in File.ReadLines(file))
            {
                if (Parse(line) is not { } entry)
                {
                    continue;
                }
                if (current != (entry.Row, entry.Map))
                {
                    Keep(stretches, session, current, points, rows);
                    (current, points) = ((entry.Row, entry.Map), []);
                }
                points.Add((entry.Ms, entry.X, entry.Y, entry.Z));
            }
            Keep(stretches, session, current, points, rows);
        }
        return stretches;
    }

    /// <summary>Walks each stretch again with <paramref name="walks"/> and scores it.</summary>
    public static IReadOnlyList<StretchScore> Score(RealWalks walks, IReadOnlyList<TrailStretch> stretches, Action<string>? progress = null)
    {
        ArgumentNullException.ThrowIfNull(walks);
        ArgumentNullException.ThrowIfNull(stretches);
        var scores = new List<StretchScore>();
        foreach (var stretch in stretches)
        {
            if (walks.Rows.FirstOrDefault(row => row.Row == stretch.Row) is not { } row ||
                walks.Plan(row) is not { Goal: not null } plan || walks.World.Map(stretch.Map) is null)
            {
                continue;
            }
            var first = stretch.Points[0];
            var fixture = walks.Fixture(plan) with { Start = new Arrival(stretch.Map, first.X, first.Y, first.Z) };
            using var field = VirtualField.Start(fixture);
            var session = new WalkSession(field, Math.Max(Sweep.RowBudgetMilliseconds / 3, stretch.Milliseconds * 3));
            new FollowTheModPlayer().Play(session);
            var trace = session.Transcript.Where(entry => entry.Map == stretch.Map).Select(entry => (entry.Ms, entry.X, entry.Z)).ToList();
            var virtualPoints = trace.Select(point => (point.X, point.Z)).ToList();
            var realPoints = stretch.Points.Select(point => (point.X, point.Z)).ToList();
            var overlap = (Covered(virtualPoints, realPoints) + Covered(realPoints, virtualPoints)) / 2;
            var score = new StretchScore(
                stretch, session.Reached, trace.Count < 2 ? 0 : trace[^1].Ms - trace[0].Ms, PathLength(virtualPoints), overlap);
            scores.Add(score);
            progress?.Invoke(string.Create(CultureInfo.InvariantCulture,
                $"{stretch.Session} row {stretch.Row} map {stretch.Map}: overlap {overlap:0.00}"));
        }
        return scores;
    }

    /// <summary>The scores as Markdown: one line per stretch, then the mean overlap.</summary>
    public static string Table(IReadOnlyList<StretchScore> scores)
    {
        ArgumentNullException.ThrowIfNull(scores);
        var text = new StringBuilder()
            .AppendLine("| Session | Row | Map | Real (s) | Real length | Virtual (s) | Virtual length | Reached | Overlap |")
            .AppendLine("| --- | --- | --- | --- | --- | --- | --- | --- | --- |");
        foreach (var score in scores)
        {
            text.AppendLine(CultureInfo.InvariantCulture,
                $"| {score.Stretch.Session} | {score.Stretch.Row} | {score.Stretch.Map} | {score.Stretch.Milliseconds / 1000.0:0.0} | {score.Stretch.Length:0} | {score.VirtualMilliseconds / 1000.0:0.0} | {score.VirtualLength:0} | {(score.Reached ? "yes" : "no")} | {score.Overlap:0.00} |");
        }
        text.AppendLine().AppendLine(CultureInfo.InvariantCulture,
            $"Mean overlap {(scores.Count == 0 ? "-" : scores.Average(score => score.Overlap).ToString("0.00", CultureInfo.InvariantCulture))} over {scores.Count} stretches.");
        return text.ToString();
    }

    /// <summary>The length of a trace across the ground.</summary>
    public static double PathLength(IReadOnlyList<(float X, float Z)> points)
    {
        ArgumentNullException.ThrowIfNull(points);
        return points.Zip(points.Skip(1), (a, b) => Math.Sqrt(((a.X - b.X) * (a.X - b.X)) + ((a.Z - b.Z) * (a.Z - b.Z)))).Sum();
    }

    /// <summary>The share of <paramref name="points"/> within <see cref="Near"/> of a point of
    /// <paramref name="other"/>, or 0 when either is empty.</summary>
    public static double Covered(IReadOnlyList<(float X, float Z)> points, IReadOnlyList<(float X, float Z)> other)
    {
        ArgumentNullException.ThrowIfNull(points);
        ArgumentNullException.ThrowIfNull(other);
        if (points.Count == 0 || other.Count == 0)
        {
            return 0;
        }
        return points.Count(point => other.Any(near =>
            ((point.X - near.X) * (point.X - near.X)) + ((point.Z - near.Z) * (point.Z - near.Z)) <= Near * Near)) / (double)points.Count;
    }

    private static void Keep(
        List<TrailStretch> stretches, string session, (int Row, int Map)? key, List<(long, float, float, float)> points,
        IReadOnlySet<int> rows)
    {
        if (key is { } at && rows.Contains(at.Row) && points.Count >= MinPoints)
        {
            stretches.Add(new(session, at.Row, at.Map, points));
        }
    }

    // A trail line with a row, a map and a position, or null.
    private static (long Ms, int Row, int Map, float X, float Y, float Z)? Parse(string line)
    {
        try
        {
            using var json = JsonDocument.Parse(line);
            var root = json.RootElement;
            return Number(root, "row") is { } row && Number(root, "map") is { } map &&
                Number(root, "x") is { } x && Number(root, "y") is { } y && Number(root, "z") is { } z &&
                Number(root, "ms") is { } ms
                ? ((long)ms, (int)row, (int)map, (float)x, (float)y, (float)z)
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static double? Number(JsonElement owner, string name) =>
        owner.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetDouble() : null;
}
