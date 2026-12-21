using System.Globalization;
using System.Net;
using System.Text;
using Metaphor.FieldWalk;

namespace Metaphor.WalkView;

/// <summary>Writes the pages (#2401): for each walk and each map it visited, an SVG and an HTML page that holds it beside the
/// text list of the walk's stops, a page for each map no walk visited, and an index of the walks. All of it derives from
/// game data, so it goes to the git-ignored <c>out/</c>, never into a commit.</summary>
public static class WalkPages
{
    private const string Style = "body{font-family:system-ui,sans-serif;margin:1rem auto;max-width:72rem;padding:0 1rem;line-height:1.4;color:#111;background:#fff}" +
        "table{border-collapse:collapse;width:100%}th,td{border:1px solid #767676;padding:.25rem .5rem;text-align:left;vertical-align:top}" +
        "th{background:#e8e8e8}svg.map{width:100%;height:auto;border:1px solid #767676}a{color:#0b4fa8}a:focus,a:hover{outline:3px solid #0b4fa8}" +
        ".skip{position:absolute;left:-999px}.skip:focus{left:0}.legend li{display:flex;align-items:center;gap:.5rem}ul.legend{list-style:none;padding:0}" +
        ".fail{font-weight:bold}";

    /// <summary>Writes every page into <paramref name="folder"/>; returns how many.</summary>
    public static int Write(TraceFolder trace, MapOverlay overlay, string folder)
    {
        ArgumentNullException.ThrowIfNull(trace);
        ArgumentNullException.ThrowIfNull(overlay);
        Directory.CreateDirectory(folder);
        var count = 0;
        foreach (var walk in trace.Walks)
        {
            foreach (var id in walk.Maps.Where(trace.Maps.ContainsKey))
            {
                count += Page(trace, overlay, folder, walk, trace.Maps[id]);
            }
        }
        foreach (var map in trace.Maps.Values.Where(map => !trace.Walks.Any(walk => walk.Maps.Contains(map.Map))))
        {
            count += Page(trace, overlay, folder, null, map);
        }
        File.WriteAllText(Path.Combine(folder, "index.html"), Index(trace));
        return count + 1;
    }

    /// <summary>The file name's stem of <paramref name="walk"/>'s page for map <paramref name="map"/>.</summary>
    public static string Stem(TracedWalk? walk, int map) => walk is null ? $"map-{map}" : $"{walk.Stem}-map-{map}";

    /// <summary>How the walk ended, in words.</summary>
    public static string Outcome(TracedWalk walk)
    {
        ArgumentNullException.ThrowIfNull(walk);
        return walk.Header is not { } header
            ? "empty trace"
            : header.Reached == true ? "reached" : "not reached" + (header.Why is { } why ? ": " + why : "");
    }

    /// <summary>The stops of <paramref name="walk"/>: every step but a move, numbered through the walk, each with the nearest
    /// named thing on its map.</summary>
    public static IReadOnlyList<WalkStop> Stops(TraceFolder trace, MapOverlay overlay, TracedWalk walk)
    {
        ArgumentNullException.ThrowIfNull(trace);
        ArgumentNullException.ThrowIfNull(overlay);
        ArgumentNullException.ThrowIfNull(walk);
        return [.. walk.Steps.Where(step => step.Event != "move").Select((step, i) => new WalkStop(i + 1, step, Nearest(trace, overlay, step)))];
    }

    private static string? Nearest(TraceFolder trace, MapOverlay overlay, TraceStep step)
    {
        var named = overlay.On(step.Map).Where(mark => mark.Name is not null).Select(mark => (mark.Name!, mark.Kind, mark.X, mark.Z))
            .Concat((trace.Maps.TryGetValue(step.Map, out var map) ? map.Things ?? [] : []).Select(thing => (thing.Name ?? thing.Id, thing.Kind, thing.X, thing.Z)))
            .Select(item => (item.Item1, item.Kind, Distance: MathF.Sqrt(((item.X - step.X) * (item.X - step.X)) + ((item.Z - step.Z) * (item.Z - step.Z)))))
            .OrderBy(item => item.Distance).ToList();
        return named is [var near, ..] ? string.Create(CultureInfo.InvariantCulture, $"{near.Item1} ({near.Kind}), {near.Distance:0} units away") : null;
    }

    private static int Page(TraceFolder trace, MapOverlay overlay, string folder, TracedWalk? walk, TraceMap map)
    {
        var stops = walk is null ? [] : Stops(trace, overlay, walk);
        var here = stops.Where(stop => stop.Step.Map == map.Map).ToList();
        var title = walk is null
            ? $"Map {map.Map} {map.Name}: no walk visited it"
            : $"Walk {walk.Name} on map {map.Map} {map.Name}: {Outcome(walk)}";
        var steps = walk?.Steps ?? [];
        var description = Describe(map, steps, here, walk is not null);
        var svg = MapSvg.Draw(map, overlay.On(map.Map), steps, here, title, description);
        var stem = Stem(walk, map.Map);
        File.WriteAllText(Path.Combine(folder, stem + ".svg"), "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n" + svg + "\n");
        File.WriteAllText(Path.Combine(folder, stem + ".html"), Html(title, description, svg, trace, walk, map, here));
        return 2;
    }

    private static string Describe(TraceMap map, IReadOnlyList<TraceStep> steps, List<WalkStop> here, bool walked)
    {
        var floor = map.Floor ?? [];
        var text = new StringBuilder($"Top-down view of map {map.Map}, with +Z up. ");
        text.Append(floor.Count > 0
            ? string.Create(CultureInfo.InvariantCulture, $"The floor is shaded by height, from {floor.Min(s => s.Y)} to {floor.Max(s => s.Y)}. ")
            : map.Rects is { Count: > 0 } ? "The floor is the map's ground. " : "The map has no floor in the trace. ");
        text.Append(string.Create(CultureInfo.InvariantCulture, $"{map.Things?.Count ?? 0} named things are placed on it. "));
        if (walked)
        {
            var onMap = steps.Count(step => step.Map == map.Map);
            text.Append(string.Create(CultureInfo.InvariantCulture, $"The walk's path has {onMap} points here and {here.Count} stops"));
            text.Append(here.Count > 0 ? ": " + string.Join(", ", here.GroupBy(stop => stop.Step.Event).Select(g => $"{g.Count()} {g.Key}")) + "." : ".");
        }
        return text.ToString();
    }

    private static string Html(string title, string description, string svg, TraceFolder trace, TracedWalk? walk, TraceMap map, List<WalkStop> stops)
    {
        var html = new StringBuilder();
        html.Append(CultureInfo.InvariantCulture, $"<!DOCTYPE html>\n<html lang=\"en\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width, initial-scale=1\"><title>{Esc(title)}</title><style>{Style}</style></head><body>\n");
        html.Append("<a class=\"skip\" href=\"#stops\">Skip to the list of stops</a>\n<nav aria-label=\"Pages\"><a href=\"index.html\">All walks</a>");
        foreach (var other in walk?.Maps.Where(id => id != map.Map && trace.Maps.ContainsKey(id)) ?? [])
        {
            html.Append(CultureInfo.InvariantCulture, $" | <a href=\"{Esc(Stem(walk, other))}.html\">Map {other}</a>");
        }
        html.Append(CultureInfo.InvariantCulture, $"</nav>\n<main><h1>{Esc(title)}</h1>\n");
        html.Append(CultureInfo.InvariantCulture, $"<figure>{svg}<figcaption>{Esc(description)}</figcaption></figure>\n");
        html.Append("<h2>Legend</h2><ul class=\"legend\">");
        foreach (var (meaning, glyph) in MapSvg.StopLegend)
        {
            html.Append(CultureInfo.InvariantCulture, $"<li>{glyph}<span>{Esc(meaning)}</span></li>");
        }
        html.Append(CultureInfo.InvariantCulture, $"<li><svg viewBox=\"0 0 24 8\" width=\"24\" height=\"8\" aria-hidden=\"true\"><line x1=\"0\" y1=\"4\" x2=\"24\" y2=\"4\" stroke=\"{MapSvg.PathColour}\" stroke-width=\"3\"/></svg><span>the walk's path</span></li>");
        html.Append("<li><span>Floor shades run from light (low) to dark (high). Squares are named things placed on the map; hexagons and dashed arrows are the data's mechanisms (lifts, jumps, drops, locks, switches); triangles are ways on; plus signs are markers; rings are arrivals.</span></li></ul>\n");
        html.Append("<h2 id=\"stops\">Stops</h2>\n");
        if (stops.Count == 0)
        {
            html.Append(walk is null ? "<p>No walk visited this map.</p>\n" : "<p>The walk has no stops on this map.</p>\n");
        }
        else
        {
            html.Append("<table><caption>The walk's stops on this map, in order</caption><thead><tr><th scope=\"col\">Stop</th><th scope=\"col\">Step</th><th scope=\"col\">Time</th><th scope=\"col\">Position (x, z), height</th><th scope=\"col\">Event</th><th scope=\"col\">Nearest named thing</th></tr></thead><tbody>\n");
            foreach (var stop in stops)
            {
                var s = stop.Step;
                html.Append(string.Create(CultureInfo.InvariantCulture,
                    $"<tr id=\"stop-{stop.Number}\"><th scope=\"row\">{stop.Number}</th><td>{s.N}</td><td>{s.Ms / 1000.0:0.0} s</td><td>({s.X:0}, {s.Z:0}), {s.Y:0}</td><td>{Esc(s.Event)}{(s.Text is { Length: > 0 } text ? ": " + Esc(text) : "")}</td><td>{Esc(stop.Nearest ?? "none on this map")}</td></tr>\n"));
            }
            html.Append("</tbody></table>\n");
        }
        return html.Append("</main></body></html>\n").ToString();
    }

    private static string Index(TraceFolder trace)
    {
        var html = new StringBuilder();
        html.Append(CultureInfo.InvariantCulture, $"<!DOCTYPE html>\n<html lang=\"en\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width, initial-scale=1\"><title>Virtual walks: a page for each map</title><style>{Style}</style></head><body><main>\n");
        html.Append(CultureInfo.InvariantCulture, $"<h1>Virtual walks: a page for each map</h1>\n<p>{trace.Walks.Count} walks, {trace.Walks.Count(walk => walk.Header?.Reached != true)} not reached. Each page draws the map's floor and what is placed on it with the walk's path over it, and lists the walk's stops as text.</p>\n");
        html.Append("<table><caption>Walks, those not reached first</caption><thead><tr><th scope=\"col\">Walk</th><th scope=\"col\">Player</th><th scope=\"col\">Result</th><th scope=\"col\">Maps</th></tr></thead><tbody>\n");
        foreach (var walk in trace.Walks.OrderBy(walk => walk.Header?.Reached == true).ThenBy(walk => walk.Stem, StringComparer.Ordinal))
        {
            var links = string.Join(", ", walk.Maps.Where(trace.Maps.ContainsKey).Select(id => $"<a href=\"{Esc(Stem(walk, id))}.html\">map {id}</a>"));
            html.Append(CultureInfo.InvariantCulture, $"<tr><th scope=\"row\">{Esc(walk.Name)}</th><td>{Esc(walk.Header?.Player ?? "")}</td><td>{Esc(Outcome(walk))}</td><td>{(links.Length > 0 ? links : "none")}</td></tr>\n");
        }
        html.Append("</tbody></table>\n");
        var unwalked = trace.Maps.Keys.Where(id => !trace.Walks.Any(walk => walk.Maps.Contains(id))).Order().ToList();
        if (unwalked.Count > 0)
        {
            html.Append("<h2>Maps no walk visited</h2><ul>" + string.Concat(unwalked.Select(id => $"<li><a href=\"map-{id}.html\">map {id}</a></li>")) + "</ul>\n");
        }
        return html.Append("</main></body></html>\n").ToString();
    }

    private static string Esc(string text) => WebUtility.HtmlEncode(text);
}
