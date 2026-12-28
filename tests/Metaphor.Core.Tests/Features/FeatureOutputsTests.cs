using Metaphor.Core.Announcements;
using Metaphor.Core.Cues;
using Metaphor.Core.Features;
using Metaphor.Core.Settings;
using Metaphor.Core.Tests.Settings;

namespace Metaphor.Core.Tests.Features;

/// <summary>The speech factory (#723): each output it hands a feature says and plays nothing while the feature is off,
/// read at each line and cue, and a held tone can always be silenced.</summary>
[Trait("Category", "Unit")]
public sealed class FeatureOutputsTests
{
    private readonly RecordingAnnouncer now = new();
    private readonly RecordingAnnouncer reader = new();
    private readonly RecordingCues cues = new();
    private readonly SettingsReloader settings;
    private readonly FeatureOutputs outputs;

    public FeatureOutputsTests()
    {
        settings = new SettingsReloader(new SilentAnnouncer(), SampleSettings.Catalogue, _ => { });
        settings.Load("{}");
        outputs = new FeatureOutputs(settings, now, reader, cues);
    }

    private static Announcement Line(string text) => new(text, Interrupt: false);

    [Fact]
    public void EachOutputReachesItsRouteWhileTheFeatureIsOn()
    {
        var menus = outputs.For(SampleFeature.Menus);

        menus.Now.Announce(Line("now"));
        menus.Reader.Announce(Line("reader"));
        menus.Cues.Play(Cue.AllyHit);
        menus.Cues.Play(Cue.AllyHit, 0.5);
        menus.Cues.Play(Cue.AllyHit, 0.5, headShadow: true);
        menus.Cues.Play(Cue.AllyHit, 0.5, headShadow: false, CueSample.FromSamples("designed.wav", [0.5f]));
        menus.Cues.Preview(Cue.AllyHit, null);
        menus.Cues.Hold(ToneChannel.Guidance, new HeldTone(440, 0, 100));

        Assert.True(menus.IsOn);
        Assert.Equal(["now"], now.Said.Select(said => said.Text));
        Assert.Equal(["reader"], reader.Said.Select(said => said.Text));
        Assert.Equal(["play", "play pan", "play pan shaded", "play designed.wav", "preview", "hold"], cues.Calls);
    }

    [Fact]
    public void TurnedOffNothingIsSaidOrPlayedButSilenceStillPasses()
    {
        var menus = outputs.For(SampleFeature.Menus);
        var through = new RecordingAnnouncer();
        var routed = menus.Through(through);
        settings.Reload("""{ "speech": { "menus": false } }""");

        menus.Now.Announce(Line("now"));
        menus.Reader.Announce(Line("reader"));
        routed.Announce(Line("routed"));
        menus.Cues.Play(Cue.AllyHit);
        menus.Cues.Play(Cue.AllyHit, 0.5);
        menus.Cues.Play(Cue.AllyHit, 0.5, headShadow: true);
        menus.Cues.Play(Cue.AllyHit, 0.5, headShadow: false, CueSample.FromSamples("designed.wav", [0.5f]));
        menus.Cues.Preview(Cue.AllyHit, null);
        menus.Cues.Hold(ToneChannel.Guidance, new HeldTone(440, 0, 100));
        menus.Cues.Silence(ToneChannel.Guidance);

        Assert.False(menus.IsOn);
        Assert.Empty(now.Said);
        Assert.Empty(reader.Said);
        Assert.Empty(through.Said);
        Assert.Equal(["silence"], cues.Calls);
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void TheRumblePulsesOnlyWhileTheFeatureIsOn(bool on, int pulses)
    {
        var rumble = new CountingRumble();
        // With the rumble switch (#2288) in the catalogue, so the file can turn it on.
        var withSwitch = new SettingsReloader(new SilentAnnouncer(), SettingCatalogue.From(
            [.. Enum.GetValues<SampleFeature>().Select(feature => (Enum)feature), Metaphor.Core.Input.RumbleSetting.Rumble]),
            _ => { });
        var menus = new FeatureOutputs(withSwitch, now, reader, cues, rumble).For(SampleFeature.Menus);
        // The rumble switch (#2288) is on in both, so only the feature's own setting differs.
        withSwitch.Reload(on
            ? """{ "field": { "rumble": true } }"""
            : """{ "field": { "rumble": true }, "speech": { "menus": false } }""");

        Metaphor.Core.Input.PadRumbleExtensions.Pulse(menus.Rumble, 0x6000, 0, TimeSpan.FromMilliseconds(100));

        Assert.Equal(pulses, rumble.Pulses);
    }

    private sealed class CountingRumble : Metaphor.Core.Input.IPadRumble
    {
        public int Pulses { get; private set; }

        public void Play(Metaphor.Core.Input.RumblePattern pattern) => Pulses++;
    }

    [Fact]
    public void TheSettingIsReadAtEachLineSoAChangedFileAppliesAtOnce()
    {
        var menus = outputs.For(SampleFeature.Menus);

        menus.Now.Announce(Line("Items"));
        settings.Reload("""{ "speech": { "menus": false } }""");
        menus.Now.Announce(Line("Skills"));
        settings.Reload("{}");
        menus.Now.Announce(Line("Equip"));

        Assert.Equal(["Items", "Equip"], now.Said.Select(said => said.Text));
    }

    [Fact]
    public void OutputsForSeveralFeaturesStayOnWhileAnyIsOn()
    {
        var both = outputs.For(SampleFeature.Menus, SampleFeature.Dialogue);

        settings.Reload("""{ "speech": { "menus": false } }""");
        both.Now.Announce(Line("one on"));
        settings.Reload("""{ "speech": { "menus": false, "dialogue": false } }""");
        both.Now.Announce(Line("both off"));

        Assert.Equal(["one on"], now.Said.Select(said => said.Text));
    }

    [Fact]
    public void AnotherFeatureTurnedOffLeavesThisOneSpeaking()
    {
        var menus = outputs.For(SampleFeature.Menus);
        settings.Reload("""{ "speech": { "dialogue": false } }""");

        menus.Reader.Announce(Line("Items"));

        Assert.Single(reader.Said);
    }

    [Fact]
    public void OutputsNeedAFeature() => Assert.Throws<ArgumentException>(() => outputs.For());

    private sealed class RecordingCues : ICuePlayer
    {
        public List<string> Calls { get; } = [];

        public void Play(Cue cue) => Calls.Add("play");

        public void Play(Cue cue, double pan) => Calls.Add("play pan");

        public void Play(Cue cue, double pan, bool headShadow) => Calls.Add(headShadow ? "play pan shaded" : "play pan");

        public void Play(Cue cue, double pan, bool headShadow, CueSample? sample) =>
            Calls.Add(sample is null ? "play pan" : $"play {sample.Name}");

        public void Preview(Cue cue, CueSample? sample) => Calls.Add("preview");

        public void Hold(ToneChannel channel, HeldTone tone) => Calls.Add("hold");

        public void Silence(ToneChannel channel) => Calls.Add("silence");
    }
}
