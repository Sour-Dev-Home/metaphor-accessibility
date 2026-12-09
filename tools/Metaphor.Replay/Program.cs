// Replays a dev-mode recording (#1872, ADR 0035) into the composed mod and runs the determinism check: the replay must
// say what the recording says was said, word for word. Prints the check's line; with --said, each line the replay said.
// Usage: Metaphor.Replay <recording-mark-N.mrec> [--mod-folder <folder>] [--said]
// Exit 0 when the check passes, 1 when it doesn't (a recorder bug, or a read the recording lacks), 2 on a usage error.

using Metaphor.Core.Recording;
using Metaphor.Replay;

if (args.Length < 1 || !File.Exists(args[0]))
{
    Console.Error.WriteLine("usage: Metaphor.Replay <recording-mark-N.mrec> [--mod-folder <folder>] [--said]");
    return 2;
}
var options = new ReplayOptions();
for (var i = 1; i < args.Length; i++)
{
    if (args[i] == "--mod-folder" && i + 1 < args.Length)
    {
        options = options with { ModFolder = args[++i] };
    }
}
IReadOnlyList<RecordEntry> entries;
try
{
    using var stream = File.OpenRead(args[0]);
    entries = RecordingFile.Read(stream);
}
catch (InvalidDataException refused)
{
    Console.Error.WriteLine(refused.Message);
    return 2;
}
var result = Replayer.Run(entries, options);
if (args.Contains("--said"))
{
    foreach (var line in result.Said)
    {
        Console.Out.WriteLine(line);
    }
}
var report = DeterminismReport.Of(result);
Console.Out.WriteLine(report.Summary);
return report.Passed ? 0 : 1;
