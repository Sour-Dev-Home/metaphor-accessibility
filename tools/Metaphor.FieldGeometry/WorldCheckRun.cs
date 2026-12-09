using System.Globalization;

namespace Metaphor.FieldGeometry;

/// <summary>The on-demand <c>--check-world</c> run (#1869 item 3): <see cref="WorldCheck"/> over the world model's
/// files under the repository root, every field or only the released ones, then the object counts by kind. Reads only
/// the repository, never the archive.</summary>
public static class WorldCheckRun
{
    /// <summary>The released fields' list, from the repository root.</summary>
    public const string ReleasedList = "data/fields/released-fields.txt";

    /// <summary>The usage line.</summary>
    public const string Usage = "usage: field-geometry --check-world [--released], from the repository root";

    /// <summary>Prints each disagreement, then the counts; 0 done, 1 no index, 2 a usage error.</summary>
    public static int Run(IReadOnlyList<string> args, string root, TextWriter output, TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);
        if (args is not ([] or ["--released"]))
        {
            error.WriteLine(Usage);
            return 2;
        }
        var folder = Path.Combine(root, WorldModel.Folder);
        var indexPath = Path.Combine(folder, WorldModel.IndexName);
        if (!File.Exists(indexPath))
        {
            error.WriteLine($"no {WorldModel.Folder}/{WorldModel.IndexName} under {root}");
            return 1;
        }
        var fields = args is ["--released"] ? Released(root) : null;
        string? Read(string name) => File.Exists(Path.Combine(folder, WorldModel.FileName(name)))
            ? File.ReadAllText(Path.Combine(folder, WorldModel.FileName(name)))
            : null;
        var found = WorldCheck.Run(File.ReadAllText(indexPath), Read, fields);
        foreach (var line in found)
        {
            output.WriteLine(line);
        }
        var files = fields?.Select(Read).OfType<string>() ?? Directory.EnumerateFiles(folder, "f_*.json")
            .Order(StringComparer.Ordinal).Select(File.ReadAllText);
        foreach (var (kind, source, count) in WorldCheck.Counts(files))
        {
            output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"count {kind} {source}: {count}"));
        }
        foreach (var check in found.GroupBy(d => d.Check).OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"total {check.Key}: {check.Count()}"));
        }
        return 0;
    }

    /// <summary>The fields <see cref="ReleasedList"/> names, one a line, skipping blanks and <c>#</c> comments.</summary>
    public static IReadOnlyList<string> Released(string root) =>
        [.. File.ReadAllLines(Path.Combine(root, ReleasedList)).Select(l => l.Trim())
            .Where(l => l.Length > 0 && !l.StartsWith('#'))];
}
