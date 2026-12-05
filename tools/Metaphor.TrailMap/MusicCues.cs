using System.Globalization;
using System.Text;

namespace Metaphor.TrailMap;

/// <summary>One BGM cue from the trail (#1615): its id, how long each play lasted, and how long it played on each field
/// (or map, when the line named no field), longest first.</summary>
public sealed record MusicCue(string Cue, IReadOnlyList<long> Plays, IReadOnlyList<KeyValuePair<string, long>> Areas)
{
    public long Total => Plays.Sum();
}

/// <summary>The cue-to-area map from a Debug trail with the playthrough probes (#1615): each <c>bgm</c> line starts its
/// cue, which plays until the next <c>bgm</c> line, the trail's end, or a restart (time going back). The time between
/// two lines goes to the earlier line's field, so each cue gets the fields where it played and for how long.</summary>
public static class MusicCues
{
    /// <summary>The most plays one row lists; the rest are counted.</summary>
    public const int PlayLimit = 12;

    /// <summary>Each cue heard, in the order first heard.</summary>
    public static IReadOnlyList<MusicCue> Learn(IReadOnlyList<TrailLine> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        var order = new List<string>();
        var plays = new Dictionary<string, List<long>>(StringComparer.Ordinal);
        var areas = new Dictionary<string, Dictionary<string, long>>(StringComparer.Ordinal);
        string? cue = null;
        long started = 0;
        TrailLine? last = null;
        foreach (var line in lines)
        {
            if (last is not null && line.Ms < last.Ms)
            {
                // A restart: what played ends at the last line before it.
                End(last.Ms);
                cue = null;
            }
            else if (last is not null && cue is not null && Area(last) is { } area)
            {
                var spent = areas[cue];
                spent[area] = spent.GetValueOrDefault(area) + (line.Ms - last.Ms);
            }
            if (line.Why == "bgm" && line.What is { } heard)
            {
                End(line.Ms);
                cue = heard;
                started = line.Ms;
                if (!plays.ContainsKey(heard))
                {
                    order.Add(heard);
                    plays[heard] = [];
                    areas[heard] = new(StringComparer.Ordinal);
                }
            }
            last = line;
        }
        if (last is not null)
        {
            End(last.Ms);
        }
        return [.. order.Select(id => new MusicCue(
            id, plays[id], [.. areas[id].OrderByDescending(area => area.Value).ThenBy(area => area.Key, StringComparer.Ordinal)]))];

        void End(long at)
        {
            if (cue is not null)
            {
                plays[cue].Add(at - started);
                cue = null;
            }
        }
    }

    /// <summary>The cues as a Markdown table: each cue's plays, total time and the fields where it played.</summary>
    public static string Write(IReadOnlyList<TrailLine> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        var text = new StringBuilder()
            .AppendLine("# Music cues").AppendLine()
            .AppendLine("Each BGM cue the trail's `bgm` lines heard, with how long each play lasted and where it played.")
            .AppendLine()
            .AppendLine("| Cue | Total | Plays | Fields |").AppendLine("|---|---|---|---|");
        foreach (var cue in Learn(lines))
        {
            var plays = string.Join(", ", cue.Plays.Take(PlayLimit).Select(Time));
            if (cue.Plays.Count > PlayLimit)
            {
                plays += string.Create(CultureInfo.InvariantCulture, $" and {cue.Plays.Count - PlayLimit} more");
            }
            var fields = string.Join(", ", cue.Areas.Select(area => $"{area.Key} ({Time(area.Value)})"));
            text.AppendLine(string.Create(CultureInfo.InvariantCulture,
                $"| {cue.Cue} | {Time(cue.Total)} | {plays} | {fields} |"));
        }
        return text.ToString();
    }

    private static string? Area(TrailLine line) =>
        line.Field ?? (line.Map is { } map ? "map " + map.ToString(CultureInfo.InvariantCulture) : null);

    private static string Time(long ms) =>
        string.Create(CultureInfo.InvariantCulture, $"{ms / 60000}:{ms / 1000 % 60:00}");
}
