using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Metaphor.Features.Dialogue;
using CardEntry = Metaphor.Features.Dialogue.SceneEntry;

namespace Metaphor.ScriptTable;

/// <summary>One description as its last flag left it.</summary>
/// <param name="Scene">The scene's id.</param>
/// <param name="Entry">The card's id for the entry, or its anchor in a log from before #2494.</param>
/// <param name="At">Its time in the movie as the flag logged it, or null.</param>
/// <param name="Kind">The last kind flagged; <see cref="DescriptionFlagList.Cleared"/> when it was taken back.</param>
public sealed record DescriptionFlag(string Scene, string Entry, double? At, string Kind);

/// <summary>The scene description flags in a report log (#2494), each with the description it is on. The log is a
/// player's file, so a line that isn't shaped as <see cref="DescriptionFlags"/> writes it is passed over.</summary>
public static partial class DescriptionFlagList
{
    /// <summary>The kind the flag key's last step logs.</summary>
    public const string Cleared = "cleared";

    /// <summary>Each description flagged in <paramref name="lines"/>, in the order first flagged, with its last kind. A flag
    /// on several entries said together is a flag on each.</summary>
    public static IReadOnlyList<DescriptionFlag> Read(IEnumerable<string> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        var order = new List<(string, string)>();
        var last = new Dictionary<(string, string), DescriptionFlag>();
        foreach (var line in lines)
        {
            var match = FlagLine().Match(line);
            if (!match.Success)
            {
                continue;
            }
            var entries = match.Groups[match.Groups["entry"].Success ? "entry" : "anchor"].Value;
            double? at = double.TryParse(match.Groups["at"].Value, CultureInfo.InvariantCulture, out var time) ? time : null;
            foreach (var entry in entries.Split(',', StringSplitOptions.RemoveEmptyEntries))
            {
                var flag = new DescriptionFlag(match.Groups["scene"].Value, entry, at, match.Groups["kind"].Value);
                if (last.TryAdd((flag.Scene, entry), flag))
                {
                    order.Add((flag.Scene, entry));
                }
                last[(flag.Scene, entry)] = flag;
            }
        }
        return [.. order.Select(key => last[key])];
    }

    /// <summary>The flags that stand, each as a line of scene, entry, time and kind, then the description's text from
    /// <paramref name="cards"/>; last, how many were cleared.</summary>
    public static string Report(IReadOnlyList<DescriptionFlag> flags, IReadOnlyDictionary<string, SceneCard> cards)
    {
        ArgumentNullException.ThrowIfNull(flags);
        ArgumentNullException.ThrowIfNull(cards);
        var report = new StringBuilder();
        var standing = flags.Where(flag => flag.Kind != Cleared).ToList();
        foreach (var flag in standing)
        {
            var found = Entries(flag, cards);
            var at = flag.At ?? (found.Count == 1 ? found[0].At : null);
            report.Append(CultureInfo.InvariantCulture, $"{flag.Scene}  {flag.Entry}  ");
            if (at is { } seconds)
            {
                report.Append(CultureInfo.InvariantCulture, $"at {seconds:0.###} s  ");
            }
            report.AppendLine(flag.Kind);
            report.Append("  ").AppendLine(found.Count switch
            {
                0 when !cards.ContainsKey(flag.Scene) => "(no card for this scene in the cards folder)",
                0 => "(the card has no such entry now)",
                1 => found[0].Text,
                _ => string.Create(CultureInfo.InvariantCulture, $"(one of {found.Count} entries; this log doesn't say which)"),
            });
        }
        report.Append(CultureInfo.InvariantCulture, $"{standing.Count} flagged, {flags.Count - standing.Count} cleared").AppendLine();
        return report.ToString();
    }

    // By the entry's id, else by its anchor.
    private static List<CardEntry> Entries(DescriptionFlag flag, IReadOnlyDictionary<string, SceneCard> cards)
    {
        if (!cards.TryGetValue(flag.Scene, out var card))
        {
            return [];
        }
        var byId = card.Entries.Where(entry => SceneProbe.EntryId(entry) == flag.Entry).ToList();
        return byId.Count > 0 ? byId : [.. card.Entries.Where(entry => SceneProbe.Anchor(entry) == flag.Entry)];
    }

    [GeneratedRegex(
        @"^\d+ ms description-flag scene=(?<scene>[\w.-]+) anchor=(?<anchor>[\w:.,-]+)(?: entry=(?<entry>[\w:.,-]+))?(?: at=(?<at>[\d.]+))? kind=(?<kind>[a-z-]+)\s*$",
        RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex FlagLine();
}
