// The speech timing report (#1462): reads one or more speech-timing.txt logs and writes a short Markdown report per
// context (docs/contributors/how-to/measure-speech-timing.md).
// Usage: dotnet run --project tools/Metaphor.SpeechTimingReport -c Release -v q -- <log>... [--out <report.md>]
//        [--ms-per-char <n>]
// Exit 0 on success, 2 on a usage error or a missing file.

using Metaphor.SpeechTimingReport;

return ReportCommand.Run(args, Console.Out, Console.Error);
