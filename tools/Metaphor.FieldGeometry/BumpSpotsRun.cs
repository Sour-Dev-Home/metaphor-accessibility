using System.Text;
using System.Text.Json;
using Metaphor.Core.Navigation;

namespace Metaphor.FieldGeometry;

/// <summary>The <c>--bump-spots</c> stage (#2198): turns a player's blocked-bump log (<c>bump-obstacles.json</c> in the
/// mod's config folder, <see cref="BumpLogFile"/>) into one file per field, <c>data/fields/bump-spots/&lt;field&gt;.json</c>,
/// of the spots the log confirms (<see cref="BumpSpots"/>), for the maintainer to review before committing so they can be
/// shared. Writes a spot's position and how many bumps made it, nothing else: no times, facings or other player data.
/// Never committed by this tool; the log itself stays local. On game build 548ddc95… (Steam build 18330018).</summary>
public static class BumpSpotsRun
{
    /// <summary>Where the files go, from the repository root.</summary>
    public const string Folder = "data/fields/bump-spots";

    /// <summary>The files' format.</summary>
    public const int Format = 1;

    /// <summary>The usage line.</summary>
    public const string Usage = "usage: field-geometry --bump-spots <bump-obstacles.json> [--out-dir <folder>], from the repository root";

    /// <summary>Writes a file for each field of the log at <paramref name="logPath"/> that has a confirmed spot, under
    /// <paramref name="outDir"/> (relative to <paramref name="root"/>), and says what it wrote. 0 on success, 1 when the
    /// log can't be read as a bump log.</summary>
    public static int Run(string logPath, string root, string outDir, TextWriter output, TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(logPath);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);
        string text;
        try
        {
            text = File.ReadAllText(logPath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            error.WriteLine($"can't read the bump log: {exception.GetType().Name}");
            return 1;
        }
        if (BumpLogFile.Parse(text) is not { } fields)
        {
            error.WriteLine("the file isn't a bump log");
            return 1;
        }
        var target = Path.GetFullPath(Path.Combine(root, outDir));
        var inside = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!target.StartsWith(inside, StringComparison.OrdinalIgnoreCase))
        {
            error.WriteLine("--out-dir must be a folder inside the repository");
            return 1;
        }
        var written = 0;
        var total = 0;
        foreach (var (field, bumps) in fields.OrderBy(f => f.Key, StringComparer.Ordinal))
        {
            var spots = BumpSpots.Merge(bumps).Where(spot => spot.Confirmed).ToList();
            if (spots.Count == 0 || !IsFieldName(field))
            {
                continue;
            }
            Directory.CreateDirectory(target);
            File.WriteAllText(Path.Combine(target, field + ".json"), Write(field, spots), new UTF8Encoding(false));
            output.WriteLine($"{field}: {spots.Count} spots");
            (written, total) = (written + 1, total + spots.Count);
        }
        output.WriteLine($"{written} fields, {total} spots, to {outDir}");
        return 0;
    }

    /// <summary>The file's text: the field, its game build and each spot's position and bump count.</summary>
    public static string Write(string field, IReadOnlyList<BumpSpot> spots)
    {
        ArgumentNullException.ThrowIfNull(spots);
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject();
            writer.WriteNumber("format", Format);
            writer.WriteString("field", field);
            writer.WriteString("build", "Steam build 18330018");
            writer.WriteString("source", "tools/Metaphor.FieldGeometry --bump-spots, blocked bumps (#2198)");
            writer.WriteStartArray("spots");
            foreach (var spot in spots.OrderBy(s => s.Centre.X).ThenBy(s => s.Centre.Z))
            {
                writer.WriteStartObject();
                writer.WriteNumber("x", Round(spot.Centre.X));
                writer.WriteNumber("y", Round(spot.Centre.Y));
                writer.WriteNumber("z", Round(spot.Centre.Z));
                writer.WriteNumber("bumps", spot.Bumps.Count);
                writer.WriteEndObject();
            }
            writer.WriteEndArray();
            writer.WriteEndObject();
        }
        return Encoding.UTF8.GetString(stream.ToArray()) + "\n";
    }

    // A file name is written from the log's field names, so one that isn't a field's is never a path.
    private static bool IsFieldName(string name) => name.Length == 10 && name.StartsWith("f_", StringComparison.Ordinal) &&
        name[6] == '_' && name.Where((c, i) => i is not (0 or 1 or 6)).All(char.IsAsciiDigit);

    private static double Round(float value) => Math.Round(value, 1, MidpointRounding.AwayFromZero);
}
