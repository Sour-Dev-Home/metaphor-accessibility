using Metaphor.Core.Announcements;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Dialogue.Tests;

/// <summary>When a line says its speaker (#664, <c>speech.speakerNames</c>): on change, as before; on every line; or on
/// none. Made-up lines only.</summary>
[Trait("Category", "Unit")]
public sealed class SpeakerNamesTests
{
    private readonly RecordingAnnouncer announcer = new();

    private DialogueAnnouncer Dialogue(string? file, VoicedLinesMode voiced = VoicedLinesMode.FullLine)
    {
        var settings = ModSettings.Parse(file, SettingCatalogue.From([], [DialogueSettings.SpeakerNames]), _ => { });
        return new DialogueAnnouncer(
            announcer, new TextCleaner(TextCleanerRules.None), new DialogueHistory(), () => voiced)
        {
            SpeakerNames = () => (SpeakerNameLevel)DialogueSettings.SpeakerNames.From(settings),
        };
    }

    private static string File(string level) => $$"""{ "speech": { "speakerNames": "{{level}}" } }""";

    private IEnumerable<string> Said() => announcer.Said.Select(said => said.Text);

    [Fact]
    public void WithoutTheSettingTheNameIsSaidOnTheFirstLineAndWhenItChanges()
    {
        var dialogue = Dialogue(null);

        dialogue.Show("Ada", "One.");
        dialogue.Show("Ada", "Two.");
        dialogue.Show("Bo", "Three.");

        Assert.Equal(["Ada: One.", "Two.", "Bo: Three."], Said());
    }

    [Fact]
    public void AlwaysSaysTheNameOnEveryLine()
    {
        var dialogue = Dialogue(File("always"));

        dialogue.Show("Ada", "One.");
        dialogue.Show("Ada", "Two.");

        Assert.Equal(["Ada: One.", "Ada: Two."], Said());
    }

    // #1090: with always, each voiced line of a name-only conversation said the name alone ("Scheming Man" 11 times in
    // 7 s, 2026-11-29 session). There's no line to attach it to, so it is said only when the speaker changes.
    [Fact]
    public void AlwaysNamesANameOnlyVoicedLineOnlyWhenTheSpeakerChanges()
    {
        var dialogue = Dialogue(File("always"), VoicedLinesMode.NameOnly);

        dialogue.Show("Ada", "<VOICE \"v_e01_001_000_00_c051\">\nOne.");
        dialogue.Show("Ada", "<VOICE \"v_e01_002_000_00_c051\">\nTwo.");
        dialogue.Show("Ada", "<VOICE \"v_e01_003_000_00_c051\">\nThree.");
        dialogue.Show("Bo", "<VOICE \"v_e01_004_000_00_c051\">\nFour.");

        Assert.Equal(["Ada", "Bo"], Said());
    }

    [Fact]
    public void AlwaysStillNamesAnUnvoicedLineInANameOnlyConversation()
    {
        var dialogue = Dialogue(File("always"), VoicedLinesMode.NameOnly);

        dialogue.Show("Ada", "<VOICE \"v_e01_001_000_00_c051\">\nOne.");
        dialogue.Show("Ada", "Two.");

        Assert.Equal(["Ada", "Ada: Two."], Said());
    }

    [Fact]
    public void NeverSaysTheLineAlone()
    {
        var dialogue = Dialogue(File("never"));

        dialogue.Show("Ada", "One.");
        dialogue.Show("Bo", "Two.");

        Assert.Equal(["One.", "Two."], Said());
    }
}
