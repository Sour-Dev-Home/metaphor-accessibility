using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Dialogue.Tests;

/// <summary>#2528: a narrator's card isn't read over its own voice. On 2026-12-30 (game build 548ddc95…) one came as
/// <c>MsgWindowShowLine kind=2</c> and its clip's cue 2 ms later (docs/findings/voice-clip-families.md, "The narrator's
/// cards"). Made-up lines on the real clips, wired as the module wires them.</summary>
[Trait("Category", "Unit")]
public sealed class NarratorCardVoiceTests
{
    private const long Message = 0x1315afe20;

    private const string Files =
        "@Card\n{\n<NS>Ada<NE>\n<VOICE \"v_co_51220_c051\">\nThe day begins.\n<WAIT>\n}\n" +
        "@Count\n{\n<NS>Ada<NE>\n<BUSTUP 0 0 0>\n<VOICE \"v_co_51309_c051\">\nIt comes closer... 5 days left.\n<WAIT>\n}\n" +
        "@Bark\n{\n<NS>Ada<NE>\n<VOICE \"v_co_51004_c051\">\nA bark.\n<WAIT>\n}\n" +
        "@Silent\n{\n<NS>Ada<NE>\nNo voice.\n<WAIT>\n}";

    private readonly RecordingAnnouncer output = new();
    private readonly MessageLibrary messages = new();
    private readonly DialogueHistory history = new();
    private readonly FakeClock clock = new();
    private readonly DialogueAnnouncer dialogue;
    private readonly DialogueLines lines;
    private readonly DialogueControls controls;
    private VoicedLinesMode mode = VoicedLinesMode.Auto;
    private VoiceLanguage voice = VoiceLanguage.English;
    private int stops;

    public NarratorCardVoiceTests()
    {
        messages.Compiled(Files);
        var speech = new StoppableAnnouncer(output, () => stops++);
        var window = speech.Source();
        var reader = new DialogueReader(speech);
        dialogue = new DialogueAnnouncer(
            window.Through(reader), new TextCleaner(TextCleanerRules.None), history, clock, () => mode, () => voice)
        {
            AfterWindow = reader,
        };
        lines = new DialogueLines(messages, dialogue, clock, () => true);
        controls = new DialogueControls(
            DialogueBindings.Default, history, reader, window.Through(speech), dialogue.EndConversation, window);
    }

    private string[] Said => [.. output.Said.Select(line => line.Text)];

    private void Show(string label)
    {
        lines.Observe(new LineShown(2, MessageLibrary.LabelHash(label)));
        controls.WindowRead(Message);
    }

    [Fact]
    public void ACardWithItsOwnVoiceIsNotReadButTheRepeatKeyStillHasIt()
    {
        Show("Card");
        controls.WindowRead(0);

        Assert.Empty(Said);
        Assert.Equal(1, history.Recorded);
    }

    [Theory]
    [InlineData("Bark", "A bark.")]
    [InlineData("Silent", "No voice.")]
    public void ACardWithoutAVoiceOfItsOwnIsRead(string label, string text)
    {
        Show(label);

        Assert.Equal([text], Said);
    }

    [Fact]
    public void WithJapaneseVoiceTheCardIsRead()
    {
        voice = VoiceLanguage.Japanese;

        Show("Card");
        Show("Count");

        Assert.Equal(["The day begins.", "It comes closer... 5 days left."], Said);
    }

    [Theory]
    [InlineData(VoicedLinesMode.Auto)]
    [InlineData(VoicedLinesMode.Nothing)]
    public void ADayCountTheVoiceCannotSayIsSaidOnceTheCardClosesAndIsNotStopped(VoicedLinesMode voiced)
    {
        mode = voiced;
        Show("Count");
        Assert.Empty(Said);

        controls.WindowRead(0);
        clock.Advance(DialogueAnnouncer.HoldLimit * 2);

        Assert.Equal(["5 days left."], Said);
        Assert.False(output.Said[0].Interrupt);
        Assert.Equal(0, stops);
    }

    [Fact]
    public void ADayCountIsSaidAfterAWhileWhenTheCloseIsNeverRead()
    {
        Show("Count");

        clock.Advance(DialogueAnnouncer.HoldLimit);

        Assert.Equal(["5 days left."], Said);
    }

    [Fact]
    public void ADayCountSaidWhileTheCardIsUpIsNotStoppedByItsClose()
    {
        Show("Count");
        clock.Advance(DialogueAnnouncer.HoldLimit);
        controls.WindowRead(Message);

        controls.WindowRead(0);

        Assert.Equal(["5 days left."], Said);
        Assert.Equal(0, stops);
    }

    [Theory]
    [InlineData(0)] // A dialogue line, which interrupts when nothing is held.
    [InlineData(2)]
    public void TheNextLineSaysAHeldDayCountFirstAndDoesNotCutIt(int kind)
    {
        Show("Count");
        lines.Observe(new LineShown(kind, MessageLibrary.LabelHash("Silent")));

        Assert.Equal("5 days left.", Said[0]);
        Assert.EndsWith("No voice.", Said[1], StringComparison.Ordinal);
        Assert.False(output.Said[1].Interrupt);
    }

    // #1091's rule for any voiced line: the name, not the words.
    [Fact]
    public void AGameOverLineSaysItsSpeakerOnly()
    {
        messages.Compiled("@MES_GAMEOVER_000_000\n{\n<NS>Ada<NE>\n<VOICE \"v_co_51300_c051\">\nIs this the end?\n<WAIT>\n}");
        var screen = new GameOverScreen(messages, dialogue, output, new LastInputDevice());

        screen.Observe(new LineShown(2, MessageLibrary.LabelHash("MES_GAMEOVER_000_000")));

        Assert.Equal(["Ada"], Said);
    }
}
