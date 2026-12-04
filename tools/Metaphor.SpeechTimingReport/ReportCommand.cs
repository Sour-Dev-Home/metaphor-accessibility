using System.Globalization;

namespace Metaphor.SpeechTimingReport;

/// <summary>The report tool's command line: the logs, where to write, and an optional speaking rate.</summary>
public static class ReportCommand
{
    public const string Usage =
        "usage: speech-timing-report <speech-timing.txt>... [--out <report.md>] [--ms-per-char <milliseconds>]";

    /// <summary>Runs the tool; returns its exit code.</summary>
    public static int Run(IReadOnlyList<string> args, TextWriter output, TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);
        var logs = new List<string>();
        string? outPath = null;
        double? msPerChar = null;
        for (var i = 0; i < args.Count; i++)
        {
            switch (args[i])
            {
                case "--out" when i + 1 < args.Count:
                    outPath = args[++i];
                    break;
                case "--ms-per-char" when i + 1 < args.Count
                    && double.TryParse(args[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out var rate)
                    && rate > 0:
                    msPerChar = rate;
                    i++;
                    break;
                case var arg when arg.StartsWith("--", StringComparison.Ordinal):
                    error.WriteLine(Usage);
                    return 2;
                default:
                    logs.Add(args[i]);
                    break;
            }
        }
        if (logs.Count == 0)
        {
            error.WriteLine(Usage);
            return 2;
        }
        if (logs.FirstOrDefault(log => !File.Exists(log)) is { } missing)
        {
            // Only the file name: the report can go into an issue, which holds no local paths.
            error.WriteLine($"no file named {Path.GetFileName(missing)} there");
            return 2;
        }
        var sessions = logs.Select(log => TimingSession.Parse(Path.GetFileName(log), File.ReadLines(log))).ToList();
        var report = TimingReport.Write(sessions, msPerChar);
        if (outPath is null)
        {
            output.Write(report);
        }
        else
        {
            File.WriteAllText(outPath, report, new System.Text.UTF8Encoding(false));
            output.WriteLine($"wrote {Path.GetFileName(outPath)}");
        }
        return 0;
    }
}
