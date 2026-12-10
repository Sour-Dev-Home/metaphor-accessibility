using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Numerics;
using Metaphor.Core.Announcements;
using Metaphor.Core.Cues;
using Metaphor.Core.Navigation;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>What the beacon guides to: a unit as the nearby list read it, and the door reach value read with it.</summary>
/// <param name="Unit">The target, at the position it had when picked.</param>
/// <param name="DoorReachValue">As <see cref="FieldView.DoorReachValue"/>, for the target's reach test.</param>
/// <param name="Height">The floor the target is on, when known (#1777): arriving then needs the player within
/// <see cref="WaypointRoute.ReachHeight"/> of it; null, the unit's own height isn't trusted and the ground distance
/// alone decides.</param>
/// <param name="Then">For an intermediate point of a waypoint route (#1796): given the player's pose on arrival, the
/// next target, or null when there is none. Arriving at such a target is a silent step (<see cref="Cue.Mark"/>, no
/// "Reached") and the beacon carries on to what <paramref name="Then"/> returns; null on a target that ends the
/// guidance.</param>
public sealed record BeaconTarget(
    FieldUnit Unit, int? DoorReachValue, float? Height = null, Func<FieldPose, BeaconTarget?>? Then = null);

/// <summary>A repeating tone toward a target picked from the nearby list (#183): panned by its bearing from the camera's
/// heading (what is ahead on screen; the player's facing when the camera isn't read), higher ahead than behind (stereo
/// alone can't tell them apart), and pulsing faster as the target nears. With a route planner it points at the next
/// corner of a route over the navmesh (#690, <see cref="RouteFollower"/>), planned off the game's thread; with no route
/// it points straight at the target, and says once when that is because none was found. It stops on arrival at the
/// target itself (the game's reach test for the target's kind, or within <see cref="ArrivalDistance"/>), on
/// <see cref="Stop"/>, on a scene starting or free roam coming back on another map (saying so, #1581), and silently on
/// leaving free roam with the pause off or when the player can't be read. <see cref="Tick"/> is called
/// on every input read; it reads the field at most once per <see cref="PollMilliseconds"/>, and allocates nothing
/// between a pulse's start and the next except when a route is asked for. Its keys are gated by
/// <see cref="FieldFeature.Guidance"/> in <see cref="FieldControls"/> (#661).</summary>
[FeatureSetting<FieldFeature>(FieldFeature.Guidance, FieldFeature.GuidancePause)]
public sealed class Beacon
{
    /// <summary>How often the field is read while guiding.</summary>
    public const long PollMilliseconds = 50;

    /// <summary>How long each pulse sounds.</summary>
    public const long PulseMilliseconds = 80;

    /// <summary>The ground distance, in game units, that counts as arrived for any kind. Running covers about 700 units a
    /// second (by-ear walk of 2026-11-21, on PR #643), so this is about a fifth of a second's run, and the doors' near
    /// reach.</summary>
    public const double ArrivalDistance = 150;

    /// <summary>The gap between pulse starts at <see cref="ArrivalDistance"/> or nearer.</summary>
    public const long NearIntervalMilliseconds = 200;

    /// <summary>The gap between pulse starts at the nearby list's radius or farther.</summary>
    public const long FarIntervalMilliseconds = 1200;

    /// <summary>The pitch straight ahead: A5.</summary>
    public const double AheadHertz = 880;

    /// <summary>The pitch straight behind: A4, an octave down.</summary>
    public const double BehindHertz = 440;

    /// <summary>The pulses' volume, within the sound cue volume.</summary>
    public const int Volume = 80;

    /// <summary>How long free roam must have held after it ended before the beep plays again (#709).</summary>
    public const long FreeRoamSettleMilliseconds = 1000;

    /// <summary>What is said, once per start, when a route was asked for and none found (#690).</summary>
    public const string NoPathText = "No path found, pointing straight";

    /// <summary>What is said, before the target's name, once the player is as near as the walkable cells go to a target
    /// past them (#1871: an inn's door, its marker inside); the beep goes on.</summary>
    public const string NearestText = "Nearest walkable point to ";

    /// <summary>What is said when guidance ends by itself after a scene or on another map (#1581).</summary>
    public const string OffText = "Guidance off";

    private readonly Lock gate = new();
    private readonly IFieldReads field;
    private readonly ICuePlayer cues;
    private readonly IAnnouncer announcer;
    private readonly Func<long> milliseconds;
    private readonly Action<string>? log;
    private readonly BeaconRoute route;
    private readonly FreeRoamGate roam;
    private readonly Func<bool> pauseOn;
    private int? map;
    private bool paused;
    private BeaconTarget? target;
    private volatile bool active;
    private bool polled;
    private long polledAt;
    private double distance;
    private double bearing;
    private double elevation;
    private readonly CuePlacement placement;
    private bool sounding;
    private long pulseEndsAt;
    private long nextPulseAt;
    private readonly BeaconOffLine offLine;

    /// <summary>A beacon that reads <paramref name="field"/>, plays on <paramref name="cues"/>' guidance channel, speaks
    /// through <paramref name="announcer"/>, keeps time by <paramref name="milliseconds"/> and writes the target's and the
    /// player's positions, as numbers, to <paramref name="log"/> on a start and an arrival when there is one (dev
    /// mode), with each route's outcome and what it read. With <paramref name="routes"/> it guides along routes that
    /// <paramref name="run"/> plans (on the thread pool unless given). <paramref name="pauseOn"/> says whether leaving
    /// free roam pauses the beep (<see cref="FieldFeature.GuidancePause"/>, on when null) rather than ending it. Each beep
    /// is placed by <paramref name="placement"/> (#903, #650), the plain frame when null. <paramref name="nextStep"/> is
    /// the hint added, the first time only, to the line said when guidance ends by itself, such as "Press O for the next
    /// step" (#1581); none when null or it gives null.</summary>
    public Beacon(
        IFieldReads field, ICuePlayer cues, IAnnouncer announcer, Func<long> milliseconds, Action<string>? log = null,
        IRoutePlanner? routes = null, Func<Func<RoutePlan>, Task<RoutePlan>>? run = null, Func<bool>? pauseOn = null,
        CuePlacement? placement = null, Func<string?>? nextStep = null)
    {
        this.pauseOn = pauseOn ?? (() => true);
        this.placement = placement ?? CuePlacement.Plain;
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(cues);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(milliseconds);
        this.field = field;
        this.cues = cues;
        this.announcer = announcer;
        this.milliseconds = milliseconds;
        this.log = log;
        route = new BeaconRoute(routes, run ?? Task.Run, field, log);
        roam = new FreeRoamGate(field, FreeRoamSettleMilliseconds, milliseconds);
        offLine = new BeaconOffLine(roam, milliseconds, FreeRoamSettleMilliseconds, nextStep ?? (() => null));
    }

    /// <summary>Whether the beacon is guiding.</summary>
    public bool Active => active;

    /// <summary>What it guides to, or null while idle: auto-walk's target with nothing picked (#184).</summary>
    public BeaconTarget? Target => active ? Volatile.Read(ref target) : null;

    /// <summary>Where the beep points, as last read: its bearing from the screen's facing (left positive, the next
    /// corner of a route or the target itself), or null while idle, paused or before the first read. What auto-walk
    /// steers by (#184).</summary>
    public double? Bearing
    {
        get
        {
            lock (gate)
            {
                return active && polled && !paused ? bearing : null;
            }
        }
    }

    /// <summary>Whether a thing already counts as reached: the game's reach test for its kind, or within
    /// <see cref="ArrivalDistance"/>.</summary>
    public static bool Arrived(NearbyThing thing)
    {
        ArgumentNullException.ThrowIfNull(thing);
        return Arrived(thing.Distance, thing.InReach);
    }

    /// <summary>As <see cref="Arrived(NearbyThing)"/>, for a ground distance and the reach test's answer.</summary>
    public static bool Arrived(double distance, bool inReach) => inReach || distance <= ArrivalDistance;

    /// <summary>From -1 (left) to +1 (right) for a bearing, left positive: full left or right at the side, centred
    /// ahead and behind.</summary>
    public static double Pan(double bearing) => CameraFrame.Pan(bearing);

    /// <summary>The pitch for a bearing: <see cref="AheadHertz"/> ahead, <see cref="BehindHertz"/> behind, halfway at
    /// the side.</summary>
    public static double Hertz(double bearing) =>
        BehindHertz + ((AheadHertz - BehindHertz) * (1 + Math.Cos(bearing)) / 2);

    /// <summary>The gap between pulse starts for a ground distance: straight-line from
    /// <see cref="NearIntervalMilliseconds"/> at <see cref="ArrivalDistance"/> to <see cref="FarIntervalMilliseconds"/>
    /// at the nearby list's radius, held beyond both.</summary>
    public static long IntervalMilliseconds(double distance)
    {
        var t = Math.Clamp((distance - ArrivalDistance) / (Nearby.Radius - ArrivalDistance), 0, 1);
        return NearIntervalMilliseconds + (long)Math.Round((FarIntervalMilliseconds - NearIntervalMilliseconds) * t);
    }

    /// <summary>Starts guiding to <paramref name="next"/>, in place of any target before, and says so.</summary>
    public void Start(BeaconTarget next)
    {
        ArgumentNullException.ThrowIfNull(next);
        var startMap = MapOrNull();
        lock (gate)
        {
            map = startMap;
            paused = false;
            target = next;
            route.Reset();
            polled = false;
            sounding = false;
            nextPulseAt = milliseconds();
            offLine.Forget();
            active = true;
        }
        var unit = next.Unit;
        log?.Invoke(string.Create(CultureInfo.InvariantCulture,
            $"beacon start kind={unit.Kind} at=({unit.X:0.#},{unit.Y:0.#},{unit.Z:0.#}) named={unit.Name is not null}"));
        announcer.Announce(new Announcement($"Guiding to {Name(next)}", Interrupt: true));
    }

    /// <summary>Plans the route to the target again, going around <paramref name="spot"/> (#1755: auto-walk stands
    /// against something), and follows it from the next poll. Does nothing when idle.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "A failed read must never reach the game; it plans nothing.")]
    public void Replan(Vector3 spot)
    {
        try
        {
            lock (gate)
            {
                if (active && target is { } guided && field.ReadPose() is { } pose)
                {
                    route.Avoid(guided.Unit, pose, spot);
                }
            }
        }
        catch (Exception)
        {
            // A failed read must never reach the game; it plans nothing.
        }
    }

    /// <summary>The player's cancel: stops guiding and says so. Does nothing when idle.</summary>
    public void Stop()
    {
        if (End())
        {
            announcer.Announce(new Announcement(OffText, Interrupt: true));
        }
    }

    /// <summary>An event scene started (its <c>message/event</c> file compiled, <see cref="Metaphor.Core.Messages.
    /// EventStartHold.SceneOf"/>): the story has moved on, so the target may be stale (#1581, by ear 2026-12-04, game
    /// build 548ddc95: the fort scene's <c>e03_004_001.msg</c> compiled 5 s after the beep paused, and the beep resumed
    /// toward the old target after it). Ends guiding at once, and says <see cref="OffText"/> once free roam has held
    /// <see cref="FreeRoamSettleMilliseconds"/> after it. Does nothing when idle; safe from any thread.</summary>
    public void SceneStarted(string scene)
    {
        lock (gate)
        {
            if (target is null)
            {
                return;
            }
            EndLocked();
            offLine.Owe();
        }
        log?.Invoke($"beacon end: scene {scene}");
    }

    /// <summary>Moves the beacon on to now: reads the field when a poll is due, stops on arrival or on leaving free
    /// roam, and starts or ends a pulse when one is due. Returns at once when idle. A read that throws stops it
    /// silently, so nothing reaches the game.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "A failed read must never reach the game; it stops the beacon.")]
    public void Tick()
    {
        if (!active)
        {
            if (offLine.Due() is { } line)
            {
                announcer.Announce(new Announcement(line, Interrupt: true));
            }
            return;
        }
        string? reached = null;
        string? off = null;
        var straight = false;
        try
        {
            lock (gate)
            {
                if (target is not { } guided)
                {
                    return;
                }
                var now = milliseconds();
                if (!polled || now - polledAt >= PollMilliseconds)
                {
                    polled = true;
                    polledAt = now;
                    // Out of free roam the beep pauses and comes back when free roam has held (#702, #709); on another
                    // map it ends.
                    if (!pauseOn())
                    {
                        // The pause is its own setting while it is tested (#783): off, leaving free roam ends the
                        // beep as before.
                        paused = false;
                        if (!field.InFreeRoam())
                        {
                            EndLocked();
                            return;
                        }
                    }
                    else if (!roam.Open())
                    {
                        if (!paused)
                        {
                            paused = true;
                            sounding = false;
                            cues.Silence(ToneChannel.Guidance);
                            log?.Invoke("beacon pause: not free roam" + Locks());
                        }
                        return;
                    }
                    if (paused)
                    {
                        paused = false;
                        log?.Invoke("beacon resume: free roam held" + Locks());
                        nextPulseAt = now;
                        // Back on another map the target is gone: it ends and says so (#1581).
                        if (field.MapId() != map)
                        {
                            EndLocked();
                            off = offLine.Line();
                            log?.Invoke("beacon end: map changed");
                            return;
                        }
                    }
                    if (field.ReadPose() is not { } pose)
                    {
                        EndLocked();
                        return;
                    }
                    var (far, _, inReach) = Nearby.Measure(pose, guided.Unit, guided.DoorReachValue);
                    if (Arrived(far, inReach) && WaypointRoute.SameFloor(pose, guided.Height))
                    {
                        if (guided.Then?.Invoke(pose) is { } following)
                        {
                            // An intermediate route point (#1796): a soft cue, and on to the next point, saying nothing.
                            target = following;
                            route.Reset();
                            sounding = false;
                            nextPulseAt = now;
                            cues.Silence(ToneChannel.Guidance);
                            cues.Play(Cue.Mark);
                            log?.Invoke("beacon step: route point reached, next point");
                            return;
                        }
                        EndLocked();
                        reached = $"Reached {Name(guided)}";
                        var unit = guided.Unit;
                        log?.Invoke(string.Create(CultureInfo.InvariantCulture,
                            $"beacon reached kind={unit.Kind} at=({unit.X:0.#},{unit.Y:0.#},{unit.Z:0.#}) player=({pose.X:0.#},{pose.Y:0.#},{pose.Z:0.#}) distance={far:0.#} inReach={inReach}"));
                        return;
                    }
                    distance = far;
                    // The beep's direction is from what is ahead on screen, the camera-relative frame (maintainer, by
                    // ear 2026-11-21 on PR #667); the facing, which the reach test needs, stands in when it isn't read.
                    var aim = route.Aim(guided.Unit, pose, now, ref straight) ??
                        new Vector3(guided.Unit.X, guided.Unit.Y, guided.Unit.Z);
                    // As near as the cells go (#1871): said once, and the beep goes on, for an exit past the edge.
                    reached = route.AtEdge(pose) ? NearestText + Name(guided) : null;
                    bearing = CameraFrame.Bearing(pose, aim.X, aim.Z);
                    elevation = CameraFrame.Elevation(pose, aim.X, aim.Y, aim.Z);
                }
                if (paused)
                {
                    return;
                }
                if (sounding && now >= pulseEndsAt)
                {
                    cues.Silence(ToneChannel.Guidance);
                    sounding = false;
                }
                if (now >= nextPulseAt)
                {
                    // Placed by the shared frame: muffled behind and narrowed by height while on (#903, #650). No
                    // near-field glide (#1035): the aim is a corner or the target, not something passed nearby.
                    cues.Hold(ToneChannel.Guidance,
                        placement.Place(new HeldTone(Hertz(bearing), 0, Volume), bearing, elevation));
                    sounding = true;
                    pulseEndsAt = now + PulseMilliseconds;
                    nextPulseAt = now + IntervalMilliseconds(distance);
                }
            }
        }
        catch (Exception)
        {
            End();
            return;
        }
        finally
        {
            if (reached is not null)
            {
                announcer.Announce(new Announcement(reached, Interrupt: true));
            }
            else if (off is not null)
            {
                announcer.Announce(new Announcement(off, Interrupt: true));
            }
            else if (straight)
            {
                announcer.Announce(new Announcement(NoPathText, Interrupt: false));
            }
        }
    }

    /// <summary>What the lines call <paramref name="guided"/>: its name, or its kind.</summary>
    internal static string Name(BeaconTarget guided) => guided.Unit.Name ?? Nearby.KindWord(guided.Unit.Says);

    private bool End()
    {
        lock (gate)
        {
            if (target is null)
            {
                return false;
            }
            EndLocked();
            return true;
        }
    }

    /// <summary>The map now, or null when it can't be read: a read that throws never reaches the game.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "A failed read must never reach the game; it reads as unknown.")]
    private int? MapOrNull()
    {
        try
        {
            return field.MapId();
        }
        catch (Exception)
        {
            return null;
        }
    }

    // The player's lock values for a pause or resume log line (#702's probe); empty without the message log, so out of dev mode.
    private string Locks() => log is not null && field.PlayerLocks() is { } locks ? " " + locks : "";

    private void EndLocked()
    {
        target = null;
        active = false;
        sounding = false;
        cues.Silence(ToneChannel.Guidance);
    }
}
