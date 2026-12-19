using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using Metaphor.Core.Navigation;
using static Metaphor.FieldGeometry.GeometryJson;

namespace Metaphor.FieldGeometry;

/// <summary>A ledge as the guidance report reads it back: its world-model area (null for none), band, least drop and
/// points.</summary>
public sealed record LedgeMark(int? Area, DropBand Band, float? Drop, IReadOnlyList<Vector3> Points);

/// <summary>The <c>--edges</c> stage (#2197): for every released field, its ledges, stairs, ramps and water from its
/// <c>.NAV</c> file (<see cref="FieldEdges"/>), written to <c>data/fields/edges/&lt;field&gt;.json</c>. Reads the
/// archive and the released list; writes numbers, ids and positions only. On game build 548ddc95… (Steam build
/// 18330018).</summary>
public static class FieldEdgesRun
{
    /// <summary>Where the files go, from the repository root.</summary>
    public const string Folder = "data/fields/edges";

    /// <summary>The files' format.</summary>
    public const int Format = 1;

    /// <summary>The usage line.</summary>
    public const string Usage = "usage: field-geometry --edges <cpk> [--out-dir <folder>], from the repository root";

    private const string Source = "tools/Metaphor.FieldGeometry --edges, docs/findings/field-edges-and-heights-static.md";

    /// <summary>Field <c>f_&lt;a&gt;_&lt;b&gt;</c>'s file from its <c>.NAV</c> bytes (null when the archive has none):
    /// the format, build and source, the field, the cells' sizes, then its ledges, slopes and water.</summary>
    public static string Field(string field, byte[]? nav)
    {
        ArgumentNullException.ThrowIfNull(field);
        var file = nav is null ? null : NavMeshFile.Parse(nav);
        var source = nav is null ? null : NavSourceMesh.Parse(nav);
        FieldEdgesData? edges = null;
        if (file is not null && source is not null)
        {
            var graph = new WalkGraph(file);
            edges = FieldEdges.Find(graph, source, AreaGraph.Build(graph).AreaOf);
        }
        return Write(field, file, edges);
    }

    /// <summary>The file's JSON; empty lists when <paramref name="edges"/> is null.</summary>
    public static string Write(string field, NavMeshFile? file, FieldEdgesData? edges)
    {
        var text = new StringBuilder();
        text.Append("{\n  \"format\": ").Append(Int(Format)).Append(",\n  \"build\": ").Append(Str(Build))
            .Append(",\n  \"source\": ").Append(Str(Source)).Append(",\n  \"field\": ").Append(Str(field))
            .Append(",\n  \"nav\": ").Append(file is null ? "null" :
                $"{{\"cellSize\": {Num(file.CellSize)}, \"climb\": {Num(file.WalkableClimb)}, " +
                $"\"radius\": {Num(file.WalkableRadius)}, \"height\": {Num(file.WalkableHeight)}}}")
            .Append(",\n");
        Items(text, "ledges", edges?.Ledges ?? [], l =>
            $"{{\"area\": {Area(l.Area)}, \"band\": {Str(Band(l.Band))}, \"drop\": {Opt(l.Drop)}, " +
            $"\"maxDrop\": {Opt(l.MaxDrop)}, \"cells\": {Int(l.Cells)}, \"from\": {Vec(l.From)}, \"to\": {Vec(l.To)}, " +
            $"\"out\": {Way(l.Out)}, \"points\": [{string.Join(", ", l.Points.Select(Vec))}]}}");
        text.Append(",\n");
        Items(text, "slopes", edges?.Slopes ?? [], s =>
            $"{{\"kind\": {Str(s.Kind)}, \"area\": {Area(s.Area)}, \"cells\": {Int(s.Cells)}, \"rise\": {Num(s.Rise)}, " +
            $"\"bottom\": {Vec(s.Bottom)}, \"top\": {Vec(s.Top)}, \"up\": {Way(s.Up)}}}");
        text.Append(",\n");
        Items(text, "water", edges?.Water ?? [], w =>
            $"{{\"area\": {Area(w.Area)}, \"cells\": {Int(w.Cells)}, \"min\": {Vec(w.Min)}, \"max\": {Vec(w.Max)}}}");
        text.Append("\n}\n");
        return text.ToString();
    }

    /// <summary>Writes every released field's file and removes files of fields no longer released; 0 done, 1 the
    /// released list is missing.</summary>
    public static int Run(Func<string, byte[]?> read, string root, string outDir, TextWriter output, TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(read);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);
        if (!File.Exists(Path.Combine(root, WorldCheckRun.ReleasedList)))
        {
            error.WriteLine($"no {WorldCheckRun.ReleasedList} under {root}");
            return 1;
        }
        var fields = WorldCheckRun.Released(root);
        var target = Path.Combine(root, outDir);
        Directory.CreateDirectory(target);
        foreach (var stale in Directory.EnumerateFiles(target, "f_*.json")
            .Where(f => !fields.Contains(Path.GetFileNameWithoutExtension(f), StringComparer.Ordinal)))
        {
            File.Delete(stale);
        }
        foreach (var field in fields)
        {
            if (FieldNumbers(field) is not { } numbers)
            {
                error.WriteLine($"{field}: not a field name");
                return 1;
            }
            var json = Field(field, read(FieldGeometryBuilder.NavPath(numbers.A, numbers.B)));
            File.WriteAllText(Path.Combine(target, field + ".json"), json, new UTF8Encoding(false));
            output.WriteLine($"{field}: {Summary(json)}");
        }
        output.WriteLine($"{fields.Count} fields, to {outDir}");
        return 0;
    }

    /// <summary>A file's counts: ledges by band, stairs, ramps and water areas.</summary>
    public static string Summary(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var bands = root.GetProperty("ledges").EnumerateArray().Select(l => l.GetProperty("band").GetString()).ToList();
        var kinds = root.GetProperty("slopes").EnumerateArray().Select(s => s.GetProperty("kind").GetString()).ToList();
        return string.Create(CultureInfo.InvariantCulture,
            $"{bands.Count} ledges ({string.Join(", ", Enum.GetValues<DropBand>().Select(b => $"{bands.Count(x => x == Band(b))} {Band(b)}"))}), ") +
            string.Create(CultureInfo.InvariantCulture,
            $"{kinds.Count(k => k == "stairs")} stairs, {kinds.Count(k => k == "ramp")} ramps, {root.GetProperty("water").GetArrayLength()} water");
    }

    /// <summary>The ledges in a file's JSON.</summary>
    public static IReadOnlyList<LedgeMark> Ledges(string json)
    {
        using var document = JsonDocument.Parse(json);
        return [.. document.RootElement.GetProperty("ledges").EnumerateArray().Select(l => new LedgeMark(
            l.GetProperty("area").ValueKind == JsonValueKind.Number ? l.GetProperty("area").GetInt32() : null,
            Enum.GetValues<DropBand>().First(b => l.GetProperty("band").ValueEquals(Band(b))),
            l.GetProperty("drop").ValueKind == JsonValueKind.Number ? l.GetProperty("drop").GetSingle() : null,
            [.. l.GetProperty("points").EnumerateArray().Select(p => new Vector3(p[0].GetSingle(), p[1].GetSingle(), p[2].GetSingle()))]))];
    }

    /// <summary>A band's name in the files.</summary>
    public static string Band(DropBand band) => band.ToString().ToLowerInvariant();

    private static void Items<T>(StringBuilder text, string name, IReadOnlyList<T> items, Func<T, string> item)
    {
        text.Append("  ").Append(Str(name)).Append(": [");
        for (var i = 0; i < items.Count; i++)
        {
            text.Append(i == 0 ? "\n    " : ",\n    ").Append(item(items[i]));
        }
        text.Append(items.Count == 0 ? "]" : "\n  ]");
    }

    private static string Area(int area) => area >= 0 ? Int(area) : "null";

    // A unit ground vector to two places.
    private static string Way(Vector2 v) => string.Create(CultureInfo.InvariantCulture,
        $"[{(Math.Round(v.X, 2) is var x && x == 0 ? 0 : x):0.00}, {(Math.Round(v.Y, 2) is var z && z == 0 ? 0 : z):0.00}]");

    private static (int A, int B)? FieldNumbers(string name) =>
        name.Length == 10 && name.StartsWith("f_", StringComparison.Ordinal) && name[6] == '_' &&
        int.TryParse(name.AsSpan(2, 4), NumberStyles.None, CultureInfo.InvariantCulture, out var a) &&
        int.TryParse(name.AsSpan(7, 3), NumberStyles.None, CultureInfo.InvariantCulture, out var b)
            ? (a, b)
            : null;
}
