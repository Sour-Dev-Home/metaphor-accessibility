using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Logging;
using Metaphor.Core.Menus;
using Metaphor.Core.Recording;

namespace Metaphor.Core.Tests.Recording;

/// <summary>What the recording (#1872, ADR 0035) keeps from a player: with dev mode off, nothing, and no file touched,
/// as for the message log; in dev mode, a scrubbed file with the player's own name and typing left out.</summary>
[Trait("Category", "Unit")]
public sealed class RecordingPrivacyTests : IDisposable
{
    private static readonly DevMode On = DevMode.Read(name => name == DevMode.FileName);
    private readonly string folder = Directory.CreateTempSubdirectory("metaphor-recording-").FullName;

    public void Dispose()
    {
        try
        {
            Directory.Delete(folder, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    [Fact]
    public void WithDevModeOffNothingIsRecordedAndNoFileIsAskedAbout()
    {
        var recorder = DevModeLogs.Recorder(DevMode.Off, _ => throw new InvalidOperationException("asked"), () => 0);

        recorder.Add(RecordKind.Spoken, RecordedAnnouncer.Queued, null, "\"hello\"");

        Assert.False(recorder.IsOn);
        Assert.Empty(recorder.Snapshot());
    }

    [Fact]
    public void WithDevModeOffAMarkSavesNoFile()
    {
        using var text = new StringWriter();
        var report = new ReportLog(text, () => 0, []);
        var recorder = DevModeLogs.Recorder(DevMode.Off, _ => true, () => 0);

        var saver = RecordingSaver.Attach(report, recorder, folder, LogScrubber.None(), _ => { }, new SilentAnnouncer());
        report.Mark(1);

        Assert.Null(saver);
        Assert.Empty(Directory.EnumerateFileSystemEntries(folder));
    }

    [Fact]
    public void InDevModeTheLastThreeMinutesAreKeptOrTheWholeRunWithItsFile()
    {
        long now = 0;
        var rolling = DevModeLogs.Recorder(On, _ => false, () => now);
        var full = DevModeLogs.Recorder(On, name => name == DevModeLogs.FullSceneRecordingFile, () => now);
        foreach (var recorder in new[] { rolling, full })
        {
            recorder.Add(RecordKind.Event, "Shown", null, "{}");
        }
        now = (long)RollingRecorder.RollingWindow.TotalMilliseconds + 1;
        foreach (var recorder in new[] { rolling, full })
        {
            recorder.Add(RecordKind.Event, "Shown", null, "{}");
        }

        Assert.Single(rolling.Snapshot());
        Assert.Equal(2, full.Snapshot().Count);
    }

    [Fact]
    public async Task AMarkSavesTheBufferBesideTheReportLogScrubbed()
    {
        var recorder = DevModeLogs.Recorder(On, _ => false, () => 0);
        var scrubber = new LogScrubber([]);
        scrubber.AddName("Avelyn");
        var lines = new List<string>();
        var saver = new RecordingSaver(recorder, folder, scrubber, lines.Add, new SilentAnnouncer());
        new RecordedAnnouncer(new SilentAnnouncer(), recorder).Announce(new Announcement("Avelyn joined.", false));

        await saver.SaveLater(3);

        var path = Path.Combine(folder, RecordingFile.MarkName(3));
        using var stream = File.OpenRead(path);
        var entry = Assert.Single(RecordingFile.Read(stream));
        Assert.Equal("\"" + LogScrubber.Name + " joined.\"", entry.Value);
        Assert.StartsWith("mark 3 saved recording-mark-3.mrec, 1 entries", Assert.Single(lines), StringComparison.Ordinal);
    }

    [Fact]
    public void APrivateAnnouncementIsRecordedByItsLengthOnly()
    {
        var recorder = new RollingRecorder(() => 0, window: null);
        var speech = new RecordingAnnouncer();

        new RecordedAnnouncer(speech, recorder).Announce(new Announcement("Avelyn", true, Private: true));

        var entry = Assert.Single(recorder.Snapshot());
        Assert.Equal(RecordedAnnouncer.Interrupting, entry.Name);
        Assert.DoesNotContain("Avelyn", entry.Value, StringComparison.Ordinal);
        Assert.Equal("Avelyn", Assert.Single(speech.Said).Text);
    }

    [Fact]
    public void TheKeysThatTypeANameAreNotRecorded()
    {
        var recorder = new RollingRecorder(() => 0, window: null);
        var typing = true;
        var frame = new InputFrame(new Game(), new MenuScreens([]), [], null, null, null, typing: () => typing)
        {
            Recorder = recorder,
        };

        frame.Keys([0x41, 0x56]);
        typing = false;
        frame.Keys([0x41]);

        var inputs = recorder.Snapshot().Where(entry => entry.Name == "Keys").ToList();
        Assert.Equal((RecordKind.Unrecordable, null), (inputs[0].Kind, inputs[0].Args));
        Assert.Equal((RecordKind.Input, "[[65],true]"), (inputs[1].Kind, inputs[1].Args));
    }

    [Fact]
    public void AWindowMessageIsRecordedByItsCodeOnly()
    {
        var recorder = new RollingRecorder(() => 0, window: null);
        var frame = new InputFrame(new Game(), new MenuScreens([]), [], null, null, null) { Recorder = recorder };

        frame.PassesWindowMessage((0x41L << 32) | 0x102);

        Assert.Equal("[258]", Assert.Single(recorder.Snapshot(), entry => entry.Name == "WindowMessage").Args);
    }

    private sealed class Game : IGameInputState
    {
        public long? DialogueWindow() => null;

        public bool MenusOpen() => false;
    }
}
