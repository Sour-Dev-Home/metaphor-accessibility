using Metaphor.Core.Cues;
using Metaphor.Core.Settings;
using Metaphor.Features.Menus;

namespace Metaphor.Settings.Tests;

/// <summary>"Hear the sounds" against every module's settings (#2487): each row's settings exist, its help names them, and
/// it says "off" exactly when they don't let the sound play.</summary>
[Trait("Category", "Unit")]
public sealed class SoundLibrarySwitchesTests
{
    private static readonly SettingCatalogue Catalogue = SettingCatalogue.From(SettingsReference.AllFeatures.Modules());
    private static readonly IReadOnlyList<PlayerSetting> Rows =
        new SoundLibrary(new SilentCuePlayer(), catalogue: Catalogue).Rows();

    // The field plays the pulse through the 3D audio while that is on, and so must its row (#2487).
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheEnemyPulseRowFollowsThe3DAudioSetting(bool on)
    {
        var settings = ModSettings.Parse($$"""{ "field": { "hrtf": {{(on ? "true" : "false")}} } }""", Catalogue, _ => { });
        var cues = new HeldCues();

        new SoundLibrary(cues, settings: () => settings, catalogue: Catalogue)
            .Play(SoundLibraryEntries.All.Single(entry => entry.Spoken == "Enemy pulse"));

        Assert.Equal(on, Assert.Single(cues.Held).Hrtf);
    }

    private sealed class HeldCues : ICuePlayer
    {
        public List<HeldTone> Held { get; } = [];

        public void Play(Cue cue)
        {
        }

        public void Play(Cue cue, double pan)
        {
        }

        public void Hold(ToneChannel channel, HeldTone tone) => Held.Add(tone);

        public void Silence(ToneChannel channel)
        {
        }
    }

    private static PlayerSetting Row(string name) => Rows.Single(row => row.Spoken == name);

    [Fact]
    public void EverySwitchARowNamesIsASetting()
    {
        var switches = new SoundSwitches(Catalogue);

        Assert.All(SoundLibraryEntries.All, entry =>
            Assert.All(entry.Switches ?? [], path => Assert.True(switches.Knows(path), $"{entry.Spoken}: {path}")));
        Assert.False(switches.Knows("field.noSuchThing"));
        Assert.False(switches.Knows("field.sidePathSound=noSuchLevel"));
    }

    // A cue's own setting says what it needs ("Needs `field.enemyAwareness`."); its row must know the same.
    [Fact]
    public void ACuesRowKnowsEverythingItsSettingNeeds() =>
        Assert.All(SoundLibraryEntries.All.Where(entry => entry.Cue is not null), entry =>
        {
            var key = SettingKey.Of(entry.Cue!.Value);
            var needs = SettingNeed.Of(key.Description, key.Group, Catalogue)
                .SelectMany(need => need.AnyOf).Select(feature => SettingKey.Of(feature).Path);
            Assert.All(needs, path => Assert.Contains(path, entry.Switches ?? []));
        });

    [Fact]
    public void EveryRowsHelpSaysWhatTurnsItOn() =>
        Assert.All(Rows, row =>
            Assert.Contains("It plays in the game while ", row.Description, StringComparison.Ordinal));

    [Fact]
    public void TheHelpNamesTheSettingsAsTheMenuDoes()
    {
        Assert.EndsWith(" It plays in the game while Enemy noticed sound is on and Enemy awareness is on.",
            Row("Enemy noticed").Description, StringComparison.Ordinal);
        Assert.EndsWith(
            " It plays in the game while Side path sound is on, Side paths is on and Side paths told by is set to cue.",
            Row("Side path").Description, StringComparison.Ordinal);
        Assert.EndsWith(" It plays in the game while Enemy pulse is on.", Row("Enemy pulse").Description, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Enemy pulse", "{}", false)]
    [InlineData("Enemy pulse", """{ "field": { "sightZones": false } }""", true)]
    [InlineData("Enemy gave up", "{}", true)]
    [InlineData("Strike in reach", "{}", true)]
    [InlineData("Strike in reach", """{ "sounds": { "strikeInReach": { "on": true } } }""", false)]
    [InlineData("Strike in reach", """{ "sounds": { "strikeInReach": { "on": true } }, "field": { "strikeReach": false } }""", true)]
    [InlineData("Sonar: person", "{}", false)]
    [InlineData("Sonar: person", """{ "limits": { "field": { "sonarMode": 0 } } }""", true)]
    [InlineData("Sonar: pickup", "{}", false)]
    [InlineData("Sonar: pickup", """{ "field": { "pickups": false } }""", false)]
    [InlineData("Sonar: pickup", """{ "limits": { "field": { "pickupVoiceVolume": 0 } } }""", true)]
    [InlineData("Route ping: straight", """{ "field": { "routePings": true, "nearby": false } }""", true)]
    [InlineData("Guidance beep", """{ "field": { "guidance": false, "objectiveGuidance": true } }""", false)]
    [InlineData("Guidance beep", """{ "field": { "guidance": false, "objectiveGuidance": false } }""", true)]
    [InlineData("Mark", """{ "report": { "markKey": false }, "field": { "guidance": false, "objectiveGuidance": false } }""", true)]
    [InlineData("Ally hit", "{}", false)]
    [InlineData("Ally hit", """{ "speech": { "battleActionLines": false } }""", true)]
    [InlineData("Enemy hit", """{ "speech": { "battleActionLines": false, "battleHitSpeech": "numbers" } }""", false)]
    [InlineData("Wall left", """{ "limits": { "field": { "wallVolume": 0 } } }""", true)]
    [InlineData("Side path", """{ "field": { "sidePaths": true } }""", true)]
    [InlineData("Side path", """{ "field": { "sidePaths": true, "sidePathSound": "cue" } }""", false)]
    public void ARowSaysOffWhileItsSoundIsOff(string name, string file, bool off)
    {
        var settings = ModSettings.Parse(file, Catalogue, _ => { });

        Assert.Equal(off, Row(name).Value(settings).StartsWith("off, ", StringComparison.Ordinal));
    }
}
