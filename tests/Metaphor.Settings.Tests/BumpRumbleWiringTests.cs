using Metaphor.Composition;
using Metaphor.Core.Announcements;
using Metaphor.Core.Cues;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;
using Metaphor.Features.Field;

namespace Metaphor.Settings.Tests;

/// <summary>The blocked bump's rumble (#915), composed as the mod composes it: the motors the hook layer hands over
/// (<see cref="GameReads.PadMotors"/>) run when move input is held against a wall in free roam while the testing
/// setting and the rumble switch (#2288) are on, and never while either is off. Fails if that wiring is removed. The mod's clock and the timers that
/// start the motors are manual ones the test steps, so no sleep and no thread-pool thread decides the outcome (#2018:
/// the real timer failed in the merge queue; with the pool starved it failed on demand).</summary>
[Trait("Category", "Unit")]
public sealed class BumpRumbleWiringTests
{
    private const int KeyW = 0x57;

    [Theory]
    [InlineData("""{"field":{"blockedBump":false,"bumpRumble":true,"rumble":true}}""", true)]
    [InlineData("""{"field":{"blockedBump":true,"bumpRumble":false,"rumble":true}}""", false)]
    // The rumble switch (#2288) turns every cue's rumble off.
    [InlineData("""{"field":{"blockedBump":true,"bumpRumble":true,"rumble":false}}""", false)]
    public void HeldAgainstAWallThePadRumblesOnlyWhileItsSettingIsOn(string settingsFile, bool rumbles)
    {
        var announcer = new RecordingAnnouncer();
        var modules = FeatureModules.Create();
        var settings = new SettingsReloader(announcer, SettingCatalogue.From(modules), _ => { });
        settings.Load(settingsFile);
        var motors = new SignallingMotors();
        long now = 1_000_000;
        var timers = new ManualTime();
        var composed = ModComposition.Compose(
            modules, FakeReads.Make(field: new StuckField()) with { PadMotors = motors, Clock = () => now, Timers = timers },
            new StoppableAnnouncer(announcer, () => { }), new SilentCuePlayer(), settings, report: null, log: null,
            modFolder: Path.Combine(Path.GetTempPath(), "metaphor-composition-test-no-such-folder"));

        PressW(composed);
        now += BlockedBump.ThresholdMilliseconds + 100;
        PressW(composed);

        // The motors start on the pulse's timer, not on the caller's thread: nothing has run until the test fires it.
        Assert.False(motors.Started);
        timers.Advance(0);

        Assert.Equal(rumbles, motors.Started);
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
        public bool Started { get; private set; }

        public void Drive(ushort low, ushort high)
        {
            if (low != 0 || high != 0)
            {
                Started = true;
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
