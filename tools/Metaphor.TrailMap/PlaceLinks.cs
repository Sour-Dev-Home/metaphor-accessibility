using System.Globalization;
using System.Text;

namespace Metaphor.TrailMap;

/// <summary>A field learned to belong to a travel map place (#1593): the field, the place's region and id, and how many
/// travels showed it.</summary>
public sealed record PlaceLink(string Field, int Region, int Place, int Times);

/// <summary>Learns which travel map place each field belongs to from a Debug trail (#1593): the last <c>place</c> line
/// (the pin coming to rest on a place) followed by a <c>map</c> line with no <c>move</c> between them is a travel, and
/// the field it arrived on belongs to that place. Walking after closing the map writes a <c>move</c> first, so a map
/// closed without travelling links nothing. The rows are proposed for <c>data/objectives/places.json</c>, for review.
/// </summary>
public static class PlaceLinks
{
    /// <summary>Each field's place, in the order first travelled to; a field seen under two places keeps the one seen
    /// most.</summary>
    public static IReadOnlyList<PlaceLink> Learn(IReadOnlyList<TrailLine> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        var seen = new List<PlaceLink>();
        (int Region, int Place)? picked = null;
        foreach (var line in lines)
        {
            switch (line.Why)
            {
                case "start" or "move":
                    picked = null;
                    break;
                case "place" when Number(line, "region") is { } region && Number(line, "place") is { } place:
                    picked = (region, place);
                    break;
                case "map" when picked is { } travel && line.Field is { } field:
                    var at = seen.FindIndex(link => link.Field == field && (link.Region, link.Place) == travel);
                    if (at < 0)
                    {
                        seen.Add(new(field, travel.Region, travel.Place, 1));
                    }
                    else
                    {
                        seen[at] = seen[at] with { Times = seen[at].Times + 1 };
                    }
                    picked = null;
                    break;
            }
        }
        return [.. seen.GroupBy(link => link.Field, StringComparer.Ordinal).Select(field => field.MaxBy(link => link.Times)!)];
    }

    /// <summary>The links as a <c>places.json</c> proposal, with how many travels showed each.</summary>
    public static string Write(IReadOnlyList<TrailLine> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        var links = Learn(lines);
        var text = new StringBuilder()
            .AppendLine("# Place links").AppendLine()
            .AppendLine("Learned from the trail's travels for review; nothing is written to `places.json`.").AppendLine()
            .AppendLine("| Field | Region | Place | Travels |").AppendLine("|---|---|---|---|");
        foreach (var link in links)
        {
            text.AppendLine(string.Create(CultureInfo.InvariantCulture,
                $"| {link.Field} | {link.Region} | {link.Place} | {link.Times} |"));
        }
        text.AppendLine().AppendLine("```json").AppendLine("[");
        for (var i = 0; i < links.Count; i++)
        {
            text.AppendLine(string.Create(CultureInfo.InvariantCulture,
                $"  {{ \"field\": \"{links[i].Field}\", \"region\": {links[i].Region}, \"place\": {links[i].Place} }}{(i + 1 < links.Count ? "," : "")}"));
        }
        return text.AppendLine("]").AppendLine("```").ToString();
    }

    private static int? Number(TrailLine line, string key) =>
        line.Data.TryGetValue(key, out var text) &&
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var value)
            ? value
            : null;
}
