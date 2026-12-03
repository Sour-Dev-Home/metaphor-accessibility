using Metaphor.Core.Announcements;
using Metaphor.Core.Settings;

namespace Metaphor.Core.Tests.Settings;

/// <summary>Applying the settings file at start and on each change (#104): a new value is announced, an unchanged one
/// is not.</summary>
[Trait("Category", "Unit")]
public sealed class SettingsReloaderTests
{
    private readonly RecordingAnnouncer announcer = new();
    private readonly List<string> logged = [];

    private SettingsReloader Reloader() => new(announcer, SampleSettings.Catalogue, logged.Add);

    // What was said, without the speech policy's kind and set (#1385), which their own test checks.
    private List<Announcement> Plain => [.. announcer.Said.Select(said => said with { Kind = null, Set = null })];

    // In the order the settings reference lists them, which the modules' keys set (#784), whatever the enums' order.
    [Fact]
    public void ChangedFeaturesAreSaidInTheCataloguesOrder()
    {
        var reloader = new SettingsReloader(announcer, SettingCatalogue.Of<Backwards>(), logged.Add);
        reloader.Load("{}");

        reloader.Reload("""{ "speech": { "late": false, "early": false } }""");

        Assert.Equal(
            [new Announcement("Early: off.", Interrupt: true), new Announcement("Late: off.", Interrupt: false)],
            Plain);
    }

    // #664: a changed choice is said by its name and level.
    [Fact]
    public void AChangedChoiceIsSaidByNameAndLevel()
    {
        var reloader = new SettingsReloader(announcer, SettingCatalogue.From([], [SpokenChoices.Positions]), logged.Add);
        reloader.Load("{}");

        reloader.Reload("""{ "speech": { "positions": "firstFocus" } }""");

        Assert.Equal([new Announcement("Positions: first focus only.", Interrupt: true)], Plain);
    }

    private enum Backwards
    {
        [SettingKey("speech", "late", "Late", Order = 2)]
        Late,

        [SettingKey("speech", "early", "Early", Order = 1)]
        Early,
    }

    [Fact]
    public void StartsWithDefaults()
    {
        Assert.Equal(VoicedLinesMode.Auto, Reloader().Current.VoicedLines);
    }

    [Fact]
    public void TheStartingValueIsAppliedWithoutAnnouncing()
    {
        var reloader = Reloader();

        reloader.Load("""{ "voicedLines": "nothing" }""");

        Assert.Equal(VoicedLinesMode.Nothing, reloader.Current.VoicedLines);
        Assert.Empty(Plain);
    }

    [Theory]
    [InlineData("auto", "Voiced lines: auto.")]
    [InlineData("nameOnly", "Voiced lines: name only.")]
    [InlineData("fullLine", "Voiced lines: full line.")]
    [InlineData("nothing", "Voiced lines: nothing.")]
    public void AChangeIsAnnounced(string value, string said)
    {
        var reloader = Reloader();
        reloader.Load("""{ "voicedLines": "fullLine" }""");
        if (value == "fullLine")
        {
            reloader.Load("""{ "voicedLines": "nothing" }""");
        }
        var before = announcer.Said.Count;

        reloader.Reload($$"""{ "voicedLines": "{{value}}" }""");

        Assert.Equal(new Announcement(said, Interrupt: true), Plain[before]);
    }

    [Fact]
    public void AnUnchangedValueIsNotAnnounced()
    {
        var reloader = Reloader();
        reloader.Load("""{ "voicedLines": "nameOnly" }""");

        reloader.Reload("""{ "voicedLines": "nameOnly" }""");

        Assert.Empty(Plain);
    }

    [Fact]
    public void ADeletedFileGoesBackToDefaultsAndSaysSo()
    {
        var reloader = Reloader();
        reloader.Load("""{ "voicedLines": "nothing" }""");

        reloader.Reload(null);

        Assert.Equal(VoicedLinesMode.Auto, reloader.Current.VoicedLines);
        Assert.Equal([new Announcement("Voiced lines: auto.", Interrupt: true)], Plain);
    }

    [Theory]
    [InlineData(false, "Update check: off.")]
    [InlineData(true, "Update check: on.")]
    public void AChangedUpdateCheckIsAnnounced(bool value, string said)
    {
        var reloader = Reloader();
        reloader.Load($$"""{ "checkForUpdates": {{(!value).ToString().ToLowerInvariant()}} }""");

        reloader.Reload($$"""{ "checkForUpdates": {{value.ToString().ToLowerInvariant()}} }""");

        Assert.Equal(value, reloader.Current.CheckForUpdates);
        Assert.Equal([new Announcement(said, Interrupt: true)], Plain);
    }

    // Both said, the second after the first.
    [Fact]
    public void TwoChangesAreBothAnnounced()
    {
        var reloader = Reloader();

        reloader.Reload("""{ "voicedLines": "nothing", "checkForUpdates": false }""");

        Assert.Equal(
            [new Announcement("Voiced lines: nothing.", Interrupt: true), new Announcement("Update check: off.", Interrupt: false)],
            Plain);
    }

    [Fact]
    public void TurningSoundCuesOffOrOnIsSaid()
    {
        var reloader = Reloader();
        reloader.Load("{}");

        reloader.Reload("""{ "soundCues": false }""");
        reloader.Reload("""{ "soundCues": true }""");

        Assert.Equal(
            [new Announcement("Sound cues: off.", Interrupt: true), new Announcement("Sound cues: on.", Interrupt: true)],
            Plain);
    }

    [Fact]
    public void ANewSoundCueVolumeIsSaid()
    {
        var reloader = Reloader();
        reloader.Load("{}");

        reloader.Reload("""{ "soundCueVolume": 80 }""");

        Assert.Equal(80, reloader.Current.SoundCueVolume);
        Assert.Equal([new Announcement("Sound cue volume: 80.", Interrupt: true)], Plain);
    }

    [Fact]
    public void SeveralChangesAreSaidInTurnTheFirstInterrupting()
    {
        var reloader = Reloader();
        reloader.Load("{}");

        reloader.Reload("""{ "voicedLines": "nothing", "soundCues": false, "soundCueVolume": 20 }""");

        Assert.Equal(
            [
                new Announcement("Voiced lines: nothing.", Interrupt: true),
                new Announcement("Sound cues: off.", Interrupt: false),
                new Announcement("Sound cue volume: 20.", Interrupt: false),
            ],
            Plain);
    }

    [Fact]
    public void AReloadsLinesAreNoticesSentAsOneSetAndTheNextReloadIsAnother()
    {
        var reloader = Reloader();
        reloader.Load("{}");

        reloader.Reload("""{ "voicedLines": "nothing", "soundCues": false }""");
        reloader.Reload("""{ "voicedLines": "auto", "soundCues": false }""");

        Assert.Equal(3, announcer.Said.Count);
        Assert.All(announcer.Said, said => Assert.Equal(SpeechKind.Notice, said.Kind)); // #1385
        Assert.NotNull(announcer.Said[0].Set);
        Assert.Same(announcer.Said[0].Set, announcer.Said[1].Set);
        Assert.NotSame(announcer.Said[1].Set, announcer.Said[2].Set);
        Assert.Equal(announcer.Said[1].Set!.Source, announcer.Said[2].Set!.Source);
    }

    [Fact]
    public void ABrokenFileFallsBackToDefaultsAndLogs()
    {
        var reloader = Reloader();
        reloader.Load("""{ "voicedLines": "nothing" }""");

        reloader.Reload("{ oops");

        Assert.Equal(VoicedLinesMode.Auto, reloader.Current.VoicedLines);
        Assert.Single(logged);
    }
}
