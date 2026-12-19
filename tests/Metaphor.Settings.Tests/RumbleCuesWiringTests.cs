using System.Reflection;
using Metaphor.Composition;
using Metaphor.Core.Announcements;
using Metaphor.Core.Cues;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;
using Metaphor.Features.Field;
using Metaphor.Features.Menus;

namespace Metaphor.Settings.Tests;

/// <summary>The drop rumble and the gallery's rumble rows (#2288) and the beacon's heartbeat (#2296), composed as the
/// mod composes them, over the motors the hook layer hands over: the edge callouts' rumble reaches the motors only with
/// <c>dropRumble</c> and the rumble switch on, the heartbeat only with <c>beaconRumble</c> and the switch on, and yields
/// to a drop's pulse, and "Hear the sounds" holds the rumble rows, whose preview reaches the motors through the switch. Fails if the
/// wiring is removed or given another feature's output. The timers are manual ones the test steps (#2018).</summary>
[Trait("Category", "Unit")]
public sealed class RumbleCuesWiringTests
{
    private readonly SignallingMotors motors = new();
    private readonly ManualTime timers = new();

    [Theory]
    [InlineData("""{"field":{"dropCallouts":true,"dropRumble":true,"rumble":true}}""", true)]
    [InlineData("""{"field":{"dropCallouts":true,"dropRumble":false,"rumble":true}}""", false)]
    [InlineData("""{"field":{"dropCallouts":true,"dropRumble":true,"rumble":false}}""", false)]
    public void TheEdgeCalloutsRumbleOnlyWhileDropRumbleAndTheSwitchAreOn(string settingsFile, bool rumbles)
    {
        var composed = Compose(settingsFile);
        var callouts = Assert.Single(composed.Context.Controls.OfType<EdgeCallouts>());
        // The callouts' own rumble, as wired: walking to a drop needs the archive's edges data, which a test lacks.
        var rumble = (IPadRumble)typeof(EdgeCallouts)
            .GetField("rumble", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(callouts)!;

        rumble.Play(RumblePatterns.Fall);
        timers.Advance(0);

        Assert.Equal(rumbles, motors.Started);
    }

    // #2296: the beacon's heartbeat reaches the motors only with beaconRumble and the rumble switch on.
    [Theory]
    [InlineData("""{"field":{"beaconRumble":true,"rumble":true}}""", true)]
    [InlineData("""{"field":{"beaconRumble":false,"rumble":true}}""", false)]
    [InlineData("""{"field":{"beaconRumble":true,"rumble":false}}""", false)]
    [InlineData("""{"field":{"rumble":true}}""", false)] // Testing, so off by default.
    public void TheBeaconHeartbeatRumblesOnlyWhileBeaconRumbleAndTheSwitchAreOn(string settingsFile, bool rumbles)
    {
        var composed = Compose(settingsFile);
        var controls = Assert.Single(composed.Context.Controls.OfType<FieldControls>());
        // The beacon's heartbeat, as wired: guiding needs a field to walk, which a test lacks.
        var beacon = Field<Beacon>(controls, "beacon");
        var heartbeat = Field<BeaconHeartbeat>(beacon, "heartbeat");

        heartbeat.Guide(0, BeaconHeartbeat.NearDistance);
        timers.Advance(0);

        Assert.Equal(rumbles, motors.Started);
    }

    // #2296: the heartbeat and a drop share one pulse, where the drop comes first and the beat during it is dropped.
    [Fact]
    public void ABeatDuringADropsPulseIsDropped()
    {
        var composed = Compose(
            """{"field":{"dropCallouts":true,"dropRumble":true,"beaconRumble":true,"rumble":true}}""");
        var callouts = Assert.Single(composed.Context.Controls.OfType<EdgeCallouts>());
        var controls = Assert.Single(composed.Context.Controls.OfType<FieldControls>());
        var heartbeat = Field<BeaconHeartbeat>(Field<Beacon>(controls, "beacon"), "heartbeat");

        Field<IPadRumble>(callouts, "rumble").Play(RumblePatterns.Fall);
        timers.Advance(0);
        heartbeat.Guide(0, BeaconHeartbeat.NearDistance);
        timers.Advance(0);

        Assert.Equal([(0x5000, 0)], motors.Speeds);
    }

    [Theory]
    [InlineData("""{"field":{"rumble":true}}""", "Rumble: drop", true)]
    [InlineData("""{"field":{"rumble":false}}""", "Rumble: drop", false)]
    [InlineData("""{"field":{"rumble":true}}""", "Rumble: guidance heartbeat", true)]
    public void HearTheSoundsHoldsTheRumbleRowsWhichPlayThroughTheSwitch(
        string settingsFile, string spoken, bool rumbles)
    {
        var composed = Compose(settingsFile);
        var rows = composed.Context.Find<SettingsMenu>()!.AllRows();
        var drop = Assert.Single(rows, row => row.Spoken == spoken);

        // The row's preview, as the menu runs it on focus (IPreviewRow is the menu project's own).
        drop.GetType().GetMethod("Preview")!.Invoke(drop, null);
        timers.Advance(0);

        Assert.Equal(SoundLibrary.Section, drop.Section);
        Assert.Equal(rumbles, motors.Started);
    }

    private static T Field<T>(object owner, string name) => (T)owner.GetType()
        .GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(owner)!;

    private ComposedMod Compose(string settingsFile)
    {
        var announcer = new RecordingAnnouncer();
        var modules = FeatureModules.Create();
        var settings = new SettingsReloader(announcer, SettingCatalogue.From(modules), _ => { });
        settings.Load(settingsFile);
        return ModComposition.Compose(
            modules, FakeReads.Make() with { PadMotors = motors, Timers = timers },
            new StoppableAnnouncer(announcer, () => { }), new SilentCuePlayer(), settings, report: null, log: null,
            modFolder: Path.Combine(Path.GetTempPath(), "metaphor-composition-test-no-such-folder"));
    }

    private sealed class SignallingMotors : IPadMotors
    {
        public bool Started { get; private set; }

        public List<(int Low, int High)> Speeds { get; } = [];

        public void Drive(ushort low, ushort high)
        {
            if (low != 0 || high != 0)
            {
                Speeds.Add((low, high));
            }
            if (low != 0 || high != 0)
            {
                Started = true;
            }
        }
    }
}
