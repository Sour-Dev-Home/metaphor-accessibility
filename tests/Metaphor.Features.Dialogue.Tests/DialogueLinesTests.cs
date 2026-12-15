using Metaphor.Core.Announcements;
using Metaphor.Core.Messages;

namespace Metaphor.Features.Dialogue.Tests;

/// <summary>The game asks for a line by its label (#56): what the player hears, checked through the recording
/// announcer.</summary>
[Trait("Category", "Unit")]
public sealed class DialogueLinesTests
{
    private const string Scene = "@MES_a\n{\n<NS>Ada<NE>\n<VOICE \"v_e01_001_000_00_c051\">\nThe bridge is out.\n<WAIT>\n}";

    private readonly RecordingAnnouncer announcer = new();
    private readonly MessageLibrary messages = new();

    private readonly FakeClock clock = new();

    private DialogueLines Lines() =>
        new(messages, new DialogueAnnouncer(announcer, new TextCleaner(TextCleanerRules.None), new DialogueHistory(), clock),
            clock);

    [Fact]
    public void ARequestedLineIsSpokenWithItsSpeaker()
    {
        messages.Compiled(Scene);

        Lines().Observe(new LineRequested(0, "MES_a"));

        Assert.Equal([new Announcement("Ada: The bridge is out.", Interrupt: true) { Kind = SpeechKind.Dialogue }], announcer.Said);
    }

    // Kinds 1 and 2 come from the system message, subtitle and narration wrappers
    // (docs/raw-sources/msg-request-functions-2026-11-16.md); what they show is unverified, so they stay silent.
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void OnlyKindZeroIsSpoken(int kind)
    {
        messages.Compiled(Scene);

        Lines().Observe(new LineRequested(kind, "MES_a"));

        Assert.Empty(announcer.Said);
    }

    // #1974: the values are put in as the line is asked for, or as the window shows it, whatever its kind.
    [Fact]
    public void ARequestedLineAndAnyShownKindHaveTheirValuesPutIn()
    {
        messages.Compiled("@A\n{\nOne <V 0>.\n}\n\n@B\n{\nTwo <V 0>.\n}\n\n@C\n{\nThree <V 0>.\n}");
        var value = 0;
        var lines = new DialogueLines(
            messages,
            new DialogueAnnouncer(announcer, new TextCleaner(TextCleanerRules.None), new DialogueHistory(), clock),
            clock, narrationOn: () => true, fill: text => text.Replace("<V 0>", $"{++value}", StringComparison.Ordinal));

        lines.Observe(new LineRequested(0, "A"));
        lines.Observe(new LineShown(0, MessageLibrary.LabelHash("A")));
        lines.Observe(new LineShown(1, MessageLibrary.LabelHash("B")));
        lines.Observe(new LineShown(2, MessageLibrary.LabelHash("C")));

        Assert.Equal(["One 1.", "Two 2.", "Three 3."], announcer.Said.Select(said => said.Text));
    }

    [Fact]
    public void ALabelNoCompiledFileHasSaysNothing()
    {
        Lines().Observe(new LineRequested(0, "MES_missing"));

        Assert.Empty(announcer.Said);
    }

    // #526: some event scenes put lines in the window without asking for them by label; the window's call carries the
    // label's MD5 (docs/raw-sources/msg-window-show-line-2026-11-20.md).
    [Fact]
    public void ALineShownWithoutARequestIsSpoken()
    {
        messages.Compiled(Scene);

        Lines().Observe(new LineShown(0, MessageLibrary.LabelHash("MES_a")));

        Assert.Equal([new Announcement("Ada: The bridge is out.", Interrupt: true) { Kind = SpeechKind.Dialogue }], announcer.Said);
    }

    [Fact]
    public void ARequestedLineIsSpokenOnceWhenTheWindowShowsIt()
    {
        messages.Compiled(Scene);
        var lines = Lines();

        lines.Observe(new LineRequested(0, "MES_a"));
        lines.Observe(new LineShown(0, MessageLibrary.LabelHash("MES_a")));

        Assert.Single(announcer.Said);
    }

    [Fact]
    public void TheSameLineShownAgainWithoutARequestIsSpokenAgain()
    {
        messages.Compiled(Scene);
        var lines = Lines();

        lines.Observe(new LineRequested(0, "MES_a"));
        lines.Observe(new LineShown(0, MessageLibrary.LabelHash("MES_a")));
        clock.Advance(TimeSpan.FromSeconds(3));
        lines.Observe(new LineShown(0, MessageLibrary.LabelHash("MES_a")));

        Assert.Equal(2, announcer.Said.Count);
    }

    // #622: the save screen's "Save complete" pop-up is a system message (kind 1) the window shows with no request
    // (docs/raw-sources/save-complete-popup-session-2026-11-22.md).
    [Fact]
    public void ASystemMessageShownIsSpoken()
    {
        messages.Compiled("@SYS_a\n{\nAll done.\n<WAIT>\n}");

        Lines().Observe(new LineShown(1, MessageLibrary.LabelHash("SYS_a")));

        Assert.Equal([new Announcement("All done.", Interrupt: true) { Kind = SpeechKind.Dialogue }], announcer.Said);
    }

    // The game shows some lines twice, 37 to 100 ms apart (#740); the repeat would be spoken without the speaker's
    // name and cut off the named line.
    [Fact]
    public void ALineShownAgainWithinAFewHundredMillisecondsIsNotSpokenAgain()
    {
        messages.Compiled(Scene);
        var lines = Lines();

        lines.Observe(new LineRequested(0, "MES_a"));
        lines.Observe(new LineShown(0, MessageLibrary.LabelHash("MES_a")));
        clock.Advance(TimeSpan.FromMilliseconds(95));
        lines.Observe(new LineShown(0, MessageLibrary.LabelHash("MES_a")));

        Assert.Equal([new Announcement("Ada: The bridge is out.", Interrupt: true) { Kind = SpeechKind.Dialogue }], announcer.Said);
    }

    [Fact]
    public void AShownLineRepeatedQuicklyIsNotSpokenAgainWithoutARequest()
    {
        messages.Compiled(Scene);
        var lines = Lines();

        lines.Observe(new LineShown(0, MessageLibrary.LabelHash("MES_a")));
        clock.Advance(TimeSpan.FromMilliseconds(95));
        lines.Observe(new LineShown(0, MessageLibrary.LabelHash("MES_a")));

        Assert.Single(announcer.Said);
    }

    // Kind 2 stays silent unless the narration setting is on (#908, NarrationLinesTests).
    [Fact]
    public void ASubtitleShownSaysNothing()
    {
        messages.Compiled(Scene);

        Lines().Observe(new LineShown(2, MessageLibrary.LabelHash("MES_a")));

        Assert.Empty(announcer.Said);
    }

    [Fact]
    public void AShownHashNoCompiledFileHasSaysNothing()
    {
        Lines().Observe(new LineShown(0, MessageLibrary.LabelHash("MES_missing")));

        Assert.Empty(announcer.Said);
    }

    // #1989: the game shows a reply's line, and shows it again 1.9 to 3.4 s later when the real show comes; the second
    // saying has no speaker, and cuts off the first.
    private (DialogueLines Lines, DialogueAnnouncer Dialogue, CountingSpeech Speech) Counted()
    {
        var speech = new CountingSpeech();
        var dialogue = new DialogueAnnouncer(speech, new TextCleaner(TextCleanerRules.None), new DialogueHistory(), clock);
        return (new DialogueLines(messages, dialogue, clock, progress: speech), dialogue, speech);
    }

    private static LineShown Shown(string label) => new(0, MessageLibrary.LabelHash(label));

    [Fact]
    public void ALineShownAgainSecondsLaterWithNothingCutInBetweenIsNotSaidAgain()
    {
        messages.Compiled(Scene);
        var (lines, _, speech) = Counted();

        lines.Observe(new LineRequested(0, "MES_a"));
        lines.Observe(Shown("MES_a"));
        clock.Advance(TimeSpan.FromMilliseconds(1892));
        lines.Observe(Shown("MES_a"));

        Assert.Single(speech.Said);
    }

    [Fact]
    public void ALateRepeatIsSaidWhenSomethingCutTheFirstSaying()
    {
        messages.Compiled(Scene);
        var (lines, _, speech) = Counted();

        lines.Observe(new LineRequested(0, "MES_a"));
        lines.Observe(Shown("MES_a"));
        speech.Announce(new Announcement("A menu.", Interrupt: true));
        clock.Advance(TimeSpan.FromMilliseconds(1892));
        lines.Observe(Shown("MES_a"));

        Assert.Equal(3, speech.Said.Count);
    }

    [Fact]
    public void ALateRepeatIsSaidAfterTheConversationBrokeOrTooLongAfter()
    {
        messages.Compiled(Scene);
        var (lines, dialogue, speech) = Counted();

        lines.Observe(new LineRequested(0, "MES_a"));
        lines.Observe(Shown("MES_a"));
        dialogue.EndConversation();
        clock.Advance(TimeSpan.FromSeconds(2));
        lines.Observe(Shown("MES_a"));
        clock.Advance(TimeSpan.FromSeconds(6));
        lines.Observe(Shown("MES_a"));

        Assert.Equal(3, speech.Said.Count);
    }

    [Fact]
    public void ALateRepeatIsSaidWhenTheSpeechCannotCountItsCuts()
    {
        messages.Compiled(Scene);
        var lines = Lines();

        lines.Observe(new LineRequested(0, "MES_a"));
        lines.Observe(Shown("MES_a"));
        clock.Advance(TimeSpan.FromSeconds(2));
        lines.Observe(Shown("MES_a"));

        Assert.Equal(2, announcer.Said.Count);
    }

    [Fact]
    public void ALineShownAgainAfterAnotherLineIsSaidAgain()
    {
        messages.Compiled(Scene + "\n\n@MES_b\n{\nIt holds.\n}");
        var (lines, _, speech) = Counted();

        lines.Observe(Shown("MES_a"));
        lines.Observe(Shown("MES_b"));
        clock.Advance(TimeSpan.FromSeconds(2));
        lines.Observe(Shown("MES_a"));

        Assert.Equal(3, speech.Said.Count);
    }

    [Fact]
    public void ALineAskedForAgainSecondsLaterIsSaidAgain()
    {
        messages.Compiled(Scene);
        var (lines, _, speech) = Counted();

        lines.Observe(new LineRequested(0, "MES_a"));
        lines.Observe(Shown("MES_a"));
        clock.Advance(TimeSpan.FromSeconds(2));
        lines.Observe(new LineRequested(0, "MES_a"));

        Assert.Equal(2, speech.Said.Count);
    }

    [Fact]
    public void ASystemMessageShownAgainSecondsLaterIsSaidAgain()
    {
        messages.Compiled(Scene);
        var (lines, _, speech) = Counted();

        lines.Observe(new LineShown(1, MessageLibrary.LabelHash("MES_a")));
        clock.Advance(TimeSpan.FromSeconds(2));
        lines.Observe(new LineShown(1, MessageLibrary.LabelHash("MES_a")));

        Assert.Equal(2, speech.Said.Count);
    }

    private sealed class CountingSpeech : IAnnouncer, ISpeechProgress
    {
        public List<Announcement> Said { get; } = [];

        public long Cuts { get; private set; }

        public bool? IsSpeaking() => null;

        public void Announce(Announcement announcement)
        {
            Said.Add(announcement);
            if (announcement.Interrupt)
            {
                Cuts++;
            }
        }
    }
}
