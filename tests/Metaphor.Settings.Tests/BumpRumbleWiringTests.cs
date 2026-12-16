using Metaphor.Composition;
using Metaphor.Core.Announcements;
using Metaphor.Core.Cues;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;
using Metaphor.Features.Field;

namespace Metaphor.Settings.Tests;

/// <summary>The blocked bump's rumble (#915), composed as the mod composes it: the motors the hook layer hands over
/// (<see cref="GameReads.PadMotors"/>) run when move input is held against a wall in free roam while the testing
/// setting is on, and never while it is off. Fails if that wiring is removed. The mod's clock is a manual one
/// stepped past the bump's threshold, so no real sleep decides the outcome (#2018: a real one failed once).</summary>
[Trait("Category", "Unit")]
public sealed class BumpRumbleWiringTests
{
    private const int KeyW = 0x57;

    [Theory]
    [InlineData("""{"field":{"blockedBump":false,"bumpRumble":true}}""", true)]
    [InlineData("""{"field":{"blockedBump":true,"bumpRumble":false}}""", false)]
    public void HeldAgainstAWallThePadRumblesOnlyWhileItsSettingIsOn(string settingsFile, bool rumbles)
    {
        var announcer = new RecordingAnnouncer();
        var modules = FeatureModules.Create();
        var settings = new SettingsReloader(announcer, SettingCatalogue.From(modules), _ => { });
        settings.Load(settingsFile);
        var motors = new SignallingMotors();
        long now = 1_000_000;
        var composed = ModComposition.Compose(
            modules, FakeReads.Make(field: new StuckField()) with { PadMotors = motors, Clock = () => now },
            new StoppableAnnouncer(announcer, () => { }), new SilentCuePlayer(), settings, report: null, log: null,
            modFolder: Path.Combine(Path.GetTempPath(), "metaphor-composition-test-no-such-folder"));

        PressW(composed);
        now += BlockedBump.ThresholdMilliseconds + 100;
        PressW(composed);

        Assert.Equal(rumbles, motors.Started.Wait(TimeSpan.FromSeconds(rumbles ? 5 : 0.5)));
    }

    private static void PressW(ComposedMod composed)
    {
        foreach (var controls in composed.Context.Controls)
        {
            controls.Keys([KeyW]);
        }
    }

    private sealed class SignallingMotors : IPadMotors
    {
        public ManualResetEventSlim Started { get; } = new();

        public void Drive(ushort low, ushort high)
        {
            if (low != 0 || high != 0)
            {
                Started.Set();
            }
        }
    }

    // In free roam, standing still at the origin.
    private sealed class StuckField : IFieldReads
    {
        public bool InFreeRoam() => true;

        public FieldView? Read() => null;

        public int? MapId() => 1;

        public FieldPose? ReadPose() => new FieldPose(0, 0, 0, 0);
    }
}
