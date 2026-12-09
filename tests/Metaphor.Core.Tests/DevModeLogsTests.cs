using Metaphor.Core.Announcements;
using Metaphor.Core.Settings;

namespace Metaphor.Core.Tests;

/// <summary>What dev mode opens (ADR 0034): with it off, a player's run writes no message log or transcript, so no game
/// text reaches the disk, ignores the testing file, and drops the update check's outcome line.</summary>
[Trait("Category", "Unit")]
public sealed class DevModeLogsTests : IDisposable
{
    private static readonly DevMode On = DevMode.Read(name => name == DevMode.FileName);
    private readonly string folder = Directory.CreateTempSubdirectory("metaphor-dev-mode-logs-").FullName;

    // The message log keeps its file open for the game's lifetime, so a test that opens one leaves the temp folder.
    public void Dispose()
    {
        try
        {
            Directory.Delete(folder, recursive: true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    [Fact]
    public void WithDevModeOffThereIsNoMessageLogAndNoFile()
    {
        Assert.Null(DevModeLogs.OpenMessageLog(DevMode.Off, folder, () => 0));

        Assert.Empty(Directory.EnumerateFileSystemEntries(folder));
    }

    [Fact]
    public void InDevModeTheMessageLogIsWritten()
    {
        var log = DevModeLogs.OpenMessageLog(On, folder, () => 7);

        Assert.NotNull(log);
        log.Capture("probe");
        Assert.True(File.Exists(Path.Combine(folder, MessageLog.FileName)));
    }

    [Fact]
    public void WithDevModeOffThereIsNoTranscriptAndNoFile()
    {
        Assert.Null(DevModeLogs.Transcript(DevMode.Off, new RecordingAnnouncer(), folder, () => 0));

        Assert.Empty(Directory.EnumerateFileSystemEntries(folder));
    }

    [Fact]
    public void InDevModeTheTranscriptIsWritten()
    {
        var speech = new RecordingAnnouncer();
        var transcript = DevModeLogs.Transcript(On, speech, folder, () => 5);

        Assert.NotNull(transcript);
        transcript.Announce(new Announcement("Hello.", Interrupt: false));
        Assert.Equal(["5 ms queued: Hello."], File.ReadAllLines(Path.Combine(folder, TranscriptAnnouncer.FileName)));
        Assert.Single(speech.Said);
    }

    [Fact]
    public void WithDevModeOffTheTestingFileIsIgnoredAndNotLookedFor()
    {
        var asked = new List<string>();

        Assert.False(DevModeLogs.TestingOn(DevMode.Off, name => { asked.Add(name); return true; }));
        Assert.Empty(asked);
    }

    [Fact]
    public void InDevModeTheTestingFileTurnsTestingOn()
    {
        Assert.True(DevModeLogs.TestingOn(On, name => name == ModSettings.TestingFile));
        Assert.False(DevModeLogs.TestingOn(On, _ => false));
    }

    [Fact]
    public void WithDevModeOffTheUpdateOutcomeLineGoesNowhere()
    {
        var lines = new List<string>();

        DevModeLogs.UpdateOutcome(DevMode.Off, lines.Add)("updates: newer release");
        DevModeLogs.UpdateOutcome(On, lines.Add)("updates: up to date");

        Assert.Equal(["updates: up to date"], lines);
    }
}
