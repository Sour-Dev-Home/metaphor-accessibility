using Metaphor.Core.Announcements;
using Metaphor.Core.Menus;
using Metaphor.Core.Tests.Announcements;

namespace Metaphor.Features.Menus.Tests;

/// <summary>#1485's by-ear transcript of 2026-12-04 (game build 548ddc95), replayed through the speech policy and the
/// stoppable speech: loading the Forsaken Tower save said the area three times, each interrupting, once over a party
/// member's line. Now the area is said once, queued, and no dialogue line is cut. Names shortened.</summary>
[Trait("Category", "Unit")]
public sealed class StatusLinesReplayTests : IDisposable
{
    private const string Area = "Oceana, Forsaken Tower";

    private readonly ManualClock clock = new();
    private readonly RecordingAnnouncer backend = new();
    private readonly Progress progress = new();
    private readonly StoppableAnnouncer stoppable;
    private readonly SpeechPolicy policy;
    private int stops;

    public StatusLinesReplayTests()
    {
        stoppable = new StoppableAnnouncer(backend, () => stops++, progress, clock);
        policy = new SpeechPolicy(stoppable, progress, () => true, clock);
    }

    public void Dispose() => policy.Dispose();

    private static Announcement Dialogue(string text) => new(text, Interrupt: true) { Kind = SpeechKind.Dialogue };

    // A line said starts speaking; time passes in the clock.
    private void After(int milliseconds)
    {
        clock.Advance(TimeSpan.FromMilliseconds(milliseconds));
        clock.Tick();
    }

    // The line speaking ends; the next waiting one, if any, is said and starts speaking.
    private void SpeechEnds()
    {
        var before = backend.Said.Count;
        progress.Speaking = false;
        After((int)PacedBackend.Settle.TotalMilliseconds);
        progress.Speaking = backend.Said.Count > before;
    }

    [Fact]
    public void LoadingTheForsakenTowerSaveSaysTheAreaOnceQueuedAndCutsNoDialogue()
    {
        var strip = new FieldMapName(policy, new TextCleaner(TextCleanerRules.None));
        var autosave = new AutosaveNotice(policy);
        strip.Composed(371, Area);
        strip.Composed(372, Area);

        // 1653657: the strip shows on load, in silence; the date and mission follow 260 ms later.
        strip.Shown(371);
        progress.Speaking = true;
        After(258);
        policy.Announce(StatusLine.Of("Watersday, month 10, day 12, Afternoon", StatusLine.Date, lasting: true));
        policy.Announce(StatusLine.Of("Mission: The Final Battle.", StatusLine.Mission, lasting: true));
        SpeechEnds();
        SpeechEnds();
        SpeechEnds();
        // 1656306: the autosave notice, 43 ms after a press (as at 2203005 ms that session, comment on #1485);
        // 1657272 and 1658326: Gallica's lines, after a press each.
        stoppable.StopBeforeNextLine();
        clock.Advance(TimeSpan.FromMilliseconds(43)); // No tick: the clock's timers fire on any tick.
        autosave.Played(new LayoutAnimation("AutoSavingLayout@ui@app", 748));
        After((int)StoppableAnnouncer.PressWait.TotalMilliseconds);
        After(800);
        stoppable.StopBeforeNextLine();
        policy.Announce(Dialogue("Gallica: We're exploring this area today, right?"));
        progress.Speaking = true;
        After(1000);
        stoppable.StopBeforeNextLine();
        policy.Announce(Dialogue("Gallica: All right, let's go!"));
        // 1658946: the strip set to 371 again as the scene ends, while Gallica speaks; 1667787: map 372, same name.
        After(620);
        strip.Shown(371);
        After(8840);
        strip.Shown(372);
        policy.Announce(Dialogue("Junah: The Trial of the Dragon..."));

        Assert.Single(backend.Said, line => line.Text == Area);
        Assert.All(backend.Said.Where(line => line.Kind == SpeechKind.Status), line => Assert.False(line.Interrupt));
        // No separate stop at all, so neither "Autosaving" nor a dialogue line was cut by one.
        Assert.Equal(0, stops);
        // #1091: the date and mission, waiting together, are said as one line.
        Assert.Equal(
            [Area, "Watersday, month 10, day 12, Afternoon. Mission: The Final Battle.", "Autosaving",
                "Gallica: We're exploring this area today, right?", "Gallica: All right, let's go!",
                "Junah: The Trial of the Dragon..."],
            backend.Said.Select(line => line.Text));
    }

    private sealed class Progress : ISpeechProgress
    {
        public bool? Speaking { get; set; } = false;

        public long Cuts => 0;

        public bool? IsSpeaking() => Speaking;
    }
}
