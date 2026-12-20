using System.Text;

namespace Metaphor.FieldGeometry;

/// <summary>Writes, or with <c>--check</c> compares, the released fields' stealth sections (#2144) at
/// <see cref="DataPath"/>, from the world model's files and the archive's collision scripts.</summary>
public static class StealthSectionsRun
{
    /// <summary>Where the file goes, from the repository root.</summary>
    public const string DataPath = "data/fields/stealth-sections.json";

    /// <summary>The usage line.</summary>
    public const string Usage = "usage: field-geometry --stealth <cpk> [--check]";

    private const string Regenerate = "dotnet run --project tools/Metaphor.FieldGeometry -c Release -- --stealth base.cpk";

    /// <summary>Runs from <paramref name="root"/> with archive reads through <paramref name="read"/>; 0 written or
    /// current, 1 stale or a file missing, 2 a usage error.</summary>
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
        if (DungeonMechanismsRun.ReleasedWorlds(root, error) is not { } worlds)
        {
            return 1;
        }
        var sections = StealthSectionScan.Build(worlds, read);
        var json = StealthSectionScan.Write(sections);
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
        output.WriteLine($"wrote {DataPath}: {sections.Count} sections");
        return 0;
    }
}
