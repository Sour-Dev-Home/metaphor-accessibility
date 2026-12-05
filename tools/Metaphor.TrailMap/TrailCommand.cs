namespace Metaphor.TrailMap;

/// <summary>The trail map's command line: the trail file and where to write.</summary>
public static class TrailCommand
{
    public const string Usage = "usage: trail-map <trail.txt> [--out <map.md>]";

    /// <summary>Runs the tool; returns its exit code.</summary>
    public static int Run(IReadOnlyList<string> args, TextWriter output, TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);
        string? trail = null;
        string? outPath = null;
        for (var i = 0; i < args.Count; i++)
        {
            switch (args[i])
            {
                case "--out" when i + 1 < args.Count:
                    outPath = args[++i];
                    break;
                case var arg when arg.StartsWith("--", StringComparison.Ordinal) || trail is not null:
                    error.WriteLine(Usage);
                    return 2;
                default:
                    trail = args[i];
                    break;
            }
        }
        if (trail is null)
        {
            error.WriteLine(Usage);
            return 2;
        }
        if (!File.Exists(trail))
        {
            // Only the file name: the map can go into an issue, which holds no local paths.
            error.WriteLine($"no file named {Path.GetFileName(trail)} there");
            return 2;
        }
        var map = TrailReport.Write(TrailLine.Parse(File.ReadLines(trail)));
        if (outPath is null)
        {
            output.Write(map);
        }
        else
        {
            File.WriteAllText(outPath, map, new System.Text.UTF8Encoding(false));
            output.WriteLine($"wrote {Path.GetFileName(outPath)}");
        }
        return 0;
    }
}
