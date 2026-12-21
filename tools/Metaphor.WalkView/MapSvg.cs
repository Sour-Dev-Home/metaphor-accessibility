using System.Globalization;
using System.Net;
using System.Text;
using Metaphor.FieldWalk;

namespace Metaphor.WalkView;

/// <summary>A stop on a walk's path (#2401): a step that is more than a move, numbered through the walk, and the nearest
/// named thing on its map (null when the map has none).</summary>
public sealed record WalkStop(int Number, TraceStep Step, string? Nearest);

/// <summary>Draws one map as a self-contained SVG, seen from above with +Z up: the floor shaded by height, what is placed
/// on it, the walk's path and its numbered stops. The colours are the Okabe-Ito set, which stays apart for the common
/// kinds of colour blindness, and every stop also has a shape and a number.</summary>
public static class MapSvg
{
    /// <summary>The floor's shades, from the lowest height to the highest.</summary>
    public static readonly IReadOnlyList<string> Shades = ["#eef1f4", "#d5dce3", "#bcc7d1", "#9fb0bf", "#8097ab", "#617a90"];

    /// <summary>The path's colour.</summary>
    public const string PathColour = "#0072B2";

    /// <summary>How many named marks are labelled on one map: more crowd the page, and the stop list names them anyway.</summary>
    public const int MaxLabels = 80;

    // What a stop looks like, by its event: its fill and its shape.
    private static readonly Dictionary<string, (string Fill, string Shape, string Meaning)> Styles = new()
    {
        ["start"] = ("#56B4E9", "circle", "where the walk starts"),
        ["bump"] = ("#E69F00", "square", "a bump into a wall"),
        ["replan"] = ("#F0E442", "diamond", "a replan: a sidestep, or the nearest door asked for"),
        ["crossing"] = ("#CC79A7", "diamond", "a hop the walk assumed"),
        ["give-up"] = ("#D55E00", "triangle", "the player gives up"),
        ["reached"] = ("#009E73", "circle", "the goal's flag is set"),
        ["act"] = ("#FFFFFF", "circle", "another act of the player"),
        ["end"] = ("#FFFFFF", "circle", "where the walk ends"),
    };

    /// <summary>The kinds of stop, each with its meaning and a small SVG drawing of it, for a legend.</summary>
    public static IEnumerable<(string Meaning, string Glyph)> StopLegend =>
        Styles.Select(style => (style.Value.Meaning, $"<svg viewBox=\"-12 -12 24 24\" width=\"24\" height=\"24\" aria-hidden=\"true\">{Shape(style.Key, 0, 0, 9, 1.5f)}</svg>"));

    /// <summary>The map <paramref name="map"/>'s drawing: <paramref name="marks"/> placed on it, <paramref name="walk"/>'s
    /// steps (those on other maps break the line), and its <paramref name="stops"/> here. <paramref name="title"/> and
    /// <paramref name="description"/> are what a screen reader says.</summary>
    public static string Draw(
        TraceMap map, IReadOnlyList<Mark> marks, IReadOnlyList<TraceStep> walk, IReadOnlyList<WalkStop> stops, string title, string description)
    {
        ArgumentNullException.ThrowIfNull(map);
        var here = walk.Where(step => step.Map == map.Map).ToList();
        var (minX, minZ, maxX, maxZ) = Bounds(map, here, marks);
        var span = Math.Max(maxX - minX, maxZ - minZ);
        var (stroke, radius) = (span / 450, span / 70);
        var svg = new StringBuilder();
        svg.Append(CultureInfo.InvariantCulture,
            $"<svg xmlns=\"http://www.w3.org/2000/svg\" class=\"map\" role=\"img\" aria-labelledby=\"t d\" viewBox=\"{minX:0.#} {-maxZ:0.#} {maxX - minX:0.#} {maxZ - minZ:0.#}\" width=\"900\" height=\"{900 * (maxZ - minZ) / (maxX - minX):0}\">");
        svg.Append(CultureInfo.InvariantCulture, $"<title id=\"t\">{Esc(title)}</title><desc id=\"d\">{Esc(description)}</desc>");
        svg.Append("<defs><marker id=\"tip\" viewBox=\"0 0 10 10\" refX=\"9\" refY=\"5\" markerWidth=\"6\" markerHeight=\"6\" orient=\"auto\"><path d=\"M0 0L10 5L0 10z\" fill=\"#009E73\"/></marker></defs>");
        svg.Append(CultureInfo.InvariantCulture, $"<rect x=\"{minX:0.#}\" y=\"{-maxZ:0.#}\" width=\"{maxX - minX:0.#}\" height=\"{maxZ - minZ:0.#}\" fill=\"#ffffff\"/>");
        Floor(svg, map);
        Things(svg, map, marks, (minX, minZ, maxX, maxZ), radius, stroke);
        Path(svg, walk, map.Map, stroke);
        foreach (var stop in stops.Where(stop => stop.Step.Map == map.Map))
        {
            svg.Append(CultureInfo.InvariantCulture, $"<g><title>{Esc($"Stop {stop.Number}: {stop.Step.Event} {stop.Step.Text}".Trim())}</title>");
            svg.Append(Shape(stop.Step.Event, stop.Step.X, -stop.Step.Z, radius, stroke));
            svg.Append(CultureInfo.InvariantCulture,
                $"<text x=\"{stop.Step.X:0.#}\" y=\"{-stop.Step.Z + (radius * 0.35f):0.#}\" font-size=\"{radius * 1.1f:0.#}\" text-anchor=\"middle\" font-family=\"sans-serif\" font-weight=\"bold\" fill=\"#000\">{stop.Number}</text></g>");
        }
        return svg.Append("</svg>").ToString();
    }

    /// <summary>The shade of a floor at <paramref name="y"/> between <paramref name="low"/> and <paramref name="high"/>.</summary>
    public static string Shade(int y, int low, int high) =>
        Shades[high <= low ? 0 : Math.Clamp((y - low) * Shades.Count / (high - low + 1), 0, Shades.Count - 1)];

    private static void Floor(StringBuilder svg, TraceMap map)
    {
        foreach (var rect in map.Rects ?? [])
        {
            svg.Append(CultureInfo.InvariantCulture,
                $"<rect x=\"{rect[0]:0.#}\" y=\"{-rect[3]:0.#}\" width=\"{rect[2] - rect[0]:0.#}\" height=\"{rect[3] - rect[1]:0.#}\" fill=\"{Shades[2]}\"/>");
        }
        var floor = map.Floor ?? [];
        if (floor.Count == 0)
        {
            return;
        }
        var (low, high, size) = (floor.Min(square => square.Y), floor.Max(square => square.Y), map.Square);
        // Squares come lowest floor first; a run of them up a column is one rectangle of the path, and a colour's runs one path.
        foreach (var band in floor.GroupBy(square => (int)Math.Floor(square.Y / 40.0)))
        {
            foreach (var shade in band.GroupBy(square => Shade(square.Y, low, high)))
            {
                var d = new StringBuilder();
                foreach (var column in shade.GroupBy(square => square.I))
                {
                    var js = column.Select(square => square.J).Order().ToList();
                    for (var from = 0; from < js.Count;)
                    {
                        var to = from;
                        while (to + 1 < js.Count && js[to + 1] == js[to] + 1)
                        {
                            to++;
                        }
                        d.Append(CultureInfo.InvariantCulture, $"M{column.Key * size} {-(js[to] + 1) * size}h{size}v{(to - from + 1) * size}h{-size}z");
                        from = to + 1;
                    }
                }
                svg.Append(CultureInfo.InvariantCulture, $"<path d=\"{d}\" fill=\"{shade.Key}\"/>");
            }
        }
    }

    private static void Things(StringBuilder svg, TraceMap map, IReadOnlyList<Mark> data, (float MinX, float MinZ, float MaxX, float MaxZ) box, float radius, float stroke)
    {
        var marks = data.Where(mark => mark.X >= box.MinX && mark.X <= box.MaxX && mark.Z >= box.MinZ && mark.Z <= box.MaxZ).ToList();
        var small = radius * 0.45f;
        foreach (var mark in marks)
        {
            var (x, y) = (mark.X, -mark.Z);
            if (mark is { Layer: "mechanism", ToX: { } toX, ToZ: { } toZ })
            {
                svg.Append(CultureInfo.InvariantCulture, $"<line x1=\"{x:0.#}\" y1=\"{y:0.#}\" x2=\"{toX:0.#}\" y2=\"{-toZ:0.#}\" stroke=\"#009E73\" stroke-width=\"{stroke * 1.5f:0.#}\" stroke-dasharray=\"{stroke * 4:0.#} {stroke * 3:0.#}\" marker-end=\"url(#tip)\"/>");
            }
            var title = Esc($"{mark.Layer} {mark.Kind} {mark.Name}".Trim());
            svg.Append(CultureInfo.InvariantCulture, $"<g><title>{title}</title>{Glyph(mark, x, y, small, stroke)}</g>");
        }
        foreach (var thing in map.Things ?? [])
        {
            svg.Append(CultureInfo.InvariantCulture, $"<g><title>{Esc($"{thing.Kind} {thing.Name ?? thing.Id}")}</title>{Glyph(new("thing", thing.Kind, thing.Name ?? thing.Id, thing.X, thing.Z), thing.X, -thing.Z, small * 1.4f, stroke)}</g>");
        }
        var labelled = (map.Things ?? []).Select(thing => (thing.Name ?? thing.Id, thing.X, thing.Z))
            .Concat(marks.Where(mark => mark.Layer is "mechanism" or "way" && mark.Name is not null).Select(mark => (mark.Name!, mark.X, mark.Z)))
            .Take(MaxLabels);
        foreach (var (name, x, z) in labelled)
        {
            svg.Append(CultureInfo.InvariantCulture,
                $"<text x=\"{x + (small * 1.8f):0.#}\" y=\"{-z + (small * 0.5f):0.#}\" font-size=\"{radius * 0.8f:0.#}\" font-family=\"sans-serif\" fill=\"#222\" stroke=\"#fff\" stroke-width=\"{stroke * 1.5f:0.#}\" paint-order=\"stroke\">{Esc(name)}</text>");
        }
    }

    // A mark's glyph: the shape says the layer, the stroke is dark so it reads on any shade.
    private static string Glyph(Mark mark, float x, float y, float r, float stroke) => mark.Layer switch
    {
        "thing" when mark.Kind is "person" => Circle(x, y, r, "#fff", stroke),
        "thing" when mark.Kind is "crossing" => Poly(x, y, r, [(0, -1), (1, 0), (0, 1), (-1, 0)], "#fff", stroke),
        "thing" => $"<rect x=\"{F(x - r)}\" y=\"{F(y - r)}\" width=\"{F(2 * r)}\" height=\"{F(2 * r)}\" fill=\"#fff\" stroke=\"#222\" stroke-width=\"{F(stroke)}\"/>",
        "way" => Poly(x, y, r, [(-1, -1), (1, 0), (-1, 1)], "#fff", stroke),
        "mechanism" => Poly(x, y, r, [(-1, -0.5f), (0, -1), (1, -0.5f), (1, 0.5f), (0, 1), (-1, 0.5f)], "#009E73", stroke),
        "marker" => $"<path d=\"M{F(x - r)} {F(y)}h{F(2 * r)}M{F(x)} {F(y - r)}v{F(2 * r)}\" stroke=\"#444\" stroke-width=\"{F(stroke * 1.5f)}\" fill=\"none\"/>",
        "arrival" => $"<circle cx=\"{F(x)}\" cy=\"{F(y)}\" r=\"{F(r * 0.7f)}\" fill=\"none\" stroke=\"#444\" stroke-width=\"{F(stroke)}\"/>",
        _ => $"<circle cx=\"{F(x)}\" cy=\"{F(y)}\" r=\"{F(r * 0.35f)}\" fill=\"#555\"/>",
    };

    private static void Path(StringBuilder svg, IReadOnlyList<TraceStep> walk, int map, float stroke)
    {
        var line = new List<TraceStep>();
        foreach (var step in walk.Append(null!))
        {
            if (step is not null && step.Map == map)
            {
                line.Add(step);
                continue;
            }
            if (line.Count > 1)
            {
                var points = string.Join(' ', line.Select(s => $"{F(s.X)},{F(-s.Z)}"));
                svg.Append(CultureInfo.InvariantCulture, $"<polyline points=\"{points}\" fill=\"none\" stroke=\"#fff\" stroke-width=\"{stroke * 4:0.#}\" stroke-linejoin=\"round\"/>");
                svg.Append(CultureInfo.InvariantCulture, $"<polyline points=\"{points}\" fill=\"none\" stroke=\"{PathColour}\" stroke-width=\"{stroke * 2:0.#}\" stroke-linejoin=\"round\"/>");
            }
            line.Clear();
        }
    }

    /// <summary>The drawing of a stop's <paramref name="eventName"/> at (<paramref name="x"/>, <paramref name="y"/>).</summary>
    private static string Shape(string eventName, float x, float y, float r, float stroke)
    {
        var (fill, shape, _) = Styles.GetValueOrDefault(eventName, Styles["act"]);
        return shape switch
        {
            "square" => $"<rect x=\"{F(x - r)}\" y=\"{F(y - r)}\" width=\"{F(2 * r)}\" height=\"{F(2 * r)}\" fill=\"{fill}\" stroke=\"#000\" stroke-width=\"{F(stroke)}\"/>",
            "diamond" => Poly(x, y, r * 1.3f, [(0, -1), (1, 0), (0, 1), (-1, 0)], fill, stroke),
            "triangle" => Poly(x, y, r * 1.3f, [(0, -1), (1, 0.8f), (-1, 0.8f)], fill, stroke),
            _ => Circle(x, y, r, fill, stroke),
        };
    }

    private static string Circle(float x, float y, float r, string fill, float stroke) =>
        $"<circle cx=\"{F(x)}\" cy=\"{F(y)}\" r=\"{F(r)}\" fill=\"{fill}\" stroke=\"#000\" stroke-width=\"{F(stroke)}\"/>";

    private static string Poly(float x, float y, float r, (float X, float Y)[] corners, string fill, float stroke) =>
        $"<polygon points=\"{string.Join(' ', corners.Select(c => $"{F(x + (c.X * r))},{F(y + (c.Y * r))}"))}\" fill=\"{fill}\" stroke=\"#000\" stroke-width=\"{F(stroke)}\"/>";

    // The extent of what is drawn: the floor, the ground, the path and the trace's things; the data's marks only where they
    // fall inside it; a square 1,000 units across where there is nothing.
    private static (float MinX, float MinZ, float MaxX, float MaxZ) Bounds(TraceMap map, IReadOnlyList<TraceStep> here, IReadOnlyList<Mark> marks)
    {
        var points = new List<(float X, float Z)>();
        var size = map.Square;
        points.AddRange((map.Floor ?? []).SelectMany(s => new[] { (s.I * (float)size, s.J * (float)size), ((s.I + 1) * (float)size, (s.J + 1) * (float)size) }));
        points.AddRange((map.Rects ?? []).SelectMany(r => new[] { (r[0], r[1]), (r[2], r[3]) }));
        points.AddRange(here.Select(step => (step.X, step.Z)));
        points.AddRange((map.Things ?? []).Select(thing => (thing.X, thing.Z)));
        if (points.Count == 0)
        {
            points.AddRange(marks.Select(mark => (mark.X, mark.Z)));
        }
        if (points.Count == 0)
        {
            return (-500, -500, 500, 500);
        }
        var (minX, maxX, minZ, maxZ) = (points.Min(p => p.X), points.Max(p => p.X), points.Min(p => p.Z), points.Max(p => p.Z));
        var pad = Math.Max(Math.Max(maxX - minX, maxZ - minZ) * 0.04f, 100);
        return (minX - pad, minZ - pad, Math.Max(maxX + pad, minX - pad + 1), Math.Max(maxZ + pad, minZ - pad + 1));
    }

    private static string F(float value) => value.ToString("0.#", CultureInfo.InvariantCulture);

    private static string Esc(string text) => WebUtility.HtmlEncode(text);
}
