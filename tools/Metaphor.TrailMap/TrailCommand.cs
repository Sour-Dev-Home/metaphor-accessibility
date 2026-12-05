namespace Metaphor.TrailMap;

/// <summary>The trail map's command line: the trail file and where to write.</summary>
public static class TrailCommand
{
    public const string Usage = "usage: trail-map [propose | places | music | verify] <trail.txt> [--out <file.md>]" +
        " [--fields <folder>] [--cues <bgm-cues.csv>]";

    /// <summary>Where <c>verify</c> reads the field data without <c>--fields</c>, from the repository's root.</summary>
    public const string FieldsFolder = "data/fields";

    /// <summary>Runs the tool; returns its exit code.</summary>
    public static int Run(IReadOnlyList<string> args, TextWriter output, TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);
        string? trail = null;
        string? outPath = null;
        var fields = FieldsFolder;
        string? cues = null;
        // The map by default; "propose" for waypoint proposals and "places" for place links (#1593), both for review;
        // "music" for the cue-to-area map (#1615); "verify" for the session probes' snapshots against the data (#1619).
        var command = args.Count > 0 && args[0] is "propose" or "places" or "music" or "verify" ? args[0] : null;
        for (var i = command is null ? 0 : 1; i < args.Count; i++)
        {
            switch (args[i])
            {
                case "--out" when i + 1 < args.Count:
                    outPath = args[++i];
                    break;
                case "--fields" when command == "verify" && i + 1 < args.Count:
                    fields = args[++i];
                    break;
                case "--cues" when command == "verify" && i + 1 < args.Count:
                    cues = args[++i];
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
        if (command == "verify" && !Directory.Exists(fields))
        {
            error.WriteLine($"no folder named {Path.GetFileName(fields)} there; run from the repository's root or give --fields");
            return 2;
        }
        if (cues is not null && !File.Exists(cues))
        {
            error.WriteLine($"no file named {Path.GetFileName(cues)} there");
            return 2;
        }
        var lines = TrailLine.Parse(File.ReadLines(trail));
        var map = command switch
        {
            "propose" => WaypointProposals.Write(lines),
            "places" => PlaceLinks.Write(lines),
            "music" => MusicCues.Write(lines),
            "verify" => FieldVerify.Write(
                lines, FieldData.Load(fields), cues is null ? null : FieldData.CueIds(File.ReadLines(cues))),
            _ => TrailReport.Write(lines),
        };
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
