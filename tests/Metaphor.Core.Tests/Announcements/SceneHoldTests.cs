using Metaphor.Core.Announcements;

namespace Metaphor.Core.Tests.Announcements;

/// <summary>The scene hold (#1705): status lines wait from a dialogue line until free roam has held for
/// <see cref="SceneHold.Settle"/>, or <see cref="SceneHold.Cap"/> after the last dialogue line; every other line passes.
/// </summary>
[Trait("Category", "Unit")]
public sealed class SceneHoldTests : IDisposable
{
    private readonly ManualClock clock = new();
    private readonly RecordingAnnouncer speech = new();
    private readonly List<string> log = [];
    private readonly SceneHold hold;
    private bool roaming = true;
    private bool on = true;

    public SceneHoldTests() => hold = new SceneHold(speech, () => roaming, () => on, clock) { Log = log.Add };

    public void Dispose() => hold.Dispose();

    private static Announcement Line(string text, SpeechKind? kind, bool interrupt = false) =>
        new(text, interrupt) { Kind = kind };

    private List<string> Said() => [.. speech.Said.Select(said => said.Text)];

    // Polls for the given time, a tick per poll.
    private void Wait(TimeSpan time)
    {
        for (var waited = TimeSpan.Zero; waited < time; waited += SceneHold.Poll)
        {
            clock.Advance(SceneHold.Poll);
            clock.Tick();
        }
    }

    private void SceneLine(string text)
    {
        roaming = false; // The message window is up.
        hold.Announce(Line(text, SpeechKind.Dialogue, interrupt: true));
    }

    [Fact]
    public void WithNoSceneAStatusLinePassesAtOnce()
    {
        hold.Announce(Line("Grand Trad", SpeechKind.Status));

        Assert.Equal(["Grand Trad"], Said());
        Assert.False(clock.AnyRunning);
    }

    [Fact]
    public void AStatusLineWaitsWhileASceneRunsAndIsSaidAfterFreeRoamSettles()
    {
        SceneLine("Line one");
        hold.Announce(Line("Afternoon", SpeechKind.Status));
        Wait(TimeSpan.FromSeconds(3));
        Assert.Equal(["Line one"], Said());

        roaming = true;
        Wait(SceneHold.Settle); // The first poll that reads roaming starts the settle.
        Assert.Equal(["Line one"], Said());

        Wait(SceneHold.Poll);
        Assert.Equal(["Line one", "Afternoon"], Said());
        Assert.Equal(0, hold.Held);
        Assert.False(clock.AnyRunning);
        Assert.Contains(log, line => line.Contains("scene ended", StringComparison.Ordinal));
    }

    [Fact]
    public void FreeRoamForAMomentBetweenTheLinesOfAScenePassesNothing()
    {
        SceneLine("Line one");
        hold.Announce(Line("Afternoon", SpeechKind.Status));
        roaming = true;
        Wait(SceneHold.Settle / 2);
        SceneLine("Line two");
        roaming = true;
        Wait(SceneHold.Settle / 2);

        Assert.Equal(["Line one", "Line two"], Said());
    }

    [Fact]
    public void HeldStatusLinesGoOnCapAfterTheLastDialogueLineEvenWithoutFreeRoam()
    {
        SceneLine("Line one");
        hold.Announce(StatusLine.Of("Afternoon", StatusLine.Date, lasting: true));
        Wait(SceneHold.Cap - TimeSpan.FromSeconds(1));
        Assert.Equal(["Line one"], Said());

        Wait(TimeSpan.FromSeconds(1) + SceneHold.Poll);

        Assert.Equal(["Line one", "Afternoon"], Said());
        Assert.False(clock.AnyRunning);
        Assert.Contains(log, line => line.Contains("cap", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(SpeechKind.Help)]
    [InlineData(SpeechKind.Notice)]
    [InlineData(SpeechKind.Urgent)]
    [InlineData(SpeechKind.Navigation)]
    [InlineData(null)]
    public void OtherLinesPassDuringAScene(SpeechKind? kind)
    {
        SceneLine("Line one");

        hold.Announce(Line("Next line: Space", kind));

        Assert.Equal(["Line one", "Next line: Space"], Said());
    }

    [Fact]
    public void OffPassesEverythingAndLetsHeldLinesGo()
    {
        SceneLine("Line one");
        hold.Announce(Line("Afternoon", SpeechKind.Status));

        on = false; // No poll between: the held line still goes first.
        hold.Announce(Line("Autosaving", SpeechKind.Status));

        Assert.Equal(["Line one", "Afternoon", "Autosaving"], Said());
        Assert.False(clock.AnyRunning);
    }

    [Fact]
    public void ClearDropsHeldLinesAndTellsEach()
    {
        var told = 0;
        SceneLine("Line one");
        hold.Announce(Line("Grand Trad", SpeechKind.Status) with { OnDropped = () => told++ });

        hold.Clear();
        roaming = true;
        Wait(SceneHold.Settle * 2);

        Assert.Equal(["Line one"], Said());
        Assert.Equal(1, told);
    }

    [Fact]
    public void LinesHeldTogetherAreSaidAsOneLineEachTextOnce()
    {
        SceneLine("Line one");
        hold.Announce(StatusLine.Of("Afternoon. Mission: walk", StatusLine.Date, lasting: true));
        hold.Announce(StatusLine.Of("Mission: walk", StatusLine.Mission, lasting: true));
        hold.Announce(StatusLine.Of("Afternoon. Mission: walk", StatusLine.Date, lasting: true));
        hold.Announce(StatusLine.Of("Sandstorm Barrens", StatusLine.Area, lasting: true));

        roaming = true;
        Wait(SceneHold.Settle + SceneHold.Poll);

        Assert.Equal(["Line one", "Afternoon. Mission: walk. Mission: walk. Sandstorm Barrens"], Said());
    }

    [Fact]
    public void AHeldLineNotLastingIsDroppedWhenStaleAndTold()
    {
        var told = 0;
        SceneLine("Line one");
        hold.Announce(StatusLine.Of("Autosaving", StatusLine.Autosave) with { OnDropped = () => told++ });
        Wait(SpeechPolicy.StaleAfter);

        roaming = true;
        Wait(SceneHold.Settle + SceneHold.Poll);

        Assert.Equal(["Line one"], Said());
        Assert.Equal(1, told);
    }

    [Fact]
    public void DisposeTellsHeldLines()
    {
        var told = 0;
        SceneLine("Line one");
        hold.Announce(StatusLine.Of("Grand Trad", StatusLine.Area) with { OnDropped = () => told++ });

        hold.Dispose();

        Assert.Equal(1, told);
        Assert.Equal(0, hold.Held);
    }

    // Run 3 of 2026-12-05 (#1705): the field loads after a tutorial, the area starts, the date, mission and "Autosaving"
    // queue behind it, a field event's line cuts in, and when it is advanced the policy's turn goes to the folded date.
    [Fact]
    public void ReplayRun3TheDateWaitsForTheEventToEnd()
    {
        var progress = new Progress { Speaking = false };
        using var policy = new SpeechPolicy(hold, progress, () => true, clock);
        policy.Announce(StatusLine.Of("Sandstorm Barrens", StatusLine.Area, lasting: true));
        progress.Speaking = true;
        policy.Announce(StatusLine.Of("Afternoon", StatusLine.Date, lasting: true));
        policy.Announce(StatusLine.Of("Mission: walk", StatusLine.Mission, lasting: true));
        policy.Announce(StatusLine.Of("Autosaving", StatusLine.Autosave));
        Assert.Equal(3, policy.Waiting);

        roaming = false;
        policy.Announce(Line("Event line one", SpeechKind.Dialogue, interrupt: true));
        progress.Speaking = false; // The player advances it at once.
        Wait(PacedBackend.Settle + SceneHold.Poll);
        Assert.Equal(0, policy.Waiting);
        Assert.Equal(["Sandstorm Barrens", "Event line one"], Said());

        Wait(TimeSpan.FromSeconds(4)); // The event's camera turn, no window up.
        policy.Announce(Line("Event line two", SpeechKind.Dialogue, interrupt: true));
        Wait(TimeSpan.FromSeconds(1));
        Assert.Equal(["Sandstorm Barrens", "Event line one", "Event line two"], Said());

        roaming = true; // The event is over.
        Wait(SceneHold.Settle + SceneHold.Poll);

        Assert.Equal(
            ["Sandstorm Barrens", "Event line one", "Event line two", "Afternoon. Mission: walk. Autosaving"], Said());
    }

    private sealed class Progress : ISpeechProgress
    {
        public bool? Speaking { get; set; }

        public long Cuts => 0;

        public bool? IsSpeaking() => Speaking;
    }
}
