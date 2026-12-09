using Metaphor.Composition;
using Metaphor.Core.Announcements;
using Metaphor.Core.Cues;
using Metaphor.Core.Logging;
using Metaphor.Core.Settings;
using Metaphor.Features.Field;

namespace Metaphor.Settings.Tests;

/// <summary>The music-synced landmark chime (#1615), composed as the mod composes it: the BGM read the hook layer hands
/// over (<see cref="GameReads.Bgm"/>) reaches the landmarks through the field module while the testing setting is on,
/// and is never read while it is off. Fails if that wiring is removed.</summary>
[Trait("Category", "Unit")]
public sealed class MusicSyncWiringTests
{
    private const int KeyW = 0x57;

    [Theory]
    [InlineData("""{"field":{"landmarks":true,"musicSync":true}}""", true)]
    [InlineData("""{"field":{"landmarks":true,"musicSync":false}}""", false)]
    public void TheBgmIsReadOnlyWhileTheSettingIsOn(string settingsFile, bool read)
    {
        var announcer = new RecordingAnnouncer();
        var modules = FeatureModules.Create();
        var settings = new SettingsReloader(announcer, SettingCatalogue.From(modules), _ => { });
        settings.Load(settingsFile);
        var reads = 0;
        var composed = ModComposition.Compose(
            modules,
            FakeReads.Make(field: new RoamingField()) with
            {
                Bgm = () =>
                {
                    Interlocked.Increment(ref reads);
                    return new BgmState(4017, 1, 4017);
                },
            },
            new StoppableAnnouncer(announcer, () => { }), new SilentCuePlayer(), settings, report: null, log: null,
            modFolder: Path.Combine(Path.GetTempPath(), "metaphor-composition-test-no-such-folder"));

        foreach (var controls in composed.Context.Controls)
        {
            controls.Keys([KeyW]);
        }

        Assert.Equal(read, Volatile.Read(ref reads) > 0);
    }

    // In free roam, standing at the origin.
    private sealed class RoamingField : IFieldReads
    {
        public bool InFreeRoam() => true;

        public FieldView? Read() => null;

        public int? MapId() => 1;

        public FieldPose? ReadPose() => new FieldPose(0, 0, 0, 0);
    }
}
