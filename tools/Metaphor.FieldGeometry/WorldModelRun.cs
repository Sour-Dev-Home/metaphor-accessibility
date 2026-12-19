using System.Globalization;
using System.Text;

namespace Metaphor.FieldGeometry;

/// <summary>The <c>--all</c> run (#1869): <see cref="WorldModel.Generate"/> into a folder, then the count by status.
/// </summary>
public static class WorldModelRun
{
    /// <summary>Writes the world model into <paramref name="folder"/>, removing any field file there that this pass
    /// didn't write (a field now failed); 0 done, 1 the map table couldn't be read, which leaves the folder as it was.
    /// </summary>
    public static int Run(ArchiveCache archive, string folder, TextWriter output, TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);
        Directory.CreateDirectory(folder);
        var written = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var entries = WorldModel.Generate(archive, (name, json) =>
        {
            File.WriteAllText(Path.Combine(folder, name), json, new UTF8Encoding(false));
            written.Add(name);
        }, error.WriteLine);
        if (entries is null)
        {
            error.WriteLine("could not read the map table");
            return 1;
        }
        foreach (var stale in Directory.EnumerateFiles(folder, "f_*.json")
            .Where(f => !written.Contains(Path.GetFileName(f))).ToList())
        {
            File.Delete(stale);
        }
        var counts = entries.GroupBy(e => e.Status).OrderBy(g => g.Key)
            .Select(g => string.Create(CultureInfo.InvariantCulture, $"{g.Count()} {g.Key.ToString().ToLowerInvariant()}"));
        output.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"wrote {written.Count - 1} of {entries.Select(e => e.Field).OfType<string>().Distinct().Count()} fields " +
            $"and the index of {entries.Count} maps: {string.Join(", ", counts)}"));
        // The guidance report reads the files just written, so it is regenerated in the same pass. Only when the
        // folder is the repository's own: elsewhere there is no report to keep current.
        if (Path.GetFullPath(folder).Replace('\\', '/').EndsWith(WorldModel.Folder, StringComparison.OrdinalIgnoreCase))
        {
            var root = Path.GetFullPath(Path.Combine(folder, "..", "..", ".."));
            var report = GuidanceReport.Build(GuidanceReportRun.Inputs(root));
            File.WriteAllText(Path.Combine(root, GuidanceReportRun.ReportPath), GuidanceReportRun.Write(report), new UTF8Encoding(false));
            output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"wrote {GuidanceReportRun.ReportPath}: {report.Count} lines"));
        }
        return 0;
    }
}
