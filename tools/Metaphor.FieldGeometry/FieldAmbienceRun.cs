using System.Text;

namespace Metaphor.FieldGeometry;

/// <summary>Writes, or with <c>--check</c> compares, the released fields' fixed sound sources (#2196) at
/// <see cref="DataPath"/>.</summary>
public static class FieldAmbienceRun
{
    /// <summary>Where the file goes, from the repository root.</summary>
    public const string DataPath = "data/fields/ambient/ambient.json";

    /// <summary>Usage text.</summary>
    public const string Usage = "usage: field-geometry --ambient <cpk> [--check]";

    private const string Regenerate = "dotnet run --project tools/Metaphor.FieldGeometry -c Release -- --ambient base.cpk";

    /// <summary>Runs from <paramref name="root"/> with archive reads through <paramref name="read"/>; 0 written or
    /// current, 1 stale or the released list is missing, 2 a usage error.</summary>
    public static int Run(IReadOnlyList<string> args, Func<string, byte[]?> read, string root, TextWriter output,
        TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(read);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);
        var check = args.Count == 1 && args[0] == "--check";
        if (args.Count > 1 || (args.Count == 1 && !check))
        {
            error.WriteLine(Usage);
            return 2;
        }
        var releasedPath = Path.Combine(root, FieldEnemiesRun.ReleasedFields);
        if (!File.Exists(releasedPath))
        {
            error.WriteLine($"run from the repository root: {FieldEnemiesRun.ReleasedFields} is needed");
            return 1;
        }
        var fields = File.ReadAllLines(releasedPath).Select(l => l.Trim()).Where(l => l.Length > 0).Order(StringComparer.Ordinal);
        var data = FieldAmbienceReader.Build(read, fields);
        var json = FieldAmbienceReader.Write(data);
        var path = Path.Combine(root, DataPath);
        if (check)
        {
            if (!File.Exists(path) || File.ReadAllText(path).ReplaceLineEndings("\n") != json)
            {
                error.WriteLine($"{DataPath} is stale: run `{Regenerate}`");
                return 1;
            }
            output.WriteLine($"{DataPath} is current");
            return 0;
        }
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, json, new UTF8Encoding(false));
        output.WriteLine($"wrote {DataPath}: {data.Count} fields, {data.Sum(f => f.Emitters.Count)} emitters " +
            $"({data.Sum(f => f.Emitters.Count(e => e.Loops))} loop, {data.Sum(f => f.Emitters.Count(e => e.From != FieldAmbienceReader.Scene))} " +
            $"from .obj or .gmk records), {data.Sum(f => f.Crowds.Count)} crowd volumes, {data.Count(f => f.Bed is not null)} beds");
        return 0;
    }
}
