using System.Globalization;

namespace Metaphor.StoryFlags;

/// <summary>What the check found: observed items the graph holds, ones it doesn't, and pairs the graph's edges order
/// the other way round from the play (a later item's node leads to an earlier one's). <see cref="ListAgrees"/> and
/// <see cref="ListDisagrees"/> count the pairs whose first nodes come in the play's order, or not, in the node list.
/// </summary>
public sealed record CheckResult(
    IReadOnlyList<string> Matched,
    IReadOnlyList<string> Missing,
    IReadOnlyList<(string Earlier, string Later)> Contradictions,
    int OrderedPairs,
    int ListAgrees = 0,
    int ListDisagrees = 0);

/// <summary>Checks a graph against what a play session saw, in order: <c>scene &lt;id&gt;</c> for a scene that started
/// and <c>flag 0x&lt;n&gt;</c> for a story flag seen on, one a line. Lines of any other shape are skipped.</summary>
public static class EvidenceCheck
{
    /// <summary>Each observed item's nodes (the ones playing the scene or setting the flag); a pair contradicts the
    /// graph when every node of the later item reaches every node of the earlier one and none the other way.
    /// <see cref="CheckResult.OrderedPairs"/> counts the pairs the graph orders the same way as the play.</summary>
    public static CheckResult Run(StoryGraph graph, IEnumerable<string> lines)
    {
        var items = new List<(string Item, List<string> Nodes)>();
        var missing = new List<string>();
        foreach (var line in lines)
        {
            var parts = line.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 2 || items.Any(i => i.Item == line.Trim()) || missing.Contains(line.Trim()))
            {
                continue;
            }
            List<string>? nodes = parts[0] switch
            {
                "scene" => [.. graph.Nodes.Where(n => n.Scenes.Contains(parts[1])).Select(n => n.Id)],
                "flag" when TryFlag(parts[1], out var flag) => [.. graph.Nodes.Where(n => n.Sets.Contains(flag)).Select(n => n.Id)],
                _ => null,
            };
            if (nodes is null)
            {
                continue;
            }
            var item = $"{parts[0]} {parts[1]}";
            if (nodes.Count == 0)
            {
                missing.Add(item);
            }
            else
            {
                items.Add((item, nodes));
            }
        }
        var contradictions = new List<(string, string)>();
        var ordered = 0;
        var position = graph.Nodes.Select((n, i) => (n.Id, i)).ToDictionary(p => p.Id, p => p.i);
        int First(List<string> nodes) => nodes.Min(n => position[n]);
        int agrees = 0, disagrees = 0;
        for (var a = 0; a < items.Count; a++)
        {
            for (var b = a + 1; b < items.Count; b++)
            {
                // A flag is logged when the mod first reads it, which may be well after it was set, so a flag seen
                // later says nothing about order.
                if (items[b].Item.StartsWith("flag ", StringComparison.Ordinal))
                {
                    continue;
                }
                var (first, second) = (First(items[a].Nodes), First(items[b].Nodes));
                agrees += first <= second ? 1 : 0;
                disagrees += first > second ? 1 : 0;
                var forward = items[a].Nodes.Any(x => items[b].Nodes.Any(y => graph.Reaches(x, y)));
                var backward = items[b].Nodes.All(y => items[a].Nodes.All(x => graph.Reaches(y, x)));
                if (backward && !forward)
                {
                    contradictions.Add((items[a].Item, items[b].Item));
                }
                else if (forward)
                {
                    ordered++;
                }
            }
        }
        return new([.. items.Select(i => i.Item)], missing, contradictions, ordered, agrees, disagrees);
    }

    private static bool TryFlag(string text, out int flag) =>
        int.TryParse(text.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? text[2..] : text,
            NumberStyles.HexNumber, CultureInfo.InvariantCulture, out flag);
}
