using System.Globalization;
using System.Text;

namespace Metaphor.TrailMap;

/// <summary>Writes a trail as Markdown (#1586): the map-link graph (each pair of maps the player crossed between, with
/// the last spot on the map left and the first on the map reached), then each map's walked points and its events, every
/// line but a plain move.</summary>
public static class TrailReport
{
    /// <summary>The Markdown for <paramref name="lines"/>, in file order; each <c>start</c> line begins a new run, so no
    /// link is drawn across two runs.</summary>
    public static string Write(IReadOnlyList<TrailLine> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        var links = Links(lines);
        var text = new StringBuilder();
        text.AppendLine("# Trail map").AppendLine()
            .AppendLine(Invariant($"{lines.Count} lines, {lines.Count(l => l.Why == "start")} runs.")).AppendLine()
            .AppendLine("## Map links").AppendLine();
        if (links.Count == 0)
        {
            text.AppendLine("None.").AppendLine();
        }
        else
        {
            text.AppendLine("| From | To | Exit (x, y, z) | Arrival (x, y, z) | Times |")
                .AppendLine("|---|---|---|---|---|");
            foreach (var link in links)
            {
                text.AppendLine(Invariant(
                    $"| {MapName(lines, link.From)} | {MapName(lines, link.To)} | {link.Exit} | {link.Arrival} | {link.Times} |"));
            }
            text.AppendLine();
        }
        foreach (var map in lines.Where(l => l.Map is not null).Select(l => l.Map!.Value).Distinct().Order())
        {
            WriteMap(text, lines, map);
        }
        return text.ToString();
    }

    /// <summary>Each pair of maps crossed between, in the order first crossed.</summary>
    public static IReadOnlyList<MapLink> Links(IReadOnlyList<TrailLine> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        var links = new List<MapLink>();
        int? current = null;
        string? lastSpot = null;
        foreach (var line in lines)
        {
            if (line.Why == "start")
            {
                current = null;
                lastSpot = null;
                continue;
            }
            if (line.Map is not { } map)
            {
                continue;
            }
            // Only a map line crosses: an event's line can carry the new map before it (a flag set at a door).
            if (line.Why != "map")
            {
                current ??= map;
                lastSpot = map == current ? Spot(line) ?? lastSpot : lastSpot;
                continue;
            }
            if (current is { } from && from != map)
            {
                var exit = line.Data.TryGetValue("exit", out var named) ? Spot(named) : lastSpot ?? "?";
                var at = links.FindIndex(l => l.From == from && l.To == map);
                if (at < 0)
                {
                    links.Add(new(from, map, exit, Spot(line) ?? "?", 1));
                }
                else
                {
                    links[at] = links[at] with { Times = links[at].Times + 1 };
                }
            }
            current = map;
            lastSpot = Spot(line) ?? lastSpot;
        }
        return links;
    }

    private static void WriteMap(StringBuilder text, IReadOnlyList<TrailLine> lines, int map)
    {
        var on = lines.Where(l => l.Map == map).ToList();
        var placed = on.Where(l => l.X is not null && l.Z is not null).ToList();
        text.AppendLine(Invariant($"## {MapName(lines, map)}")).AppendLine();
        if (placed.Count > 0)
        {
            text.AppendLine(Invariant(
                $"{placed.Count} points; x {Number(placed.Min(l => l.X!.Value))} to {Number(placed.Max(l => l.X!.Value))}, z {Number(placed.Min(l => l.Z!.Value))} to {Number(placed.Max(l => l.Z!.Value))}."))
                .AppendLine();
        }
        var events = on.Where(l => l.Why != "move").ToList();
        if (events.Count == 0)
        {
            text.AppendLine("No events.").AppendLine();
            return;
        }
        text.AppendLine("| Seconds | Event | What | Details | Row, flag | x, y, z |").AppendLine("|---|---|---|---|---|---|");
        foreach (var line in events)
        {
            var details = string.Join(", ", line.Data.Select(pair => pair.Key + "=" + pair.Value));
            text.AppendLine(Invariant(
                $"| {Number(line.Ms / 1000.0)} | {line.Why} | {Cell(line.What)} | {Cell(details)} | {Cell(Invariant($"{line.Row?.ToString(CultureInfo.InvariantCulture) ?? "?"}, {line.Flag ?? "?"}"))} | {Spot(line) ?? "?"} |"));
        }
        text.AppendLine();
    }

    private static string MapName(IReadOnlyList<TrailLine> lines, int map) =>
        lines.FirstOrDefault(l => l.Map == map && l.Field is not null)?.Field is { } field
            ? Invariant($"Map {map} ({field})")
            : Invariant($"Map {map}");

    private static string? Spot(TrailLine line) =>
        line.X is { } x && line.Y is { } y && line.Z is { } z ? $"{Number(x)}, {Number(y)}, {Number(z)}" : null;

    // The trail writes an exit as "x,y,z".
    private static string Spot(string exit) => exit.Replace(",", ", ", StringComparison.Ordinal);

    private static string Number(double value) => value.ToString("0.#", CultureInfo.InvariantCulture);

    private static string Cell(string? text) =>
        string.IsNullOrEmpty(text) ? "" : text.Replace("|", "\\|", StringComparison.Ordinal);

    private static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}

/// <summary>A crossing from map <paramref name="From"/> to map <paramref name="To"/>: the last spot on the map left,
/// the first on the map reached, and how many times it was crossed.</summary>
public sealed record MapLink(int From, int To, string Exit, string Arrival, int Times);
