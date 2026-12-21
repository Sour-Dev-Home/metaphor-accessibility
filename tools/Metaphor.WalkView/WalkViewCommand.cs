namespace Metaphor.WalkView;

/// <summary>The walk viewer's command line: the trace folder, the field data and where to write.</summary>
public static class WalkViewCommand
{
    /// <summary>The usage line.</summary>
    public const string Usage = "usage: walk-view <trace folder> [--data <data/fields folder>] [--out <folder>]";

    /// <summary>Where the pages go without <c>--out</c>: git-ignored.</summary>
    public const string OutFolder = "out/walk-view";

    /// <summary>Where the field data is read without <c>--data</c>, from the repository's root.</summary>
    public const string DataFolder = "data/fields";

    /// <summary>Runs the tool; returns its exit code.</summary>
    public static int Run(IReadOnlyList<string> args, TextWriter output, TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);
        string? trace = null;
        var (data, outFolder) = (DataFolder, OutFolder);
        for (var i = 0; i < args.Count; i++)
        {
            switch (args[i])
            {
                case "--data" when i + 1 < args.Count:
                    data = args[++i];
                    break;
                case "--out" when i + 1 < args.Count:
                    outFolder = args[++i];
                    break;
                case var arg when arg.StartsWith("--", StringComparison.Ordinal) || trace is not null:
                    error.WriteLine(Usage);
                    return 2;
                default:
                    trace = args[i];
                    break;
            }
        }
        if (trace is null || !Directory.Exists(trace))
        {
            error.WriteLine(trace is null ? Usage : $"no trace folder {trace}: make one with Metaphor.FieldWalk --trace <dir>");
            return 2;
        }
        try
        {
            var folder = TraceFolder.Load(trace);
            var overlay = Directory.Exists(data) ? MapOverlay.Load(data) : MapOverlay.Empty;
            if (!Directory.Exists(data))
            {
                error.WriteLine($"no field data folder {data}: the pages show the trace's own floor and things only");
            }
            var pages = WalkPages.Write(folder, overlay, outFolder);
            output.WriteLine($"{pages} pages for {folder.Walks.Count} walks in {outFolder}{Path.DirectorySeparatorChar}index.html");
            return 0;
        }
        catch (Exception e) when (e is InvalidDataException or IOException)
        {
            error.WriteLine(e.Message);
            return 2;
        }
    }
}
