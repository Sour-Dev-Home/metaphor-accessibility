using Metaphor.Core.Announcements;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Dialogue.Tests;

/// <summary>A line the game asks for while the line before it is still up (#1759): it is said once, when it shows, and
/// never lost. The order of events is the two sessions' (docs/findings/early-line-request-is-deferred-static.md).
/// </summary>
[Trait("Category", "Unit")]
public sealed class EarlyLineTests
{
    private const string Scene =
        "@MES_a\n{\n<NS>Ada<NE>\nThe bridge is out.\n}\n\n@MES_b\n{\n<NS>Bo<NE>\nWe wait.\n}\n\n@MES_c\n{\n<NS>Cy<NE>\nLook.\n}";

    private readonly RecordingAnnouncer announcer = new();
    private readonly FakeClock clock = new();
    private readonly DialogueLines lines;
    private bool on = true;

    public EarlyLineTests()
    {
        var messages = new MessageLibrary();
        messages.Compiled(Scene);
        lines = new DialogueLines(
            messages,
            new DialogueAnnouncer(announcer, new TextCleaner(TextCleanerRules.None), new DialogueHistory(), clock),
            clock, waitForShow: () => on);
    }

    private string[] Said => [.. announcer.Said.Select(said => said.Text)];

    private static LineShown Shown(string label, bool deferred = false, int kind = 0) =>
        new(kind, MessageLibrary.LabelHash(label), Deferred: deferred);

    private void AskEarly(string label)
    {
        lines.Observe(new LineRequested(0, label, LineStillUp: true));
        lines.Observe(Shown(label, deferred: true));
    }

    // 2026-12-08: asked for 3.4 s before the player confirmed the line before it. 2026-12-15: 1.9 s, after a choice.
    [Theory]
    [InlineData(1892)]
    [InlineData(3427)]
    public void ALineAskedForEarlyIsSaidOnceWhenItShows(int wait)
    {
        lines.Observe(Shown("MES_a"));
        AskEarly("MES_b");
        clock.Advance(TimeSpan.FromMilliseconds(wait - 1));
        Assert.Equal(["Ada: The bridge is out."], Said);

        clock.Advance(TimeSpan.FromMilliseconds(1));
        lines.Observe(Shown("MES_b"));
        clock.Advance(TimeSpan.FromMinutes(1));

        Assert.Equal(["Ada: The bridge is out.", "Bo: We wait."], Said);
        Assert.True(announcer.Said[1].Interrupt);
    }

    [Fact]
    public void AnEventLineNobodyAskedForByLabelWaitsToo()
    {
        lines.Observe(Shown("MES_b", deferred: true));
        Assert.Empty(Said);

        lines.Observe(Shown("MES_b"));

        Assert.Equal(["Bo: We wait."], Said);
    }

    // The line before is closing, not still up, so the hook reports no wait: said at the request, and #740's repeat about
    // 0.1 s later is silent.
    [Fact]
    public void AnOrdinaryLineIsSaidAtItsRequestAndItsQuickRepeatIsSilent()
    {
        lines.Observe(new LineRequested(0, "MES_b"));
        Assert.Equal(["Bo: We wait."], Said);

        lines.Observe(Shown("MES_b"));
        clock.Advance(TimeSpan.FromMilliseconds(93));
        lines.Observe(Shown("MES_b"));

        Assert.Single(Said);
    }

    // Asked for while a line was up, but the window showed it in the same call.
    [Fact]
    public void ALineTheWindowShowsAtOnceIsSaidAtOnce()
    {
        lines.Observe(new LineRequested(0, "MES_b", LineStillUp: true));
        lines.Observe(Shown("MES_b"));

        Assert.Equal(["Bo: We wait."], Said);
    }

    [Fact]
    public void ALineWhoseShowNeverComesIsSaidAfterTheLimitBehindWhatIsBeingSaid()
    {
        AskEarly("MES_b");
        clock.Advance(EarlyLine.Limit - TimeSpan.FromMilliseconds(1));
        Assert.Empty(Said);

        clock.Advance(TimeSpan.FromMilliseconds(1));

        Assert.Equal(["Bo: We wait."], Said);
        Assert.False(announcer.Said[0].Interrupt);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ALineThatTakesItsPlaceFollowsItRatherThanLosingIt(bool asked)
    {
        AskEarly("MES_b");
        if (asked)
        {
            lines.Observe(new LineRequested(0, "MES_c"));
        }
        lines.Observe(Shown("MES_c"));
        clock.Advance(TimeSpan.FromMinutes(1));

        Assert.Equal(["Bo: We wait.", "Cy: Look."], Said);
        Assert.False(announcer.Said[1].Interrupt);
    }

    [Fact]
    public void AnotherEarlyLineTakingItsPlaceLosesNeither()
    {
        AskEarly("MES_b");
        AskEarly("MES_c");
        lines.Observe(Shown("MES_c"));

        Assert.Equal(["Bo: We wait.", "Cy: Look."], Said);
    }

    [Fact]
    public void APopUpMeanwhileLeavesItWaiting()
    {
        AskEarly("MES_b");
        lines.Observe(Shown("MES_c", kind: 1));
        lines.Observe(Shown("MES_b"));

        Assert.Equal(["Cy: Look.", "Bo: We wait."], Said);
    }

    // The same line said moments before is no reason to drop the one that waited.
    [Fact]
    public void ALineSaidJustBeforeIsSaidAgainAfterItsWait()
    {
        lines.Observe(Shown("MES_b"));
        AskEarly("MES_b");
        lines.Observe(Shown("MES_b"));

        Assert.Equal(2, Said.Length);
    }

    // A choice's prompt is said by the choice as it opens, so its wait changes nothing.
    [Fact]
    public void AChoicesPromptKeptForLaterStaysSilent()
    {
        lines.Observe(new ChoiceRequested(0, "MES_b", "MES_c"));
        lines.Observe(Shown("MES_b", deferred: true));
        clock.Advance(TimeSpan.FromMinutes(1));

        Assert.Empty(Said);
    }

    // The prompt cuts off what is being said, so the kept line waits for the prompt's own show and follows it.
    [Fact]
    public void AChoiceOpeningMeanwhileDoesNotCutOffTheLine()
    {
        AskEarly("MES_b");
        lines.Observe(new ChoiceRequested(0, "MES_c", "MES_a"));
        Assert.Empty(Said);

        lines.Observe(Shown("MES_c"));

        Assert.Equal(["Bo: We wait."], Said);
        Assert.False(announcer.Said[0].Interrupt);
    }

    [Fact]
    public void ARequestTheWindowNeverAnswersIsSaidAlmostAtOnce()
    {
        lines.Observe(new LineRequested(0, "MES_b", LineStillUp: true));
        clock.Advance(EarlyLine.AnswerLimit);

        Assert.Equal(["Bo: We wait."], Said);
    }

    [Fact]
    public void ALineSaidAtTheLimitIsNotSaidAgainHoweverLateItsShow()
    {
        var speech = new UncutSpeech();
        var messages = new MessageLibrary();
        messages.Compiled(Scene);
        var waiting = new DialogueLines(
            messages,
            new DialogueAnnouncer(speech, new TextCleaner(TextCleanerRules.None), new DialogueHistory(), clock),
            clock, progress: speech, waitForShow: () => true);

        waiting.Observe(Shown("MES_b", deferred: true));
        clock.Advance(EarlyLine.Limit + TimeSpan.FromSeconds(20));
        waiting.Observe(Shown("MES_b"));

        Assert.Equal(1, speech.Said);
    }

    // It runs on a timer thread, where a throw would end the game.
    [Fact]
    public void AFailureSayingItAtTheLimitStaysInside()
    {
        var early = new EarlyLine(clock, _ => throw new InvalidOperationException());
        var messages = new MessageLibrary();
        messages.Compiled(Scene);
        early.Keep(messages.Find("MES_b")!, answered: true);

        clock.Advance(EarlyLine.Limit);

        Assert.Null(early.Take());
    }

    // With names only, a line that takes a kept one's place says its name behind it.
    [Fact]
    public void ANameAloneFollowsTheLineItTookThePlaceOf()
    {
        var messages = new MessageLibrary();
        messages.Compiled(Scene + "\n\n@MES_v\n{\n<NS>Dee<NE>\n<VOICE \"v_e01_001_000_00_c051\">\nGo.\n}");
        var named = new DialogueLines(
            messages,
            new DialogueAnnouncer(
                announcer, new TextCleaner(TextCleanerRules.None), new DialogueHistory(), clock,
                () => VoicedLinesMode.NameOnly),
            clock, waitForShow: () => true);

        named.Observe(Shown("MES_b", deferred: true));
        named.Observe(Shown("MES_v"));

        Assert.Equal(["Bo: We wait.", "Dee"], Said);
        Assert.False(announcer.Said[1].Interrupt);
    }

    private sealed class UncutSpeech : IAnnouncer, ISpeechProgress
    {
        public int Said { get; private set; }

        public long Cuts => 0;

        public bool? IsSpeaking() => null;

        public void Announce(Announcement announcement) => Said++;
    }

    [Fact]
    public void OffALineAskedForEarlyIsSaidAtTheRequest()
    {
        on = false;

        AskEarly("MES_b");

        Assert.Equal(["Bo: We wait."], Said);
    }
}
