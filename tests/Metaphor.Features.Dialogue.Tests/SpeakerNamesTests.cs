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

    [Fact]
    public void NeverSaysTheLineAlone()
    {
        var dialogue = Dialogue(File("never"));

        dialogue.Show("Ada", "One.");
        dialogue.Show("Bo", "Two.");

        Assert.Equal(["One.", "Two."], Said());
    }
}
