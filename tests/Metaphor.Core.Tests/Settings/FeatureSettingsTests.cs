using Metaphor.Core.Cues;
using Metaphor.Core.Settings;

namespace Metaphor.Core.Tests.Settings;

/// <summary>A toggle for every feature (#661): each feature and each cue has its own key in the settings file, on by
/// default, and key bindings are read by name. The feature projects' own keys are Metaphor.Settings.Tests' (#784);
/// these use <see cref="SampleFeature"/>.</summary>
[Trait("Category", "Unit")]
public sealed class FeatureSettingsTests
{
    private readonly List<string> logged = [];

    private ModSettings Parse(string json) => ModSettings.Parse(json, SampleSettings.Catalogue, logged.Add);

    [Fact]
    public void EveryCueHasItsOwnKeySpokenNameAndDescription()
    {
        var keys = Enum.GetValues<Cue>().Select(cue => SettingKey.Of(cue)).ToList();

        Assert.All(keys, key => Assert.False(string.IsNullOrWhiteSpace(key.Spoken)));
        Assert.All(keys, key => Assert.False(string.IsNullOrWhiteSpace(key.Description)));
        Assert.Equal(keys.Count, keys.Select(key => key.Path).Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void EveryFeatureAndCueIsOnByDefaultButTheNoticeAndStrikeCues()
    {
        Assert.All(SampleSettings.Catalogue.Features.Where(feature => !SettingKey.Of(feature).Testing),
            feature => Assert.True(ModSettings.Defaults.IsOn(feature)));
        // #2486, #2501: the enemy noticed, gave-up and strike-in-reach sounds are off until the file turns them on; the
        // rest play.
        Cue[] off = [Cue.EnemyNoticed, Cue.EnemyGaveUp, Cue.StrikeInReach];
        Assert.All(Enum.GetValues<Cue>().Except(off), cue => Assert.Equal(new CueSetting(true, 100), ModSettings.Defaults.Sound(cue)));
        Assert.All(off, cue => Assert.Equal(new CueSetting(false, 100), ModSettings.Defaults.Sound(cue)));
    }

    // The file's own word stands (#2486): a player who turned a cue on keeps it on, and one who only set its volume
    // gets the cue's default on or off with that volume.
    [Theory]
    [InlineData("""{ "sounds": { "enemyNoticed": { "on": true } } }""", true, 100)]
    [InlineData("""{ "sounds": { "enemyNoticed": { "on": false, "volume": 40 } } }""", false, 40)]
    [InlineData("""{ "sounds": { "enemyNoticed": { "volume": 40 } } }""", false, 40)]
    [InlineData("""{ "sounds": { "enemyNoticed": { "on": "yes" } } }""", false, 100)]
    [InlineData("""{ "sounds": { "enemyHit": { "volume": 40 } } }""", true, 40)]
    public void ASavedWordOnAnOffByDefaultCueIsKept(string file, bool on, int volume)
    {
        var cue = file.Contains("enemyHit", StringComparison.Ordinal) ? Cue.EnemyHit : Cue.EnemyNoticed;

        Assert.Equal(new CueSetting(on, volume), ModSettings.Parse(file, SampleSettings.Catalogue, _ => { }).Sound(cue));
    }

    // A feature held for a by-ear check ships in testing: off unless the file turns it on or the session does (#783).
    [Fact]
    public void ATestingFeatureIsOffByDefaultAndOnForASession()
    {
        var normal = ModSettings.Defaults;

        Assert.False(normal.IsOn(SampleFeature.Dialogue, markedTesting: true));
        Assert.True(normal.WithTesting(true).IsOn(SampleFeature.Dialogue, markedTesting: true));
        Assert.True(normal.IsOn(SampleFeature.Dialogue, markedTesting: false));
        Assert.False(normal.IsOn(SampleFeature.Fresh));
        Assert.True(normal.WithTesting(true).IsOn(SampleFeature.Fresh));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void AnExplicitSettingBeatsTheTestingDefault(bool session, bool explicitValue)
    {
        var settings = Parse($$"""{ "speech": { "dialogue": {{explicitValue.ToString().ToLowerInvariant()}} } }""")
            .WithTesting(session);

        Assert.Equal(explicitValue, settings.IsOn(SampleFeature.Dialogue, markedTesting: true));
    }

    [Fact]
    public void TheReloaderAppliesTheSessionSwitchToEveryFileItReads()
    {
        var reloader = new SettingsReloader(
            new Metaphor.Core.Announcements.RecordingAnnouncer(), SampleSettings.Catalogue, logged.Add, testingOn: true);

        reloader.Load(null);
        Assert.True(reloader.Current.IsOn(SampleFeature.Dialogue, markedTesting: true));
        reloader.Reload("{}");
        Assert.True(reloader.Current.IsOn(SampleFeature.Dialogue, markedTesting: true));
        Assert.False(new SettingsReloader(
                new Metaphor.Core.Announcements.RecordingAnnouncer(), SampleSettings.Catalogue, logged.Add).Current
            .IsOn(SampleFeature.Dialogue, markedTesting: true));
    }

    [Theory]
    [InlineData("""{ "speech": { "dialogue": false } }""", SampleFeature.Dialogue)]
    [InlineData("""{ "speech": { "menus": false } }""", SampleFeature.Menus)]
    [InlineData("""{ "field": { "nearby": false } }""", SampleFeature.Nearby)]
    public void AFeatureTurnsOffAloneFromItsKey(string json, SampleFeature off)
    {
        var settings = Parse(json);

        Assert.All(Enum.GetValues<SampleFeature>().Where(feature => !SettingKey.Of(feature).Testing),
            feature => Assert.Equal(feature != off, settings.IsOn(feature)));
        Assert.Empty(logged);
    }

    // The reader takes the keys it is given (#784): a feature it wasn't given is left at its default.
    [Fact]
    public void AKeyTheCatalogueDoesNotNameIsIgnored()
    {
        var settings = ModSettings.Parse("""{ "speech": { "dialogue": false } }""", SettingCatalogue.Empty, logged.Add);

        Assert.True(settings.IsOn(SampleFeature.Dialogue));
        Assert.Equal(ModSettings.Defaults, settings);
    }

    [Theory]
    [InlineData("""{ "speech": { "dialogue": "off" } }""", "speech.dialogue")]
    [InlineData("""{ "speech": { "dialogue": 0 } }""", "speech.dialogue")]
    [InlineData("""{ "speech": false }""", "speech")]
    public void AnUnusableToggleStaysOnWithALogLine(string json, string named)
    {
        var settings = Parse(json);

        Assert.True(settings.IsOn(SampleFeature.Dialogue));
        Assert.Contains(logged, line => line.Contains($"\"{named}\"", StringComparison.Ordinal));
    }

    [Fact]
    public void UnknownKeysInAGroupAreIgnored()
    {
        var settings = Parse("""{ "speech": { "battle": false }, "sounds": { "bell": false }, "keys": { "battle": { "note": 1 } } }""");

        Assert.Equal(ModSettings.Defaults, settings);
        Assert.Empty(logged);
    }

    [Fact]
    public void ACueTurnsOffOrChangesVolumeAlone()
    {
        var settings = Parse("""{ "sounds": { "allyHit": { "on": false }, "enemyHit": { "volume": 30 } } }""");

        Assert.Equal(new CueSetting(false, 100), settings.Sound(Cue.AllyHit));
        Assert.Equal(new CueSetting(true, 30), settings.Sound(Cue.EnemyHit));
        Assert.Empty(logged);
    }

    [Theory]
    [InlineData("""{ "sounds": { "allyHit": { "volume": 101 } } }""", "sounds.allyHit.volume")]
    [InlineData("""{ "sounds": { "allyHit": { "on": "no" } } }""", "sounds.allyHit.on")]
    [InlineData("""{ "sounds": { "allyHit": true } }""", "sounds.allyHit")]
    public void AnUnusableCueValueKeepsItsDefaultWithALogLine(string json, string named)
    {
        var settings = Parse(json);

        Assert.Equal(new CueSetting(true, 100), settings.Sound(Cue.AllyHit));
        Assert.Contains(logged, line => line.Contains($"\"{named}\"", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("R", 0x52)]
    [InlineData("r", 0x52)]
    [InlineData("7", 0x37)]
    [InlineData("F5", 0x74)]
    [InlineData("none", 0)]
    public void AKeyIsReadByName(string name, int code)
    {
        var settings = Parse($$"""{ "keys": { "dialogue": { "repeatKey": "{{name}}" } } }""");

        Assert.Equal(code, settings.Binding("dialogue", "repeatKey", -1));
        Assert.Empty(logged);
    }

    // Bits of the game's pad mask, game build 548ddc95 (Steam build 18330018):
    // docs/raw-sources/pad-and-keyboard-state-2026-11-16.md.
    [Theory]
    [InlineData("X", 0x8000)]
    [InlineData("lb+rb", 0x0C00)]
    [InlineData("LB + DpadDown", 0x0440)]
    [InlineData("none", 0)]
    public void ButtonsAreReadByName(string names, int mask)
    {
        var settings = Parse($$"""{ "keys": { "dialogue": { "readerButtons": "{{names}}" } } }""");

        Assert.Equal(mask, settings.Binding("dialogue", "readerButtons", -1));
        Assert.Empty(logged);
    }

    [Theory]
    [InlineData("repeatKey", "\"Ctrl\"")]
    [InlineData("repeatKey", "82")]
    [InlineData("readerButtons", "\"LB+Z\"")]
    [InlineData("readerButtons", "\"\"")]
    public void AnUnusableBindingFallsBackToTheDefaultWithALogLine(string name, string value)
    {
        var settings = Parse($$"""{ "keys": { "dialogue": { "{{name}}": {{value}} } } }""");

        Assert.Equal(-1, settings.Binding("dialogue", name, -1));
        Assert.Contains(logged, line => line.Contains($"\"keys.dialogue.{name}\"", StringComparison.Ordinal));
    }

    [Fact]
    public void ABindingNotInTheFileIsTheDefault()
    {
        Assert.Equal(0x54, ModSettings.Defaults.Binding("dialogue", "readerKey", 0x54));
    }

    [Fact]
    public void TheSameFileReadTwiceGivesEqualSettings()
    {
        const string json = """
            { "speech": { "menus": false }, "sounds": { "allyHit": { "volume": 20 } },
              "keys": { "field": { "nearbyKey": "M" } } }
            """;

        Assert.Equal(Parse(json), Parse(json));
        Assert.NotEqual(ModSettings.Defaults, Parse(json));
    }
}
