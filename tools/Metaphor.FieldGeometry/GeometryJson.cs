using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;

namespace Metaphor.FieldGeometry;

/// <summary>Writes field geometry as JSON, one record per line so diffs stay readable. Positions are world units
/// rounded to 0.1; only our derived numbers, ids and names go in, never the game's bytes.</summary>
public static class GeometryJson
{
    /// <summary>The game build the data was read from.</summary>
    public const string Build = "548ddc955c176867f062c44f94c03dd9ac33caefb278a5ac388e792aedf09504";

    /// <summary>The source line of a file written for chosen fields.</summary>
    public const string DefaultSource = "tools/Metaphor.FieldGeometry, docs/findings/field-geometry-chapter1-static.md";

    /// <summary>The JSON for <paramref name="fields"/>, led by <paramref name="format"/> when given (the world model's
    /// files, #1869) and <paramref name="source"/>.</summary>
    public static string Write(IEnumerable<FieldGeometryData> fields, int? format = null, string source = DefaultSource)
    {
        ArgumentNullException.ThrowIfNull(fields);
        ArgumentNullException.ThrowIfNull(source);
        var text = new StringBuilder("{\n");
        if (format is { } version)
        {
            text.Append("  \"format\": ").Append(Int(version)).Append(",\n");
        }
        text.Append("  \"build\": ").Append(Str(Build)).Append(",\n");
        text.Append("  \"source\": ").Append(Str(source)).Append(",\n");
        text.Append("  \"fields\": [\n");
        var first = true;
        foreach (var field in fields)
        {
            text.Append(first ? "" : ",\n");
            first = false;
            WriteField(text, field);
        }
        text.Append("\n  ]\n}\n");
        return text.ToString();
    }

    // Only on a gap that has one, so every other line is as it was.
    private static string Hole(FloorHole? hole) =>
        hole is { } h ? $", \"hole\": {{\"from\": {Vec(h.From)}, \"to\": {Vec(h.To)}}}" : "";

    private static void WriteField(StringBuilder text, FieldGeometryData f)
    {
        text.Append("    {\n");
        text.Append("      \"field\": ").Append(Str(f.Field)).Append(",\n");
        text.Append("      \"maps\": [").Append(string.Join(", ", f.Maps.Select(Int))).Append("],\n");
        text.Append("      \"nav\": {\"tiles\": ").Append(Int(f.Tiles)).Append(", \"cells\": ").Append(Int(f.Cells))
            .Append(", \"cellSize\": ").Append(Num(f.CellSize)).Append(", \"climb\": ").Append(Num(f.Climb))
            .Append(", \"radius\": ").Append(Num(f.Radius)).Append(", \"slope\": ").Append(Opt(f.Slope))
            .Append(", \"sourceTriangles\": ").Append(Int(f.SourceTriangles)).Append(", \"sourceTail\": ")
            .Append(f.SourceTail is { } tail ? $"[{Int(tail.A)}, {Int(tail.B)}]" : "null")
            .Append(", \"smallAreas\": ").Append(Int(f.SmallAreas)).Append(", \"smallCells\": ")
            .Append(Int(f.SmallCells)).Append("},\n");
        List(text, "areas", f.Areas, a => $"{{\"id\": {Int(a.Id)}, \"cells\": {Int(a.Cells)}, \"min\": {Vec(a.Min)}, \"max\": {Vec(a.Max)}}}");
        List(text, "gaps", f.Gaps, g => $"{{\"from\": {Int(g.From)}, \"to\": {Int(g.To)}, \"start\": {Vec(g.Start)}, " +
            $"\"end\": {Vec(g.End)}, \"across\": {Num(g.Across)}, \"rise\": {Num(g.Rise)}, \"surface\": {Bool(g.Surface)}, \"wall\": {Bool(g.Wall)}, \"crossable\": {Bool(g.Crossable)}{Hole(g.Hole)}}}");
        // Only on a field that has some, so every other field's file is as it was.
        if (f.Crossings is { Count: > 0 } crossings)
        {
            List(text, "crossings", crossings, c => $"{{\"id\": {Int(c.Id)}, \"name\": {Str(c.Name)}, \"at\": {Vec(c.At)}, " +
                $"\"size\": {Vec(c.Size)}, \"turn\": {Num(c.Turn)}, \"land\": {Vec(c.Land)}, \"kind\": {Int(c.Kind)}, " +
                $"\"flag\": {Flag(c.Flag)}, \"area\": {Opt(c.Area)}, \"landArea\": {Opt(c.LandArea)}}}");
        }
        // Only on a field with ladder rows (#2345), as crossings.
        if (f.Ladders is { Count: > 0 } ladders)
        {
            List(text, "ladders", ladders, l => $"{{\"id\": {Int(l.Id)}, \"at\": {Vec(l.At)}, " +
                $"\"bottom\": {(l.Bottom is { } bottom ? Vec(bottom) : "null")}, \"top\": {(l.Top is { } top ? Vec(top) : "null")}, " +
                $"\"area\": {Opt(l.Area)}, \"topArea\": {Opt(l.TopArea)}, \"flag\": {Flag(l.Flag)}, \"until\": {Flag(l.Until)}, \"on\": {Bool(l.On)}}}");
        }
        // Only on a field with icon points (#1869, the guidance report).
        if (f.Markers is { Count: > 0 } markers)
        {
            List(text, "markers", markers, m => $"{{\"kind\": {Int(m.Kind)}, \"index\": {Int(m.Index)}, " +
                $"\"variant\": {Int(m.Variant)}, \"x\": {Num(m.X)}, \"z\": {Num(m.Z)}, \"ground\": {Bool(m.Ground)}, " +
                $"\"areas\": [{string.Join(", ", m.Areas.Select(Int))}], \"levels\": {Int(m.Levels)}" +
                (m.Floor is { } floor ? $", \"floor\": {Num(floor)}, \"floorTop\": {Opt(m.FloorTop)}, \"lowest\": {Bool(m.Lowest)}}}" : "}"));
        }
        List(text, "volumes", f.Volumes, v => $"{{\"name\": {Str(v.Name)}, \"function\": {OptStr(v.Function)}, " +
            $"\"kind\": {Opt(v.Kind)}, \"requires\": {Flag(v.Requires)}, \"done\": {Flag(v.Done)}, \"at\": {Vec(v.At)}, " +
            $"\"size\": {Vec(v.Size)}, \"turn\": {Num(v.Turn)}, \"area\": {Opt(v.Area)}, \"to\": {Dest(v.To)}" +
            (v.Moves is { } moves ? $", \"moves\": {Int(moves)}}}" : "}"));
        List(text, "arrivals", f.Arrivals, p => $"{{\"index\": {Int(p.Index)}, \"at\": {Vec(p.At)}, \"area\": {Opt(p.Area)}}}");
        List(text, "doors", f.Doors, d => $"{{\"id\": {Int(d.Id)}, \"name\": {Str(d.Name)}, \"label\": {OptStr(d.Label)}, " +
            $"\"at\": {(d.At is { } at ? Vec(at) : "null")}, \"to\": {Dest(d.To)}}}", last: f.Objects is null);
        if (f.Objects is { } objects)
        {
            List(text, "objects", objects, o => $"{{\"kind\": {Str(o.Kind)}, \"source\": {Str(o.Source)}, " +
                $"\"id\": {Opt(o.Id)}, \"name\": {Str(o.Name)}, \"at\": {Vec(o.At)}, \"area\": {Opt(o.Area)}, " +
                $"\"raw\": {OptStr(o.Raw)}, \"script\": {OptStr(o.Script)}, \"messages\": {OptStr(o.Messages)}, " +
                $"\"function\": {OptStr(o.Function)}}}",
                last: true);
        }
        text.Append("    }");
    }

    internal static void List<T>(StringBuilder text, string name, IReadOnlyList<T> items, Func<T, string> item,
        bool last = false)
    {
        text.Append("      ").Append(Str(name)).Append(": [");
        for (var i = 0; i < items.Count; i++)
        {
            text.Append(i == 0 ? "\n" : ",\n").Append("        ").Append(item(items[i]));
        }
        text.Append(items.Count == 0 ? "]" : "\n      ]").Append(last ? "\n" : ",\n");
    }

    internal static string Dest(Destination? to) => to is not { } d ? "null"
        : $"{{\"map\": {Int(d.Map)}, \"position\": {Int(d.Position)}, \"field\": {OptStr(d.Field)}, " +
          $"\"at\": {(d.At is { } at ? Vec(at) : "null")}}}";

    internal static string Vec(Vector3 v) => $"[{Num(v.X)}, {Num(v.Y)}, {Num(v.Z)}]";

    // Rounded to 0.1, with -0.0 written as 0.0.
    internal static string Num(float value) => float.IsFinite(value)
        ? (Math.Round(value, 1) is var r && r == 0 ? 0 : r).ToString("0.0", CultureInfo.InvariantCulture)
        : "null";

    internal static string Opt(float? value) => value is { } v ? Num(v) : "null";

    internal static string Opt(int? value) => value is { } v ? Int(v) : "null";

    internal static string Flag(int? value) => value is { } v ? Str($"0x{v:x}") : "null";

    internal static string Bool(bool? value) => value is { } v ? (v ? "true" : "false") : "null";

    internal static string Int(int value) => value.ToString(CultureInfo.InvariantCulture);

    internal static string Str(string value) => "\"" + JsonEncodedText.Encode(value).ToString() + "\"";

    internal static string OptStr(string? value) => value is null ? "null" : Str(value);
}
