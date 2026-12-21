using System.Numerics;
using Metaphor.Core.Announcements;
using Metaphor.Core.Cues;
using Metaphor.Core.Navigation;
using Metaphor.Core.Settings;
using Metaphor.Features.Field;

namespace Metaphor.GuidanceDemo;

/// <summary>The mod's own guidance on a made-up level (#2408): the route planner (<see cref="NavRoutePlanner"/>, with
/// the level's jump-off spots blocked as <see cref="JumpOffGraphs"/> does) and the <see cref="Beacon"/>, with the level
/// standing in for the game's reads. What differs from <c>FieldWiring</c> and <c>FieldControls</c>: the planner isn't
/// wrapped in the prop, ledge and prompt-box planners, which read the game's data and so find nothing on a made-up
/// level; routes are planned inline, not on a worker thread, so a route is followed from the tick that asks for it; and
/// there is no next-step hint, controller heartbeat or log. The settings are a by-ear session's (<see cref="Settings"/>).
/// Not thread-safe; the browser calls it on one thread.</summary>
public sealed class GuidanceSession
{
    private readonly DemoField field;
    private readonly DemoCues cues = new();
    private readonly RecordingAnnouncer announcer = new();
    private readonly Beacon beacon;
    private int said;
    private long now;

    /// <summary>A session on <paramref name="level"/>, the visitor at its start.</summary>
    public GuidanceSession(DemoLevel level)
    {
        ArgumentNullException.ThrowIfNull(level);
        Level = level;
        field = new DemoField(level.Map, level.Start);
        Planner = PlannerFor(level, Settings);
        beacon = new Beacon(
            field, cues, announcer, () => now, routes: Planner, run: plan => Task.FromResult(plan()),
            pauseOn: () => Settings.IsOn(FieldFeature.GuidancePause), placement: PlacementFor(Settings),
            resumeOn: () => Settings.IsOn(FieldFeature.GuidanceResume));
    }

    /// <summary>The settings guidance reads: the defaults with the features still being tested on, as in a by-ear
    /// session, so routes take ladders and gap bridges.</summary>
    public static ModSettings Settings { get; } = ModSettings.Defaults.WithTesting(true);

    /// <summary>The level.</summary>
    public DemoLevel Level { get; }

    /// <summary>The route planner on the level.</summary>
    public IRoutePlanner Planner { get; }

    /// <summary>The production planner over <paramref name="level"/>'s floors and world model, as
    /// <c>FieldWiring.Planner</c> makes it with <paramref name="settings"/>; the props, ledges and prompt boxes it
    /// wraps it in read the game's data, which a made-up level has none of.</summary>
    public static IRoutePlanner PlannerFor(DemoLevel level, ModSettings settings)
    {
        ArgumentNullException.ThrowIfNull(level);
        ArgumentNullException.ThrowIfNull(settings);
        var file = (level.FileA, level.FileB);
        var graph = Task.FromResult<WalkGraph?>(level.Graph);
        var floors = new JumpOffGraphs(
            (a, b) => (a, b) == file ? graph : null, (a, b) => (a, b) == file ? level.Links.JumpOffs : []);
        FieldLinks? Own(int a, int b) => (a, b) == file ? level.Links : null;
        return new NavRoutePlanner(
            map => map == level.Map ? file : null, floors.Load, Own, () => settings.IsOn(WalkFeature.RouteGapBridges),
            (a, b) => settings.IsOn(WalkFeature.RouteCrossings) ? Own(a, b) : null, flag => flag is null,
            shut => settings.IsOn(WalkFeature.RouteLadders) && shut is null);
    }

    /// <summary>Where each beep comes from, as <c>SoundWiring</c> places it with <paramref name="settings"/>.</summary>
    public static CuePlacement PlacementFor(ModSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return new CuePlacement(
            () => settings.IsOn(SoundFeature.BehindMuffle), () => CuePlacement.MuffleDegrees.From(settings),
            () => settings.IsOn(SoundFeature.HeightPan), () => settings.IsOn(SoundFeature.NearFieldPan),
            () => settings.IsOn(SoundFeature.SharpCentrePan), () => settings.IsOn(SoundFeature.HeadShadow),
            () => settings.IsOn(SoundFeature.Hrtf));
    }

    /// <summary>The route from <paramref name="from"/> to the thing <paramref name="id"/>, or null when there is no
    /// such thing.</summary>
    public RoutePlan? Plan(Vector3 from, string id) =>
        Level.Thing(id) is { } thing
            ? Planner.Plan(Level.Map, from, new Vector3(thing.Unit.X, thing.Unit.Y, thing.Unit.Z))
            : null;

    /// <summary>Starts guiding to the thing <paramref name="id"/> at time <paramref name="milliseconds"/>, and gives
    /// what is said; false when there is no such thing.</summary>
    public bool Guide(string id, long milliseconds, out IReadOnlyList<Announcement> lines)
    {
        now = milliseconds;
        if (Level.Thing(id) is not { } thing)
        {
            lines = [];
            return false;
        }
        beacon.Start(Target(thing));
        lines = TakeLines();
        return true;
    }

    /// <summary>What the beacon guides to for <paramref name="thing"/>, as guiding to a thing in the nearby list makes it
    /// (<c>GuideControl</c>): the unit with no floor, so the ground distance alone decides arriving. The door reach value
    /// the game would give is unknown here, so a door is reached by distance.</summary>
    public static BeaconTarget Target(DemoThing thing)
    {
        ArgumentNullException.ThrowIfNull(thing);
        return new BeaconTarget(thing.Unit, null);
    }

    /// <summary>One tick at <paramref name="milliseconds"/> with the visitor at <paramref name="pose"/>.</summary>
    public BeaconFrame Tick(long milliseconds, FieldPose pose)
    {
        now = milliseconds;
        field.Pose = pose;
        cues.Clear();
        var target = beacon.Target;
        beacon.Tick();
        double? interval = null;
        double? distance = null;
        if (beacon.Active && target is not null)
        {
            var far = Nearby.Measure(pose, target.Unit, target.DoorReachValue).Distance;
            (distance, interval) = (far, Beacon.IntervalMilliseconds(far));
        }
        return new(beacon.Active, cues.Pulse, cues.Silenced, beacon.Bearing, distance, interval, TakeLines());
    }

    /// <summary>Stops guiding, and gives what is said.</summary>
    public IReadOnlyList<Announcement> Stop(long milliseconds)
    {
        now = milliseconds;
        beacon.Stop();
        return TakeLines();
    }

    private List<Announcement> TakeLines()
    {
        var lines = announcer.Said.Skip(said).ToList();
        said = announcer.Said.Count;
        return lines;
    }

    // The game's reads, from the level: always free roam, on the level's map, the visitor where the page says.
    private sealed class DemoField(int map, FieldPose start) : IFieldReads
    {
        public FieldPose Pose { get; set; } = start;

        public bool InFreeRoam() => true;

        public FieldView? Read() => null;

        public int? MapId() => map;

        public FieldPose? ReadPose() => Pose;
    }

    // The beacon's guidance channel, kept for one tick: the pulse started, and whether it was silenced.
    private sealed class DemoCues : ICuePlayer
    {
        public HeldTone? Pulse { get; private set; }

        public bool Silenced { get; private set; }

        public void Clear() => (Pulse, Silenced) = (null, false);

        public void Play(Cue cue)
        {
        }

        public void Play(Cue cue, double pan)
        {
        }

        public void Hold(ToneChannel channel, HeldTone tone)
        {
            if (channel == ToneChannel.Guidance)
            {
                Pulse = tone;
            }
        }

        public void Silence(ToneChannel channel) => Silenced |= channel == ToneChannel.Guidance;
    }
}

/// <summary>What one tick of the beacon gave (#2408).</summary>
/// <param name="Active">Whether it is still guiding.</param>
/// <param name="Pulse">The beep started on this tick, as the mod's mixer would get it, or null.</param>
/// <param name="Silenced">Whether the beep was cut on this tick (its pulse ended, or guidance did).</param>
/// <param name="Bearing">The beep's bearing from the facing, in radians, left positive, or null when idle.</param>
/// <param name="Distance">The ground distance to the target, in game units, or null when idle.</param>
/// <param name="IntervalMilliseconds">The gap between pulse starts at that distance, or null when idle.</param>
/// <param name="Lines">What was said on this tick, in order.</param>
public sealed record BeaconFrame(
    bool Active, HeldTone? Pulse, bool Silenced, double? Bearing, double? Distance, double? IntervalMilliseconds,
    IReadOnlyList<Announcement> Lines);
