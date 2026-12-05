using System.Globalization;
using System.Text;

namespace Metaphor.TrailMap;

/// <summary>A proposed <c>waypoints.json</c> entry (#1593): when it happened, its field, row and spot, its gates, why it
/// was picked (an interaction's <c>why</c>, <c>stop</c>, or <c>f9</c>) and the story change it came just before.</summary>
public sealed record WaypointProposal(
    long Ms, string Field, int Row, double X, double Z, string? After, string? Before, string Why, string? Led);

/// <summary>Proposes waypoints from a Debug trail (#1593) for the maintainer to review; it never writes
/// <c>waypoints.json</c>. Each stop or interaction just before a story flag change (a <c>flags</c> line) becomes a
/// waypoint, and so does each F9 record; each is gated <c>after</c> the dungeon flag gained just before it on its row,
/// and <c>before</c> the dungeon flag its own step set. Ordered by time; F7 and F8 marks are listed beside them.</summary>
public static class WaypointProposals
{
    /// <summary>How long the player stays put, between two spots on one map, for a stop.</summary>
    public const long StopMilliseconds = 10_000;

    /// <summary>How long before a flag change a stop or interaction may be and still be the step that set it: older,
    /// it was something else, such as a talk on another map minutes before.</summary>
    public const long CandidateMilliseconds = 120_000;

    /// <summary>The interactions that can be a waypoint: the trail's <c>reach</c>, <c>item</c>, <c>f9</c>,
    /// <c>scene</c>, <c>pickup</c> and <c>talk</c> lines.</summary>
    public static IReadOnlySet<string> Interactions { get; } =
        new HashSet<string>(["reach", "item", "f9", "scene", "pickup", "talk"], StringComparer.Ordinal);

    /// <summary>The proposals for <paramref name="lines"/>, in time order.</summary>
    public static IReadOnlyList<WaypointProposal> Propose(IReadOnlyList<TrailLine> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        var proposals = new List<(TrailLine From, WaypointProposal Proposal)>();
        (TrailLine Line, string Why, string? After)? candidate = null;
        TrailLine? last = null;
        string? gained = null;
        foreach (var line in lines)
        {
            if (line.Why == "start")
            {
                (candidate, last, gained) = (null, null, null);
                continue;
            }
            if (line.Why == "flags")
            {
                var (step, rowChanged) = Change(line);
                if (candidate is { } before && line.Ms - before.Line.Ms <= CandidateMilliseconds)
                {
                    var stepFlag = rowChanged ? null : step;
                    var at = proposals.FindIndex(made => ReferenceEquals(made.From, before.Line));
                    var led = Led(line, step, rowChanged);
                    if (at >= 0)
                    {
                        proposals[at] = proposals[at] with { Proposal = proposals[at].Proposal with { Before = stepFlag, Led = led } };
                    }
                    else if (Make(before.Line, before.After, stepFlag, before.Why, led) is { } made)
                    {
                        proposals.Add((before.Line, made));
                    }
                }
                candidate = null;
                // A row change clears the gate: the new row's own waypoints wait for nothing but it.
                gained = rowChanged ? null : step ?? gained;
                last = Placed(line) ? line : last;
                continue;
            }
            if (Interactions.Contains(line.Why) && Placed(line))
            {
                candidate = (line, line.Why, gained);
                if (line.Why == "f9" && Make(line, gained, null, "f9", null) is { } recorded)
                {
                    proposals.Add((line, recorded));
                }
                continue;
            }
            if ((line.Why == "move" || line.Why == "map") && Placed(line))
            {
                if (last is { } previous && previous.Map == line.Map && line.Ms - previous.Ms >= StopMilliseconds &&
                    (candidate is null || candidate.Value.Line.Ms <= previous.Ms))
                {
                    candidate = (previous, "stop", gained);
                }
                last = line;
            }
        }
        return [.. proposals.Select(made => made.Proposal).OrderBy(proposal => proposal.Ms)];
    }

    /// <summary>The proposals and the F7 and F8 marks as Markdown, with the entries as JSON ready to review.</summary>
    public static string Write(IReadOnlyList<TrailLine> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        var proposals = Propose(lines);
        var marks = lines.Where(line => line.Why is "f7" or "f8").ToList();
        var text = new StringBuilder()
            .AppendLine("# Waypoint proposals").AppendLine()
            .AppendLine("Proposed from the trail for review; nothing is written to `waypoints.json`.").AppendLine()
            .AppendLine("| Seconds | Kind | Field, row | x, z | Gate | Why | Led to |").AppendLine("|---|---|---|---|---|---|---|");
        var rows = proposals.Select(proposal => (proposal.Ms, Invariant(
                $"| {Number(proposal.Ms / 1000.0)} | proposal | {proposal.Field}, {proposal.Row} | {Number(proposal.X)}, {Number(proposal.Z)} | {Gate(proposal)} | {proposal.Why} | {proposal.Led ?? ""} |")))
            .Concat(marks.Select(mark => (mark.Ms, Invariant(
                $"| {Number(mark.Ms / 1000.0)} | {mark.Why.ToUpperInvariant()}{(mark.What is { } number ? " " + number : "")} | {mark.Field ?? "?"}, {mark.Row?.ToString(CultureInfo.InvariantCulture) ?? "?"} | {(mark.X is { } x && mark.Z is { } z ? Number(x) + ", " + Number(z) : "?")} | | | |"))));
        foreach (var (_, row) in rows.OrderBy(row => row.Ms))
        {
            text.AppendLine(row);
        }
        text.AppendLine().AppendLine("```json").AppendLine("[");
        for (var i = 0; i < proposals.Count; i++)
        {
            var proposal = proposals[i];
            var gates = (proposal.After is { } after ? $", \"after\": \"{after}\"" : "") +
                (proposal.Before is { } before ? $", \"before\": \"{before}\"" : "");
            text.AppendLine(Invariant(
                $"  {{ \"field\": \"{proposal.Field}\", \"row\": {proposal.Row}, \"x\": {Number(proposal.X)}, \"z\": {Number(proposal.Z)}{gates} }}{(i + 1 < proposals.Count ? "," : "")}"));
        }
        return text.AppendLine("]").AppendLine("```").ToString();
    }

    // The dungeon flag a flags line gained, and whether the row changed. Of two gained at once the highest is taken as
    // the step's: that the game sets them in rising order is [NEEDS VERIFICATION] (the fort's 0x3c0c to 0x3c0f rose
    // one at a time on 2026-12-04c, build 548ddc95).
    private static (string? Gained, bool RowChanged) Change(TrailLine line)
    {
        var now = Flags(line.DungeonFlags);
        var before = Flags(line.Data.GetValueOrDefault("fromDungeonFlags"));
        var gained = now.Where(flag => !before.Contains(flag)).DefaultIfEmpty(0).Max();
        var fromRow = line.Data.GetValueOrDefault("fromRow");
        var rowChanged = line.Row?.ToString(CultureInfo.InvariantCulture) is var row && fromRow is not null && row != fromRow;
        return (gained is 0 ? null : Invariant($"0x{gained:x}"), rowChanged);
    }

    private static string? Led(TrailLine line, string? gained, bool rowChanged) =>
        rowChanged ? Invariant($"row {line.Data.GetValueOrDefault("fromRow")} to {line.Row}") : gained;

    private static HashSet<int> Flags(string? text) =>
    [
        .. (text ?? "").Split(' ')[0].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(flag => flag.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            .Select(flag => int.TryParse(flag.AsSpan(2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var value) ? value : 0)
            .Where(value => value > 0),
    ];

    private static WaypointProposal? Make(TrailLine line, string? after, string? before, string why, string? led) =>
        line is { Field: { } field, Row: { } row, X: { } x, Z: { } z }
            ? new(line.Ms, field, row, x, z, after, before == after ? null : before, why, led)
            : null;

    private static bool Placed(TrailLine line) => line is { Field: not null, Row: not null, X: not null, Z: not null };

    private static string Gate(WaypointProposal proposal) => (proposal.After, proposal.Before) switch
    {
        (null, null) => "",
        ({ } after, null) => "after " + after,
        (null, { } before) => "before " + before,
        var (after, before) => $"after {after}, before {before}",
    };

    private static string Number(double value) => value.ToString("0.#", CultureInfo.InvariantCulture);

    private static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
