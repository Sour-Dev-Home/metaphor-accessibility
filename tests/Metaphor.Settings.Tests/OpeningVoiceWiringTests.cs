using Metaphor.Composition;
using Metaphor.Core.Announcements;
using Metaphor.Core.Cues;
using Metaphor.Core.Features;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Settings.Tests;

/// <summary>The voice read a scene's silent opening waits on (#2495), as the mod composes it: it must work with no line up,
/// where the voice hold's own read has nothing.</summary>
[Trait("Category", "Unit")]
public sealed class OpeningVoiceWiringTests
{
    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(null, true)] // Unread, so the quiet choice.
    public void AVoiceIsHeardWithNoLineUp(bool? playing, bool expected)
    {
        var voice = Compose(() => playing is { } on ? new VoiceSample(on, 0) : null);

        Assert.Equal(expected, voice.Read());
    }

    // Some event voices never lift the playing byte, but change the clip's length.
    [Fact]
    public void AClipsLengthCountsAsItsVoiceUntilItEnds()
    {
        var sample = new VoiceSample(false, 0);
        var now = 1_000L;
        var voice = Compose(() => sample, () => now);
        Assert.False(voice.Read());

        sample = new(false, 2);
        Assert.True(voice.Read());
        now += 2_000;
        Assert.False(voice.Read());
    }

    private static VoicePlayingNow Compose(Func<VoiceSample?> controller, Func<long>? clock = null)
    {
        var announcer = new RecordingAnnouncer();
        var modules = FeatureModules.Create();
        var settings = new SettingsReloader(announcer, SettingCatalogue.From(modules), _ => { });
        var composed = ModComposition.Compose(
            modules, FakeReads.Make() with { VoiceWithNoLine = controller, Clock = clock ?? (() => 0) },
            new StoppableAnnouncer(announcer, () => { }), new SilentCuePlayer(), settings, report: null, log: null,
            modFolder: Path.Combine(Path.GetTempPath(), "metaphor-composition-test-no-such-folder"));
        return composed.Context.Find<VoicePlayingNow>()!;
    }
}
