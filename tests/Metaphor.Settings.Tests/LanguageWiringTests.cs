using Metaphor.Composition;
using Metaphor.Core.Announcements;
using Metaphor.Core.Cues;
using Metaphor.Core.Menus;
using Metaphor.Core.Messages;
using Metaphor.Core.Settings;
using Metaphor.Features.Dialogue;

namespace Metaphor.Settings.Tests;

/// <summary>The voice and text language reads (#538, #1178), composed as the mod composes them: the game reads the hook
/// layer hands over (<see cref="GameReads.VoiceLanguage"/>, <see cref="GameReads.TextLanguage"/>) reach the feature
/// context, and the movie subtitles the dialogue module builds say a line only when the two differ. Each test fails if
/// one wiring line between the reads and the subtitles is dropped or swapped.</summary>
[Trait("Category", "Unit")]
public sealed class LanguageWiringTests
{
    private const string Movie = "event/e01_001_001.msg";

    [Theory]
    [InlineData(VoiceLanguage.Japanese, TextLanguage.French)]
    [InlineData(VoiceLanguage.English, TextLanguage.German)]
    public void TheContextHoldsTheLanguagesTheGameReadsGive(VoiceLanguage voice, TextLanguage text)
    {
        var composed = Compose(voice, text, "{}", new RecordingAnnouncer());

        Assert.Equal(voice, composed.Context.VoiceLanguage());
        Assert.Equal(text, composed.Context.TextLanguage());
    }

    [Theory]
    [InlineData(VoiceLanguage.Japanese, TextLanguage.English, true)]
    [InlineData(VoiceLanguage.Japanese, TextLanguage.Japanese, false)]
    [InlineData(VoiceLanguage.English, TextLanguage.Japanese, true)]
    [InlineData(VoiceLanguage.English, TextLanguage.English, false)]
    public void TheMovieSubtitlesAreSaidOnlyWhenTheReadVoiceDiffersFromTheReadText(
        VoiceLanguage voice, TextLanguage text, bool said)
    {
        var announcer = new RecordingAnnouncer();
        var composed = Compose(voice, text, """{"speech":{"movieSubtitles":true}}""", announcer);

        composed.Events.Compiled(new MessageFileCompiled(
            Movie, 40, "@MES_opening_001\n{\n<NS>Louis<NE>\nOpening line.\n}\n"));
        composed.Context.Layouts.Played(new LayoutAnimation(MovieSubtitles.Layout, MovieSubtitles.LineFadesOut));

        Assert.Equal(said, announcer.Said.Any(a => a.Text.Contains("Opening line.", StringComparison.Ordinal)));
    }

    private static ComposedMod Compose(
        VoiceLanguage voice, TextLanguage text, string settingsFile, RecordingAnnouncer announcer)
    {
        var modules = FeatureModules.Create();
        var settings = new SettingsReloader(announcer, SettingCatalogue.From(modules), _ => { });
        settings.Load(settingsFile);
        return ModComposition.Compose(
            modules, FakeReads.Make() with { VoiceLanguage = () => voice, TextLanguage = () => text },
            new StoppableAnnouncer(announcer, () => { }), new SilentCuePlayer(), settings, report: null, log: null,
            modFolder: Path.Combine(Path.GetTempPath(), "metaphor-composition-test-no-such-folder"));
    }
}
