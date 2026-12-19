using Metaphor.Core.Announcements;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field.Tests;

/// <summary>#1727: the sonar's quick toggle. End, or LB+B on the pad, turns <c>field.sonar</c> itself on or off in
/// the settings file, as the F2 Sonar row's Off does (#1174), and says "Sonar on" or "Sonar off".</summary>
[Trait("Category", "Unit")]
public sealed class SonarToggleTests
{
    private const int End = 0x23;
    private const int Lb = 0x0400;
    private const int B = 0x2000;

    private readonly ToggleField field = new();
    private readonly RecordingAnnouncer announcer = new();
    private readonly TextStore store = new();
    private readonly SettingsReloader settings;
    private readonly SettingsEditor editor;

    public SonarToggleTests()
    {
        settings = new SettingsReloader(new SilentAnnouncer(), SettingCatalogue.From(Enum.GetValues<FieldFeature>().Cast<Enum>().Concat(Enum.GetValues<SoundFeature>().Cast<Enum>()).Concat(Enum.GetValues<WalkFeature>().Cast<Enum>())), _ => { });
        editor = new SettingsEditor(store, settings);
    }

    private SonarToggle Toggle(string json)
    {
        store.Text = json;
        settings.Load(json);
        return new SonarToggle(
            field, announcer, () => settings.Current, editor.SetAll, () => SonarBindings.From(settings.Current),
            () => FieldBindings.From(settings.Current));
    }

    private const string On = """{ "field": { "sonarToggle": true } }""";

    private string[] Said() => [.. announcer.Said.Select(said => said.Text)];

    [Fact]
    public void TheKeyTurnsTheSonarOffAndOnInTheFileAndSaysSo()
    {
        var toggle = Toggle(On);

        var handed = toggle.Keys([End]);
        Assert.False(settings.Current.IsOn(SoundFeature.Sonar));
        Assert.Contains("\"sonar\": false", store.Text, StringComparison.Ordinal);
        toggle.Keys([]);
        toggle.Keys([End]);

        Assert.True(settings.Current.IsOn(SoundFeature.Sonar));
        Assert.Contains("\"sonar\": true", store.Text, StringComparison.Ordinal);
        Assert.Equal(["Sonar off", "Sonar on"], Said());
        Assert.Empty(handed);
    }

    // Rebound in the file, as F2 writes it: the new key and button work and the defaults don't.
    [Fact]
    public void ReboundKeyAndButtonAreTheOnesThatToggle()
    {
        var toggle = Toggle("""
            { "field": { "sonarToggle": true },
              "keys": { "field": { "sonarToggleKey": "Home", "sonarToggleButton": "A" } } }
            """);

        Assert.Equal([End], toggle.Keys([End]));
        Assert.Equal(Lb | B, toggle.Pad(0, Lb | B, made: true));
        toggle.Keys([0x24]);
        toggle.Pad(0, Lb | 0x4000, made: true);

        Assert.Equal(["Sonar off", "Sonar on"], Said());
    }

    [Fact]
    public void AHeldKeyTogglesOnce()
    {
        var toggle = Toggle(On);

        toggle.Keys([End]);
        toggle.Keys([End]);
        toggle.Keys([End]);

        Assert.Equal(["Sonar off"], Said());
    }

    [Fact]
    public void ThePadChordTogglesAndKeepsItsButtonFromTheGame()
    {
        var toggle = Toggle(On);

        var handed = toggle.Pad(0, Lb | B, made: true);
        toggle.Pad(0, Lb | B, made: true);

        Assert.Equal(Lb, handed);
        Assert.Equal(["Sonar off"], Said());
        Assert.False(settings.Current.IsOn(SoundFeature.Sonar));
    }

    [Fact]
    public void BAloneIsTheGames()
    {
        var toggle = Toggle(On);

        Assert.Equal(B, toggle.Pad(0, B, made: true));
        Assert.Empty(Said());
    }

    // Mode 0 is off too (#1174), so the toggle turns it on with the sonar's default mode, always.
    [Fact]
    public void ModeOffCountsAsOffAndTurningOnSetsAlways()
    {
        var toggle = Toggle("""{ "field": { "sonarToggle": true, "sonar": true }, "limits": { "field": { "sonarMode": 0 } } }""");

        toggle.Keys([End]);

        Assert.Equal(["Sonar on"], Said());
        Assert.True(settings.Current.IsOn(SoundFeature.Sonar));
        Assert.Equal((int)SonarMode.Always, Sonar.ModeLimit.From(settings.Current));
    }

    // Held mode stays held: turning the sonar back on keeps the player's mode.
    [Fact]
    public void TurningOnKeepsAHeldMode()
    {
        var toggle = Toggle("""{ "field": { "sonarToggle": true, "sonar": false }, "limits": { "field": { "sonarMode": 2 } } }""");

        toggle.Keys([End]);

        Assert.True(settings.Current.IsOn(SoundFeature.Sonar));
        Assert.Equal((int)SonarMode.Held, Sonar.ModeLimit.From(settings.Current));
    }

    [Fact]
    public void NothingHappensWhileTheToggleSettingIsOff()
    {
        var toggle = Toggle("""{ "field": { "sonarToggle": false } }""");

        Assert.Equal([End], toggle.Keys([End]));
        Assert.Equal(Lb | B, toggle.Pad(0, Lb | B, made: true));
        Assert.Empty(Said());
        Assert.True(settings.Current.IsOn(SoundFeature.Sonar));
    }

    [Fact]
    public void NothingHappensOutOfFreeRoam()
    {
        var toggle = Toggle(On);
        field.Roaming = false;

        Assert.Equal([End], toggle.Keys([End]));
        Assert.Empty(Said());
    }

    [Fact]
    public void AFailedWriteSaysSoAndChangesNothing()
    {
        var toggle = Toggle(On);
        store.Fails = true;

        toggle.Keys([End]);

        Assert.Equal(["Sonar not changed"], Said());
        Assert.True(settings.Current.IsOn(SoundFeature.Sonar));
    }

    [Fact]
    public void TheToggleIsOnByDefaultAndNotTesting()
    {
        Assert.False(SettingKey.Of(SoundFeature.SonarToggle).Testing);
        Assert.True(ModSettings.Defaults.IsOn(SoundFeature.SonarToggle));
    }

    // Listed, so F2 rebinds both and the key-clash audit (KeyClashAuditTests, #1716) checks the chord.
    [Fact]
    public void TheKeyAndChordAreListedUnderTheFieldsHold()
    {
        var entry = Assert.Single(FieldKeys.All, entry => entry.Feature.Equals(SoundFeature.SonarToggle));

        Assert.Equal(("sonarToggleKey", End), (entry.Key.Key!.Name, entry.Key.Key.Default));
        Assert.Equal(("sonarToggleButton", B), (entry.Key.Button!.Name, entry.Key.Button.Default));
        Assert.Equal(("holdButtons", Lb), (entry.Key.Hold!.Name, entry.Key.Hold.Default));
    }

    private sealed class TextStore : ISettingsStore
    {
        public string? Text { get; set; }

        public bool Fails { get; set; }

        public string? Read() => Text;

        public void Write(string text)
        {
            if (Fails)
            {
                throw new IOException("write failed");
            }
            Text = text;
        }
    }

    private sealed class ToggleField : IFieldReads
    {
        public bool Roaming { get; set; } = true;

        public bool InFreeRoam() => Roaming;

        public FieldView? Read() => null;

        public int? MapId() => null;

        public FieldPose? ReadPose() => null;
    }
}
