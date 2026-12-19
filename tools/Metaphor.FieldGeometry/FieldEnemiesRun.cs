using System.Text;

namespace Metaphor.FieldGeometry;

/// <summary>Writes, or with <c>--check</c> compares, the released fields' enemies (#2193) at <see cref="DataPath"/>.
/// </summary>
public static class FieldEnemiesRun
{
    /// <summary>Where the file goes, from the repository root.</summary>
    public const string DataPath = "data/fields/field-enemies.json";

    /// <summary>The fields of released chapters, the only ones written.</summary>
    public const string ReleasedFields = "data/fields/released-fields.txt";

    private const string Usage = "usage: field-geometry --field-enemies <cpk> [--check]";

    private const string Regenerate = "dotnet run --project tools/Metaphor.FieldGeometry -c Release -- --field-enemies base.cpk";

    /// <summary>Runs from <paramref name="root"/> with archive reads through <paramref name="read"/>; 0 written or
    /// current, 1 stale or a table or file couldn't be read, 2 a usage error.</summary>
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
        var releasedPath = Path.Combine(root, ReleasedFields);
        if (!File.Exists(releasedPath))
        {
            error.WriteLine($"run from the repository root: {ReleasedFields} is needed");
            return 1;
        }
        var fields = File.ReadAllLines(releasedPath).Select(l => l.Trim()).Where(l => l.Length > 0).Order(StringComparer.Ordinal);
        if (FieldEnemies.Build(read, fields) is not { } data)
        {
            error.WriteLine("couldn't read the enemy placement, encounter, field AI or enemy tables");
            return 1;
        }
        var json = FieldEnemies.Write(data);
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
        File.WriteAllText(path, json, new UTF8Encoding(false));
        output.WriteLine($"wrote {DataPath}: {data.Fields.Count} fields, " +
            $"{data.Fields.Sum(f => f.Spawns.Count)} spawns, {data.Sights.Count} AI rows, {data.Encounters.Count} encounters, " +
            $"{data.Enemies.Count} enemies");
        return 0;
    }
}
