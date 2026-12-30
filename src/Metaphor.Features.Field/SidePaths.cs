using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Numerics;
using Metaphor.Core.Announcements;
using Metaphor.Core.Cues;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>How the side paths are told (#2170).</summary>
public enum SidePathSound
{
    /// <summary>Spoken: "Opening on the left", "Path forks", "Dead end ahead".</summary>
    Words,

    /// <summary>A short soft cue: <see cref="Cue.SidePath"/> from the opening's side (centred for a fork), or
    /// <see cref="Cue.DeadEnd"/>.</summary>
    Cue,
}

/// <summary>What the side paths need to say an edge beside a side path (#2217): whether to (<paramref name="On"/>, the
/// drop callouts' setting), each map's <see cref="EdgePlaces"/> (<paramref name="Places"/>, as
/// <see cref="EdgeCallouts.Loader"/>), and whether a crossing's story flag lets it be used (<paramref name="Usable"/>).
/// </summary>
public sealed record SidePathEdges(Func<bool> On, Func<int, Task<EdgePlaces?>> Places, Func<int?, bool> Usable);

/// <summary>While walking, says the openings, forks and dead ends of the corridor ahead (#2170), once per spot, so side
/// paths can be found without bumping into them. It reads the map's walk cells (<see cref="NavEdges.Floor"/>, the same
/// <c>.NAV</c> cells the guidance routes use, #1580, #1869) on the player's floor, along the way the player has walked
/// over the last <see cref="StepUnits"/>, and asks <see cref="SidePathScan"/> what lies ahead.
/// <para>It speaks only in free roam (<see cref="FreeRoamGate"/>: not in battles, menus or dialogue), never while the
/// screen reader is speaking (guidance, dialogue or anything else), and only after the player has moved, so standing
/// still is quiet. A spot said is not said again, by any kind, until the player is <see cref="LeaveUnits"/> from it.
/// What the game does at the spots it finds is [NEEDS VERIFICATION] by ear: props are not in the cells
/// (docs/findings/mine-props-not-in-walk-cells-static.md).</para>
/// <para>A dead end is not said where a door or exit stands at the floor's end (<see cref="DoorWithin"/>,
/// <see cref="AreaExits.Near"/>), nor on a map whose whole floor is no longer than <see cref="SmallFloor"/>, as a
/// shop's is (#2527).</para>
/// <para>In words, with <see cref="SidePathEdges"/> on, an opening or fork says the nearest drop or game's own way down
/// beside its branch (<see cref="EdgeCalloutScan.BesidePath"/> in the shipped edges data,
/// docs/findings/field-edges-and-heights-static.md, game build 548ddc95…): "Opening on the left, drop beside it". The
/// same drop is said beside a side path once per approach (<see cref="EdgeCallouts.LeaveUnits"/>), and nothing is
/// added when the map's data is not loaded or holds nothing there (#2217).</para></summary>
[FeatureSetting<SoundFeature>(SoundFeature.SidePaths)]
public sealed class SidePaths : IInputControls
{
    /// <summary>How far the player must move before the way they walk is read again and the cells are looked at: about
    /// a step.</summary>
    public const float StepUnits = 100;

    /// <summary>A move longer than this between two reads is a jump (a load, a warp), not a walk: the way is read
    /// afresh.</summary>
    public const float JumpUnits = 1000;

    /// <summary>How far from a spot said the player must be before it is forgotten, and can be said again.</summary>
    public const float LeaveUnits = 600;

    /// <summary>A find within this of a spot already said is the same spot.</summary>
    public const float SameSpotUnits = 400;

    /// <summary>The height difference within which a cell is on the player's floor: a little over a step up a slope
    /// [NEEDS VERIFICATION] by ear on the mine's ramps.</summary>
    public const float FloorHeight = 200;

    /// <summary>How near a dead end's spot a door makes it no dead end (#2527): 3 steps, the doors' longest reach. The
    /// one heard in front of a shop was 43 units from its door.</summary>
    public const float DoorWithin = 300;

    /// <summary>A map whose floor is no longer than this either way, 16 steps, is a small room, with no dead ends
    /// (#2527). The shops' are up to 1,560 units long, by the world model's areas (game build 548ddc95…, Steam build
    /// 18330018; docs/findings/area-overview-missing-doors-and-shop-kinds.md).</summary>
    public const float SmallFloor = 1600;

    /// <summary>How long free roam must have held before a side path is told, as the wall tones.</summary>
    public const long FreeRoamSettleMilliseconds = 1000;

    /// <summary>What is said for an opening on the left.</summary>
    public const string LeftText = "Opening on the left";

    /// <summary>What is said for an opening on the right.</summary>
    public const string RightText = "Opening on the right";

    /// <summary>What is said for a fork.</summary>
    public const string ForkText = "Path forks";

    /// <summary>What is said for a dead end.</summary>
    public const string DeadEndText = "Dead end ahead";

    private const double SidePan = 0.8;

    private readonly Lock gate = new();
    private readonly IFieldReads field;
    private readonly IAnnouncer announcer;
    private readonly ICuePlayer cues;
    private readonly Func<bool> on;
    private readonly Func<int, Task<NavEdges?>> edges;
    private readonly Func<bool> speaking;
    private readonly Func<SidePathSound> sound;
    private readonly Action<string>? log;
    private readonly SidePathEdges? besides;
    private readonly FreeRoamGate roam;
    private readonly List<Vector2> said = [];
    private readonly OncePerApproach edgesSaid = new(EdgeCallouts.LeaveUnits);
    private int? map;
    private Vector2? anchor;
    private Vector2? heading;

    /// <summary>Side paths that read <paramref name="field"/>, speak through <paramref name="announcer"/> or play on
    /// <paramref name="cues"/> as <paramref name="sound"/> says, keep time by <paramref name="milliseconds"/>, tell only
    /// while <paramref name="on"/> says so and <paramref name="speaking"/> says nothing is being said, take each map's
    /// cells from <paramref name="edges"/>, write each find to <paramref name="log"/> when there is one (dev mode), and
    /// in words say an edge beside a side path from <paramref name="besides"/> when there is one (#2217).</summary>
    public SidePaths(
        IFieldReads field, IAnnouncer announcer, ICuePlayer cues, Func<long> milliseconds, Func<bool> on,
        Func<int, Task<NavEdges?>> edges, Func<bool> speaking, Func<SidePathSound>? sound = null,
        Action<string>? log = null, SidePathEdges? besides = null)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(cues);
        ArgumentNullException.ThrowIfNull(milliseconds);
        ArgumentNullException.ThrowIfNull(on);
        ArgumentNullException.ThrowIfNull(edges);
        ArgumentNullException.ThrowIfNull(speaking);
        this.field = field;
        this.announcer = announcer;
        this.cues = cues;
        this.on = on;
        this.edges = edges;
        this.speaking = speaking;
        this.sound = sound ?? (() => SidePathSound.Words);
        this.log = log;
        this.besides = besides;
        roam = new FreeRoamGate(field, FreeRoamSettleMilliseconds, milliseconds);
    }

    /// <summary>The settings file's <c>field.sidePathSound</c>: words (the default) or cue.</summary>
    public static SettingChoice Choice { get; } = new(
        "field", "sidePathSound", ["words", "cue"], ["words", "cue"], (int)SidePathSound.Words)
    {
        Spoken = "Side paths told by",
        Description = "How the side paths (`sidePaths`) are told: words, such as \"Opening on the left\"; or cue, a " +
            "short soft sound from the opening's side, in the middle for a fork, and a low falling one for a dead " +
            "end. Testing.",
        Order = 2103,
    };

    /// <summary>The side path sound <paramref name="settings"/> give.</summary>
    public static SidePathSound SoundFrom(ModSettings settings) => (SidePathSound)Choice.From(settings);

    /// <summary>What is said for <paramref name="kind"/>; with <paramref name="clock"/> its side as a clock hour,
    /// "Opening at 9 o'clock" (#2450, <see cref="Directions"/>).</summary>
    public static string Text(SidePathKind kind, bool clock = false) => kind switch
    {
        SidePathKind.OpeningLeft => "Opening " + Directions.Side(Math.PI / 2, clock, 0, 180),
        SidePathKind.OpeningRight => "Opening " + Directions.Side(-Math.PI / 2, clock, 0, 180),
        SidePathKind.Fork => ForkText,
        _ => "Dead end " + Directions.Ahead(clock),
    };

    /// <summary>Whether a find's side is a clock hour (#2450, <see cref="FieldFeature.ClockHours"/>), read on each
    /// find; words when not set.</summary>
    public Func<bool> ClockHours { get; init; } = () => false;

    /// <summary>The area's exits that aren't doors (#2526), which end a floor without a dead end; none when null.</summary>
    public AreaExits? Exits { get; init; }

    /// <inheritdoc/>
    public int Pad(int pad, int buttons, bool made) => buttons;

    /// <summary>Looks ahead on every keyboard read (<see cref="Tick"/>), as the wall tones do; takes no key.</summary>
    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        Tick();
        return keys;
    }

    /// <summary>Reads the field and tells a side path ahead when one is due. A read that throws tells nothing and starts
    /// the way afresh, so it never reaches the game.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "A failed read must never reach the game; it goes quiet.")]
    public void Tick()
    {
        (SidePathFind Find, FieldPose Pose, double Walked, string Text)? tell = null;
        lock (gate)
        {
            try
            {
                tell = Look();
            }
            catch (Exception)
            {
                anchor = null;
                heading = null;
                return;
            }
        }
        if (tell is { } t)
        {
            Tell(t.Find, t.Pose, t.Walked, t.Text);
        }
    }

    // Under the gate: what to tell now, if anything.
    private (SidePathFind, FieldPose, double, string)? Look()
    {
        if (!on() || !roam.Open() || field.MapId() is not { } mapId || field.ReadPose() is not { } pose)
        {
            anchor = null;
            heading = null;
            return null;
        }
        if (map != mapId)
        {
            map = mapId;
            said.Clear();
            edgesSaid.Clear();
            anchor = null;
            heading = null;
        }
        var at = new Vector2(pose.X, pose.Z);
        if (anchor is not { } from || Vector2.Distance(at, from) > JumpUnits)
        {
            anchor = at;
            heading = null;
            return null;
        }
        if (Vector2.Distance(at, from) < StepUnits)
        {
            return null;
        }
        anchor = at;
        heading = at - from;
        Exits?.Prepare(mapId);
        said.RemoveAll(spot => Vector2.Distance(spot, at) > LeaveUnits);
        edgesSaid.Leave(at);
        if (speaking() || edges(mapId) is not { IsCompletedSuccessfully: true, Result: { Floor: { } floor } cells })
        {
            return null;
        }
        var height = pose.Y;
        if (SidePathScan.Find(point => floor(new Vector3(point.X, height, point.Y), FloorHeight), at,
                heading.Value) is not { } find ||
            said.Any(spot => Vector2.Distance(spot, find.Spot) <= SameSpotUnits) ||
            (find.Kind == SidePathKind.DeadEnd && !IsDeadEnd(find.Spot, mapId, pose, cells)))
        {
            return null;
        }
        said.Add(find.Spot);
        log?.Invoke(string.Create(CultureInfo.InvariantCulture,
            $"sidePaths: map={mapId} {find.Kind} at ({find.Spot.X:F0}, {find.Spot.Y:F0}) from ({at.X:F0}, {at.Y:F0})"));
        return (find, pose, Math.Atan2(heading.Value.X, heading.Value.Y), Words(find, mapId, height, heading.Value));
    }

    // Whether the floor's end is one nobody could go on from (#2527): no door or exit there, and not a small room's wall.
    private bool IsDeadEnd(Vector2 spot, int mapId, FieldPose pose, NavEdges cells) =>
        !(cells.Extent <= SmallFloor) && Exits?.Near(mapId, spot.X, pose.Y, spot.Y) != true &&
        field.Read()?.Units.Any(unit => ExitVisits.IsDoor(unit) && Math.Abs(unit.Y - pose.Y) < Nearby.HeightThreshold &&
            Vector2.Distance(new Vector2(unit.X, unit.Z), spot) <= DoorWithin) != true;

    // Under the gate: the words for a find, with the nearest edge beside its branch not yet said on this approach.
    private string Words(SidePathFind find, int mapId, float height, Vector2 walked)
    {
        var text = Text(find.Kind, ClockHours());
        if (sound() != SidePathSound.Words || besides is not { } b || !b.On() ||
            b.Places(mapId) is not { IsCompletedSuccessfully: true, Result: { } data })
        {
            return text;
        }
        var ahead = Vector2.Normalize(walked);
        // Left of the walking line, as SidePathScan's: facing +z, +x is on the left.
        var left = new Vector2(ahead.Y, -ahead.X);
        Vector2[] branches = find.Kind switch
        {
            SidePathKind.OpeningLeft => [left],
            SidePathKind.OpeningRight => [-left],
            SidePathKind.Fork => [left, -left],
            _ => [],
        };
        var edge = branches.Select(branch => EdgeCalloutScan.BesidePath(data, find.Spot, height, branch, b.Usable))
            .OfType<EdgeCallout>().MinBy(e => e.Distance);
        if (edge is null || edgesSaid.Told(edge.Key))
        {
            return text;
        }
        edgesSaid.Mark(edge.Key, edge.Spots);
        log?.Invoke(string.Create(CultureInfo.InvariantCulture,
            $"sidePaths: map={mapId} {edge.Key} \"{edge.Text}\" beside, {edge.Distance:F0} from the opening"));
        return text + ", " + edge.Text + " beside it";
    }

    // The walk's direction, walked, is in radians as CameraFrame's headings.
    private void Tell(SidePathFind find, FieldPose pose, double walked, string text)
    {
        if (sound() == SidePathSound.Words)
        {
            announcer.Announce(new Announcement(text, Interrupt: false) { Kind = SpeechKind.Callout });
            return;
        }
        // The cue's side is the opening's as heard from the camera, which may look another way than the walk.
        var side = find.Kind switch
        {
            SidePathKind.OpeningLeft => Math.PI / 2,
            SidePathKind.OpeningRight => -Math.PI / 2,
            _ => double.NaN,
        };
        if (double.IsNaN(side))
        {
            cues.Play(find.Kind == SidePathKind.DeadEnd ? Cue.DeadEnd : Cue.SidePath, 0);
            return;
        }
        var pan = CameraFrame.Pan(walked + side - CameraFrame.Ahead(pose));
        cues.Play(Cue.SidePath, Math.Clamp(pan, -1, 1) * SidePan);
    }
}
