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
/// <param name="OnGround">Whether the target's height is walkable ground's, so that ground above or below it is no way
/// there (#2048): a route to it stays on its floor.</param>
/// <param name="Floor">The target's floor, when that is known and its ground's height isn't (#2102).</param>
/// <param name="Room">For a target that serves one room of the map (#2109), what to do as the player leaves it.</param>
/// <param name="Arrival">For a way on that the player must use, such as a lift (#2224), what is said on reaching it
/// instead of <see cref="ObjectiveGuide.AtExitText"/>; null for that.</param>
public sealed record BeaconTarget(
    FieldUnit Unit, int? DoorReachValue, float? Height = null, Func<FieldPose, BeaconTarget?>? Then = null,
    bool OnGround = false, FloorSpan? Floor = null, RoomTarget? Room = null, string? Arrival = null);

/// <summary>A repeating tone toward a target picked from the nearby list (#183): panned by its bearing from the camera's
/// heading (what is ahead on screen; the player's facing when the camera isn't read), higher ahead than behind (stereo
/// alone can't tell them apart), and pulsing faster as the target nears. With a route planner it points at the next
/// corner of a route over the navmesh (#690, <see cref="RouteFollower"/>), planned off the game's thread; with no route
/// it points straight at the target, and says once when that is because none was found. When none reaches the target
/// but one leads part of the way, it follows that and says so (#2021). It stops on arrival at the target itself
/// (the game's reach test for the target's kind, or within <see cref="ArrivalDistance"/>), on <see cref="Stop"/>, on
/// a scene starting or free roam coming back on another map (saying so, #1581), and silently on
/// leaving free roam with the pause off or when the player can't be read. With <see cref="FieldFeature.GuidanceResume"/>
/// on it carries on by itself after a scene or on another map (#2073, BeaconAgain.cs). <see cref="Tick"/> is called
/// on every input read; it reads the field at most once per <see cref="PollMilliseconds"/>, and allocates nothing
/// between a pulse's start and the next except when a route is asked for. Its keys are gated by
/// <see cref="FieldFeature.Guidance"/> in <see cref="FieldControls"/> (#661).</summary>
[FeatureSetting<FieldFeature>(FieldFeature.Guidance, FieldFeature.GuidancePause, FieldFeature.GuidanceResume)]
public sealed partial class Beacon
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

    /// <summary>What is said, once per start, when no route reaches the target but one leads part of the way (#2021:
    /// map 143's walkable cells break between the player and the marker); <see cref="NearestText"/> follows at its end.
    /// </summary>
    public const string PartWayText = "No full path found, guiding part of the way";

    /// <summary>What is said, before the target's name, once the player is as near as the walkable cells go to a target
    /// past them (#1871: an inn's door, its marker inside); the beep goes on.</summary>
    public const string NearestText = "Nearest walkable point to ";

    /// <summary>What is said on coming to one of the game's own spots that cross a break in the floor (#2054): the beep
    /// then plays from the landing, and the game's press that talks to a person uses the spot once the player faces
    /// that way (docs/findings/field-action-spots-join-areas-static.md) [NEEDS VERIFICATION by ear].</summary>
    public const string CrossingText = "Crossing here. Face the beep and interact to go across";

    /// <summary><see cref="CrossingText"/> at a spot whose action is a jump up (#2102, <see cref="CrossingKind.JumpUp"/>).
    /// </summary>
    public const string JumpUpText = "Jump up here. Face the beep and interact";

    /// <summary><see cref="CrossingText"/> at a spot whose action is a jump down.</summary>
    public const string JumpDownText = "Jump down here. Face the beep and interact";

    /// <summary>What is said at a crossing's spot, by what using it does.</summary>
    public static string TextFor(CrossingKind kind) => kind switch
    {
        CrossingKind.JumpUp => JumpUpText,
        CrossingKind.JumpDown => JumpDownText,
        _ => CrossingText,
    };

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
    private readonly Func<bool> resumeOn;
    private int? map;
    private bool paused;
    private BeaconTarget? target;
    // The target still being picked (#2040), with its task, or both null. Active without a target only then.
    private BeaconChoice? choice;
    private Task<BeaconTarget>? picking;
    private long pickingSince;
    private volatile bool active;
    private bool polled;
    private long polledAt;
    private double distance;
    private double bearing;
    private double elevation;
    private bool waiting;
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
    /// step" (#1581); none when null or it gives null. <paramref name="resumeOn"/> says whether guidance carries on by
    /// itself after an interruption (<see cref="FieldFeature.GuidanceResume"/>, off when null), which needs the pause.
    /// </summary>
    public Beacon(
        IFieldReads field, ICuePlayer cues, IAnnouncer announcer, Func<long> milliseconds, Action<string>? log = null,
        IRoutePlanner? routes = null, Func<Func<RoutePlan>, Task<RoutePlan>>? run = null, Func<bool>? pauseOn = null,
        CuePlacement? placement = null, Func<string?>? nextStep = null, Func<bool>? resumeOn = null)
    {
        this.pauseOn = pauseOn ?? (() => true);
        this.resumeOn = () => resumeOn?.Invoke() == true && this.pauseOn();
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

    /// <summary>What it guides to, or null while idle or still picking (<see cref="Choice"/>): auto-walk's target with
    /// nothing picked (#184).</summary>
    public BeaconTarget? Target => active ? Volatile.Read(ref target) : null;

    /// <summary>Whether it waits for the game to give control back, to carry on by itself (#2073).</summary>
    internal bool Interrupted => Volatile.Read(ref interrupted);

    /// <summary>Whether it waits without a beep for a map with something to guide to, its exit reached or this area
    /// having no objective (#2073).</summary>
    internal bool Held => Volatile.Read(ref held);

    /// <summary>The target still being picked off the game's thread (#2040), or null.</summary>
    internal BeaconChoice? Choice => Volatile.Read(ref choice);

    /// <summary>Where the beep points, as last read: its bearing from the screen's facing (left positive, the next
    /// corner of a route or the target itself), or null while idle, paused, before the first read or facing over an
    /// action crossing, where the player's own press is next (#2054). What auto-walk steers by (#184).</summary>
    public double? Bearing
    {
        get
        {
            lock (gate)
            {
                return target is not null && polled && !paused && !waiting ? bearing : null;
            }
        }
    }

    /// <summary>The corners still to walk on the route followed, the next one first; none while idle, paused or without a
    /// route. What <see cref="DoorAhead"/> looks along (#2056).</summary>
    internal IReadOnlyList<Vector3> RouteAhead
    {
        get
        {
            lock (gate)
            {
                return target is not null && polled && !paused ? route.Ahead : [];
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

    /// <summary>Starts guiding to <paramref name="next"/>, in place of any target before, and says so.
    /// <paramref name="from"/> is where to look for it again after an interruption, the same place when null.</summary>
    public void Start(BeaconTarget next, BeaconSource? from = null)
    {
        ArgumentNullException.ThrowIfNull(next);
        var startMap = MapOrNull();
        lock (gate)
        {
            ResetLocked(startMap);
            target = next;
            source = from ?? BeaconSource.Place(next);
        }
        LogStart(next.Unit);
        announcer.Announce(new Announcement($"Guiding to {Name(next)}", Interrupt: true));
    }

    /// <summary>Starts guiding to what <paramref name="next"/> picks, in place of any target before, picked off the game's
    /// thread (#2040). Says "Guiding to" at once when the name doesn't depend on the pick, else
    /// <see cref="BeaconChoice.FindingText"/>, and "Guiding to" or <see cref="ObjectiveGuide.ArrivedText"/> once
    /// picked. The beacon is on from now, so a second press, a scene, another start or leaving free roam drops the
    /// pick; with <see cref="FieldFeature.GuidanceResume"/> on, what interrupts it has <paramref name="from"/> asked
    /// again.</summary>
    public void Start(BeaconChoice next, BeaconSource? from = null)
    {
        ArgumentNullException.ThrowIfNull(next);
        var startMap = MapOrNull();
        lock (gate)
        {
            var begun = next.Begin();
            ResetLocked(startMap);
            target = null;
            source = from;
            choice = next;
            picking = begun;
            pickingSince = milliseconds();
            // Said under the gate, so no other thread's poll, press or scene can say its line first.
            announcer.Announce(new Announcement(
                next.Name is { } name ? $"Guiding to {name}" : BeaconChoice.FindingText, Interrupt: true));
        }
        log?.Invoke("beacon picking: routes asked");
    }

    // What every start sets, under the gate: on, on this map, nothing read, said or picked yet.
    private void ResetLocked(int? startMap)
    {
        map = startMap;
        paused = false;
        interrupted = false;
        (againOwed, againAt, againName, resumedAt) = (false, null, null, null);
        (held, exit, loadAsked, noneSaid, storyMoved) = (false, null, false, false, false);
        (sceneComing, keptAt, returning, findingSaid, fresh) = (false, null, false, false, true);
        DropChoiceLocked();
        route.Reset();
        polled = false;
        waiting = false;
        sounding = false;
        nextPulseAt = milliseconds();
        offLine.Forget();
        active = true;
    }

    private void DropChoiceLocked()
    {
        choice?.Drop();
        choice = null;
        picking = null;
    }

    private void LogStart(FieldUnit unit) => log?.Invoke(string.Create(CultureInfo.InvariantCulture,
        $"beacon start kind={unit.Kind} at=({unit.X:0.#},{unit.Y:0.#},{unit.Z:0.#}) named={unit.Name is not null}"));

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
                    route.Avoid(guided, pose, spot);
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
    /// <see cref="FreeRoamSettleMilliseconds"/> after it. Does nothing when idle; safe from any thread.
    /// With <see cref="FieldFeature.GuidanceResume"/> on it only interrupts the guidance, whose target is then looked for
    /// again (#2073).</summary>
    public void SceneStarted(string scene)
    {
        lock (gate)
        {
            if (!active)
            {
                return;
            }
            if (resumeOn())
            {
                InterruptLocked($"scene {scene}");
                (storyMoved, sceneComing) = (true, true);
                atCrossing = false;
                return;
            }
            EndLocked();
            offLine.Owe();
        }
        log?.Invoke($"beacon end: scene {scene}");
    }

    /// <summary>What the lines call <paramref name="guided"/>: its name, or its kind.</summary>
    internal static string Name(BeaconTarget guided) => guided.Unit.Name ?? Nearby.KindWord(guided.Unit.Says);

    private bool End()
    {
        lock (gate)
        {
            if (!active)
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


    private void EndLocked()
    {
        target = null;
        DropChoiceLocked();
        active = false;
        interrupted = false;
        held = false;
        source = null;
        sounding = false;
        cues.Silence(ToneChannel.Guidance);
    }
}
