using System.Globalization;
using System.Text;

namespace Metaphor.TrailMap;

/// <summary>One kind on one map, logged against the data (#1619): how many the <c>area</c> line listed (with those past
/// its limit, which it only counted), how many the data places, and how many of each side found the other.</summary>
public sealed record KindCheck(string Kind, int Logged, int Data, int Matched, int Missing, int Extra, int Unlisted);

/// <summary>The <c>verify</c> report (#1619 item 7): each map's last <c>area</c> snapshot from the session probes
/// against <c>data/fields/*.json</c>, per kind. A logged unit matches a data thing by id (the number after the last
/// <c>-</c> of <c>door-4</c> against a data <c>id</c> of 4, or the same text), else by spot within
/// <see cref="Reach"/>. <c>missing</c> is data the session didn't log, <c>extra</c> what it logged the data lacks. Then
/// each polled BGM cue against the cue table's ids, and whether the object's <c>+0x84</c> matched its player's cue.
/// </summary>
public static class FieldVerify
{
    /// <summary>How far, in the game's units, a logged spot may be from the data's to match.</summary>
    public const double Reach = 200;

    private static readonly string[] Order = ["person", "door", "chest", "enemy", "pickup", "examinable"];

    /// <summary>Each kind logged or placed on <paramref name="map"/>'s snapshot <paramref name="area"/>.</summary>
    public static IReadOnlyList<KindCheck> Check(TrailLine area, int map, FieldData data)
    {
        ArgumentNullException.ThrowIfNull(area);
        ArgumentNullException.ThrowIfNull(data);
        var checks = new List<KindCheck>();
        foreach (var kind in Order)
        {
            var logged = area.Data.TryGetValue(kind, out var list) ? Logged(list) : [];
            var unlisted = area.Data.TryGetValue(kind + "More", out var more) &&
                int.TryParse(more, NumberStyles.Integer, CultureInfo.InvariantCulture, out var count) ? count : 0;
            var placed = data.Things(map, kind);
            if (logged.Count + unlisted == 0 && placed is not { Count: > 0 })
            {
                continue;
            }
            if (placed is null)
            {
                checks.Add(new(kind, logged.Count + unlisted, -1, 0, 0, 0, unlisted));
                continue;
            }
            var matched = Match(logged, placed);
            checks.Add(new(kind, logged.Count + unlisted, placed.Count, matched, placed.Count - matched,
                logged.Count - matched, unlisted));
        }
        return checks;
    }

    // Ids first, then the nearest spot within reach; each data thing matches once.
    private static int Match(List<(string Id, double[]? At)> logged, IReadOnlyList<FieldThing> placed)
    {
        var free = placed.ToList();
        var left = new List<(string Id, double[]? At)>();
        var matched = 0;
        foreach (var unit in logged)
        {
            var byId = free.FindIndex(thing => thing.Id is { } id && SameId(unit.Id, id));
            if (byId >= 0)
            {
                free.RemoveAt(byId);
                matched++;
            }
            else
            {
                left.Add(unit);
            }
        }
        foreach (var unit in left)
        {
            if (unit.At is not { } at)
            {
                continue;
            }
            var nearest = free.Where(thing => thing.At is not null)
                .Select(thing => (Thing: thing, Distance: Distance(at, thing.At!)))
                .Where(pair => pair.Distance <= Reach).OrderBy(pair => pair.Distance).FirstOrDefault();
            if (nearest.Thing is not null)
            {
                free.Remove(nearest.Thing);
                matched++;
            }
        }
        return matched;
    }

    private static bool SameId(string logged, string data) =>
        logged == data || (logged.LastIndexOf('-') is var dash and >= 0 && logged[(dash + 1)..] == data &&
            int.TryParse(data, NumberStyles.Integer, CultureInfo.InvariantCulture, out _));

    private static double Distance(double[] a, double[] b) =>
        Math.Sqrt(Math.Pow(a[0] - b[0], 2) + Math.Pow(a[1] - b[1], 2) + Math.Pow(a[2] - b[2], 2));

    // "id@x,y,z" entries, ";" between; a spot that doesn't parse is none.
    private static List<(string Id, double[]? At)> Logged(string list) =>
        [.. list.Split(';', StringSplitOptions.RemoveEmptyEntries).Select(entry =>
        {
            var at = entry.LastIndexOf('@');
            var id = at < 0 ? entry : entry[..at];
            var axes = at < 0 ? Array.Empty<string>() : entry[(at + 1)..].Split(',');
            var spot = axes.Length == 3 && axes.All(axis => double.TryParse(
                axis, NumberStyles.Float, CultureInfo.InvariantCulture, out _))
                ? axes.Select(axis => double.Parse(axis, CultureInfo.InvariantCulture)).ToArray() : null;
            return (id, spot);
        })];

    /// <summary>The report as Markdown, with <paramref name="cueIds"/> the cue table's ids, or null without one.</summary>
    public static string Write(IReadOnlyList<TrailLine> lines, FieldData data, IReadOnlySet<string>? cueIds)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(data);
        var areas = new SortedDictionary<int, TrailLine>();
        foreach (var line in lines)
        {
            if (line.Why == "area" && int.TryParse(line.What, NumberStyles.Integer, CultureInfo.InvariantCulture, out var map))
            {
                areas[map] = line;
            }
        }
        var text = new StringBuilder().AppendLine("# Verify: session snapshots against data/fields").AppendLine()
            .AppendLine(Invariant($"{areas.Count} maps snapped, {areas.Keys.Count(data.Maps.Contains)} with data.") +
                " Each map's last `area` line; `missing` is data not logged, `extra` logged but not in the data.")
            .AppendLine();
        foreach (var (map, area) in areas)
        {
            var fields = data.FieldsOf(map);
            text.AppendLine(Invariant($"## Map {map}{(fields.Count > 0 ? $" ({string.Join(", ", fields)})" : "")}"))
                .AppendLine();
            if (fields.Count == 0)
            {
                text.AppendLine("No data for this map.").AppendLine();
                continue;
            }
            text.AppendLine("| Kind | Logged | Data | Matched | Missing | Extra |").AppendLine("|---|---|---|---|---|---|");
            foreach (var check in Check(area, map, data))
            {
                var logged = check.Unlisted > 0 ? Invariant($"{check.Logged} ({check.Unlisted} unlisted)")
                    : Invariant($"{check.Logged}");
                text.AppendLine(check.Data < 0
                    ? Invariant($"| {check.Kind} | {logged} | no list | | | |")
                    : Invariant($"| {check.Kind} | {logged} | {check.Data} | {check.Matched} | {check.Missing} | {check.Extra} |"));
            }
            text.AppendLine();
        }
        Cues(text, lines, cueIds);
        return text.ToString();
    }

    // Each cue the bgm lines heard: how often, whether the cue table has it, and whether +0x84 matched the player's cue.
    private static void Cues(StringBuilder text, IReadOnlyList<TrailLine> lines, IReadOnlySet<string>? cueIds)
    {
        var heard = lines.Where(line => line.Why == "bgm" && line.What is not null).GroupBy(line => line.What!)
            .ToList();
        text.AppendLine("## BGM cues").AppendLine();
        if (heard.Count == 0)
        {
            text.AppendLine("No `bgm` lines.");
            return;
        }
        text.AppendLine(cueIds is null ? "No cue table given (`--cues bgm-cues.csv`)." : Invariant(
                $"{heard.Count(cue => cueIds.Contains(cue.Key))} of {heard.Count} cues heard are ids in the cue table."))
            .AppendLine().AppendLine("| Cue | Lines | In table | Same as player cue |").AppendLine("|---|---|---|---|");
        foreach (var cue in heard)
        {
            var same = cue.Count(line => line.Data.TryGetValue("playerCue", out var player) && player == cue.Key);
            var inTable = cueIds is null ? "?" : cueIds.Contains(cue.Key) ? "yes" : "no";
            text.AppendLine(Invariant($"| {cue.Key} | {cue.Count()} | {inTable} | {same} of {cue.Count()} |"));
        }
    }

    private static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
