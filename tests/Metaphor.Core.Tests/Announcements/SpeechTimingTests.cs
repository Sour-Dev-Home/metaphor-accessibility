using Metaphor.Core.Announcements;
using Metaphor.Core.Logging;

namespace Metaphor.Core.Tests.Announcements;

/// <summary>The speech timing log's own events (#1462): finished only where the backend can tell, what a shared log
/// may hold, presses as counts, and the file.</summary>
[Trait("Category", "Unit")]
public sealed class SpeechTimingTests : IDisposable
{
    private readonly ManualClock clock = new();
    private readonly Progress progress = new() { Speaking = true };
    private readonly List<string> log = [];
    private readonly LogScrubber scrubber = LogScrubber.None();
    private readonly SpeechTiming timing;

    public SpeechTimingTests() => timing = new SpeechTiming(log.Add, progress, clock, scrubber.Scrub, startMilliseconds: 5000);

    public void Dispose() => timing.Dispose();

    private static Announcement Line(string text, bool interrupt = true) => new(text, interrupt);

    private void Say(Announcement line)
    {
        timing.Queued(line, held: 0);
        timing.Sent(line, line.Interrupt);
    }

    [Fact]
    public void EachEventIsStampedOnTheGamesClock()
    {
        clock.Advance(TimeSpan.FromMilliseconds(250));
        Say(Line("Attack"));

        Assert.StartsWith("5250 queued id=1 ", log[0], StringComparison.Ordinal);
        Assert.Equal("5250 started id=1 mode=interrupt", log[1]);
    }

    [Fact]
    public void ALineFinishesWhenTheBackendStopsSpeakingAfterTheSettle()
    {
        Say(Line("Attack"));
        Say(Line("Hit, 120", interrupt: false));
        clock.Tick();
        progress.Speaking = false;
        clock.Advance(PacedBackend.Settle - TimeSpan.FromMilliseconds(1));
        clock.Tick();
        Assert.DoesNotContain(log, line => line.Contains("finished", StringComparison.Ordinal));

        clock.Advance(TimeSpan.FromMilliseconds(1));
        clock.Tick();

        Assert.Contains("sent id=2 ahead=1", log.Select(Event));
        Assert.Equal(["progress tell=yes", "finished ids=1,2"], log.Select(Event).Where(e => e.StartsWith("progress", StringComparison.Ordinal) || e.StartsWith("finished", StringComparison.Ordinal)));
        Assert.False(clock.AnyRunning);
    }

    [Fact]
    public void ACutSaysTheBackendWasSpeakingOnlyWhenAPollJustSawIt()
    {
        Say(Line("Attack"));
        clock.Advance(SpeechTiming.Poll);
        clock.Tick(); // Speaking.
        clock.Advance(SpeechTiming.Poll);
        timing.Cut("press");
        Say(Line("Skill"));
        clock.Advance(SpeechTiming.Poll * 3);
        clock.Tick(); // Speaking, but the cut comes three polls later.
        clock.Advance(SpeechTiming.Poll * 3);
        timing.Cut("press");

        Assert.Equal(
            ["cut ids=1 by=press speaking=yes", "cut ids=2 by=press speaking=unknown"],
            log.Select(Event).Where(e => e.StartsWith("cut", StringComparison.Ordinal)));
    }

    [Fact]
    public void ABackendThatCantTellGetsNoFinishedLineAndSaysSo()
    {
        progress.Speaking = null;
        Say(Line("Attack"));
        clock.Advance(TimeSpan.FromSeconds(1));
        clock.Tick();

        Assert.Contains("progress tell=no", log.Select(Event));
        Assert.DoesNotContain(log, line => line.Contains("finished", StringComparison.Ordinal));
        Assert.False(clock.AnyRunning);
    }

    [Fact]
    public void ALineSurelyEndedIsNotCountedAheadOrCutLater()
    {
        progress.Speaking = null;
        Say(Line("Attack"));
        clock.Advance(PacedBackend.LongestTime("Attack") + TimeSpan.FromMilliseconds(1));

        Say(Line("Skill"));

        Assert.Equal("started id=2 mode=interrupt", Event(log[^1]));
        Assert.DoesNotContain(log, line => line.Contains("cut", StringComparison.Ordinal));
    }

    [Fact]
    public void APrivateLineIsLoggedAsItsLengthOnly()
    {
        Say(new Announcement("Leonhart", Interrupt: true, Private: true));

        Assert.EndsWith("chars=8 words=1 text=\"[private, 8 characters]\"", log[0], StringComparison.Ordinal);
        Assert.DoesNotContain("Leonhart", string.Join('\n', log), StringComparison.Ordinal);
    }

    [Fact]
    public void ATypedNameIsLoggedAsTheStandIn()
    {
        scrubber.AddName("Leonhart");

        Say(Line("Leonhart, 550 max HP"));

        Assert.EndsWith($"text=\"{LogScrubber.Name}, 550 max HP\"", log[0], StringComparison.Ordinal);
    }

    [Fact]
    public void ALongLineIsCleanedBeforeItIsCappedSoANameAcrossTheCapIsNeverHalfLogged()
    {
        scrubber.AddName("Leonhart");
        var text = new string('x', 70) + " Leonhart said more than the cap allows";

        Say(Line(text));

        Assert.DoesNotContain("Leon", log[0], StringComparison.Ordinal);
        Assert.EndsWith($"text=\"{new string('x', 70)} {LogScrubber.Name}{LogText.CutMark}\"", log[0], StringComparison.Ordinal);
    }

    [Fact]
    public void QuotesInALineAreEscapedSoTheTextStaysOneField()
    {
        Say(Line("Say \"yes\""));

        Assert.EndsWith("text=\"Say \\x22yes\\x22\"", log[0], StringComparison.Ordinal);
    }

    [Fact]
    public void PressesAreLoggedAsACountOnly()
    {
        timing.Pressed(2);
        timing.Pressed(0);

        Assert.Equal(["press n=2"], log.Select(Event));
    }

    [Fact]
    public void ADisabledTimingWritesNothing()
    {
        SpeechTiming.None.Queued(Line("Attack"), 0);
        SpeechTiming.None.Sent(Line("Attack"), interrupt: true);
        SpeechTiming.None.Cut("press");
        SpeechTiming.None.Pressed(1);

        Assert.Empty(log);
    }

    [Fact]
    public void AContextReadThatThrowsCountsAsOther()
    {
        timing.Context = _ => throw new InvalidOperationException("read failed");

        Say(Line("Attack"));

        Assert.Contains(" ctx=other ", log[0], StringComparison.Ordinal);
    }

    [Fact]
    public void OpenStartsAFreshLogAndKeepsTheLastRunsBesideIt()
    {
        var folder = Directory.CreateTempSubdirectory("speech-timing-").FullName;
        try
        {
            File.WriteAllText(Path.Combine(folder, SpeechTiming.FileName), "last run\n");

            using (var opened = SpeechTiming.Open(folder, progress, text => text, 0))
            {
                opened.Pressed(1);
            }

            Assert.Equal("last run\n", File.ReadAllText(Path.Combine(folder, SpeechTiming.PreviousFileName)));
            using var read = new FileStream(
                Path.Combine(folder, SpeechTiming.FileName), FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            Assert.Matches(@"^\d+ press n=1\r?\n$", new StreamReader(read).ReadToEnd());
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void OpenInAFolderThatIsntThereLogsNothing()
    {
        var missing = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "missing");

        using (var opened = SpeechTiming.Open(missing, progress, text => text, 0, clock))
        {
            opened.Sent(Line("Attack"), interrupt: true);
            opened.Pressed(1);
        }

        Assert.False(Directory.Exists(missing));
    }

    // The event without its stamp.
    private static string Event(string line) => line[(line.IndexOf(' ', StringComparison.Ordinal) + 1)..];

    private sealed class Progress : ISpeechProgress
    {
        public bool? Speaking { get; set; }

        public long Cuts => 0;

        public bool? IsSpeaking() => Speaking;
    }
}
