using System.Text;
using System.Text.Json;

namespace Metaphor.FieldGeometry;

/// <summary>Writes, or with <c>--check</c> compares, the released fields' mechanisms (#2192) at <see cref="DataPath"/>,
/// from the world model's files (<see cref="MapsFolder"/>) and the archive's scripts.</summary>
public static class DungeonMechanismsRun
{
    /// <summary>Where the file goes, from the repository root.</summary>
    public const string DataPath = "data/fields/mechanisms.json";

    /// <summary>The world model's files, one per field.</summary>
    public const string MapsFolder = "data/fields/maps";

    /// <summary>The usage line.</summary>
    public const string Usage = "usage: field-geometry --mechanisms <cpk> [--check]";

    private const string Regenerate = "dotnet run --project tools/Metaphor.FieldGeometry -c Release -- --mechanisms base.cpk";

    /// <summary>Runs from <paramref name="root"/> with archive reads through <paramref name="read"/> and the archive's
    /// script paths <paramref name="scripts"/> (where needed flags are set); 0 written or current, 1 stale or a file
    /// missing, 2 a usage error.</summary>
    public static int Run(IReadOnlyList<string> args, Func<string, byte[]?> read, IEnumerable<string> scripts, string root,
        TextWriter output, TextWriter error)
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
        if (ReleasedWorlds(root, error) is not { } worlds)
        {
            return 1;
        }
        var fields = DungeonMechanisms.Build(worlds, read);
        var json = DungeonMechanisms.Write(fields, DungeonMechanisms.Setters(scripts, read, DungeonMechanisms.NeededFlags(fields)));
        var dataPath = Path.Combine(root, DataPath);
        if (check)
        {
            if (!File.Exists(dataPath) || File.ReadAllText(dataPath).ReplaceLineEndings("\n") != json)
            {
                error.WriteLine($"{DataPath} is stale: run `{Regenerate}`");
                return 1;
            }
            output.WriteLine($"{DataPath} is current");
            return 0;
        }
        File.WriteAllText(dataPath, json, new UTF8Encoding(false));
        var counts = DungeonMechanisms.Kinds.Select(k => (k, fields.Sum(f => f.Mechanisms.Count(m => m.Kind == k))))
            .Where(c => c.Item2 > 0).Select(c => $"{c.Item2} {c.k}");
        output.WriteLine($"wrote {DataPath}: {fields.Count} fields, {string.Join(", ", counts)}");
        return 0;
    }

    /// <summary>The world model entry of every released field, in name order, from <paramref name="root"/>; null, with
    /// the problem on <paramref name="error"/>, when the list or a field's file is missing. Shared with the stealth
    /// sections (#2144).</summary>
    internal static List<JsonElement>? ReleasedWorlds(string root, TextWriter error)
    {
        var releasedPath = Path.Combine(root, FieldEnemiesRun.ReleasedFields);
        if (!File.Exists(releasedPath))
        {
            error.WriteLine($"run from the repository root: {FieldEnemiesRun.ReleasedFields} is needed");
            return null;
        }
        var worlds = new List<JsonElement>();
        foreach (var field in File.ReadAllLines(releasedPath).Select(l => l.Trim()).Where(l => l.Length > 0)
                     .Order(StringComparer.Ordinal))
        {
            var path = Path.Combine(root, MapsFolder, field + ".json");
            if (!File.Exists(path))
            {
                error.WriteLine($"{MapsFolder}/{field}.json is missing: run the world model first");
                return null;
            }
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            worlds.AddRange(doc.RootElement.GetProperty("fields").EnumerateArray()
                .Where(f => f.GetProperty("field").GetString() == field).Select(f => f.Clone()));
        }
        return worlds;
    }
}
