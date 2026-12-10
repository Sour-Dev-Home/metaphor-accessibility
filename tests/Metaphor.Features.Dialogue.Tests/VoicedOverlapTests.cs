using Metaphor.Core.Announcements;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Dialogue.Tests;

/// <summary>The mod's speech over voiced dialogue (#1091). In the 2026-11-29 session's opening (game build 548ddc95...,
/// Steam 18330018), each voiced line's request and its voice cue came 2 ms apart (2107024 and 2107026 ms), and the
/// mod said "Scheming Man" on each one, so on Auto with English voice every voiced line had the name over its start.
/// Only a speaker change says it now. Holding speech until the voice ends needs the end signal, which is
/// [NEEDS VERIFICATION] (docs/findings/message-voice-play-path-static.md, live check). Made-up lines.</summary>
[Trait("Category", "Unit")]
public sealed class VoicedOverlapTests
{
    private const string Scene =
        "@MES_a\n{\n<NS>Ada<NE>\n<VOICE \"v_e01_001_000_00_c051\">\nOne.\n<WAIT>\n}\n" +
        "@MES_b\n{\n<NS>Ada<NE>\n<VOICE \"v_e01_002_000_00_c051\">\nTwo.\n<WAIT>\n}\n" +
        "@MES_c\n{\n<NS>Ada<NE>\n<VOICE \"v_e01_003_000_00_c051\">\nThree.\n<WAIT>\n}";

    private readonly RecordingAnnouncer announcer = new();
    private readonly MessageLibrary messages = new();

    [Theory]
    [InlineData(SpeakerNameLevel.OnChange)]
    [InlineData(SpeakerNameLevel.Always)]
    public void AutoWithEnglishVoiceNamesTheSpeakerOnceAcrossTheirVoicedLines(SpeakerNameLevel level)
    {
        messages.Compiled(Scene);
        var dialogue = new DialogueAnnouncer(
            announcer, new TextCleaner(TextCleanerRules.None), new DialogueHistory(), TimeProvider.System, () => VoicedLinesMode.Auto,
            () => VoiceLanguage.English)
        {
            SpeakerNames = () => level,
        };
        var lines = new DialogueLines(messages, dialogue, new FakeClock());

        lines.Observe(new LineRequested(0, "MES_a"));
        lines.Observe(new LineRequested(0, "MES_b"));
        lines.Observe(new LineRequested(0, "MES_c"));

        Assert.Equal(["Ada"], announcer.Said.Select(said => said.Text));
    }
}
