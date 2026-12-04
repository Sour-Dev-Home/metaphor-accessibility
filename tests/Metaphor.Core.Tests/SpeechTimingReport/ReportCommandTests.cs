using Metaphor.SpeechTimingReport;

namespace Metaphor.Core.Tests.SpeechTimingReport;

/// <summary>The speech timing report's command line (#1462).</summary>
[Trait("Category", "Unit")]
public sealed class ReportCommandTests
{
    private static string Fixture(string name) => Path.Combine(AppContext.BaseDirectory, "speech-timing", name);

    [Fact]
    public void ItWritesTheReportToTheGivenFile()
    {
        var folder = Directory.CreateTempSubdirectory("speech-timing-report-").FullName;
        try
        {
            var target = Path.Combine(folder, "report.md");
            var output = new StringWriter();

            var code = ReportCommand.Run(
                [Fixture("battle-backlog.txt"), Fixture("field-cant-tell.txt"), "--out", target, "--ms-per-char", "50"],
                output, new StringWriter());

            Assert.Equal(0, code);
            Assert.Equal($"wrote report.md{Environment.NewLine}", output.ToString());
            Assert.StartsWith("# Speech timing report", File.ReadAllText(target), StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void AMissingLogIsNamedWithoutItsFolder()
    {
        var error = new StringWriter();
        var missing = Path.Combine(Path.GetTempPath(), "no-such-folder-1462", "speech-timing.txt");

        Assert.Equal(2, ReportCommand.Run([missing], new StringWriter(), error));
        Assert.Equal($"no file named speech-timing.txt there{Environment.NewLine}", error.ToString());
    }

    [Theory]
    [InlineData]
    [InlineData("--out")]
    [InlineData("log.txt", "--ms-per-char", "fast")]
    [InlineData("log.txt", "--verbose")]
    public void ABadCommandLinePrintsTheUsage(params string[] args)
    {
        var error = new StringWriter();

        Assert.Equal(2, ReportCommand.Run(args, new StringWriter(), error));
        Assert.Equal(ReportCommand.Usage + Environment.NewLine, error.ToString());
    }
}
