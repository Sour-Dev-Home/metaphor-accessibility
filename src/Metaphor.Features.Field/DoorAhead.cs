using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Numerics;
using Metaphor.Core;
using Metaphor.Core.Announcements;

namespace Metaphor.Features.Field;

/// <summary>Says when the next door on the route the beacon follows is shut (#2056): "Shut door ahead", with "marked
/// locked" when the game's own prompt and map show it locked, and, in the same line, what <see cref="GateWaits"/> says the
/// door waits for. The route still leads to the door, since the player opens it there; a target that is itself a shut door
/// is said too. A door whose state is unread or unknown ends the look ahead with nothing said, and so does having no route: the
/// mod never claims a state it didn't read. The state's meaning is static reading
/// (docs/findings/field-door-open-and-lock-state-static.md, game build 548ddc95, Steam build 18330018), and the setting passed
/// by ear on 2026-12-17 (#2154). Idea: Unseen Desire (see <see cref="DoorState"/>).
/// <para>The field controls call <see cref="Check"/> on every keyboard read, as for <see cref="ReachCallouts"/>. It reads
/// the field only in free roam, with a route, and at most once per <see cref="CheckIntervalMilliseconds"/>. A door is said
/// once per start of the guidance; again after it was seen open, its mark changed, or the guidance ended or changed map, so
/// nothing learned outlives a reload. Saying it on the way is Unseen Desire's idea too (GPL-3.0,
/// github.com/AquaRose7/unseen-desire, commit a849efc9baa7fd12f665f66d782ebe139b64c199,
/// p5r.accessibility/Components/Navigation/MapCursor.cs lines 445-446), re-implemented; no code taken.</para></summary>
[Metaphor.Core.Settings.FeatureSetting<ExamineFeature>(ExamineFeature.ShutDoors)]
public sealed class DoorAhead
{
    /// <summary>The least time between two reads of the field.</summary>
    public const long CheckIntervalMilliseconds = 250;

    /// <summary>How far along the route a door is looked for: about a second and a half's run
    /// (<see cref="Beacon.ArrivalDistance"/>'s speed). Ours, to tune by ear.</summary>
    public const double LookAhead = 1000;

    /// <summary>How near the route must pass a door, across the ground, to lead through it: what shut chapter 1's
    /// openings in the virtual walk (#2037). The game's own door shape is [NEEDS VERIFICATION].</summary>
    public const double OnRoute = 100;

    /// <summary>The height difference within which a door is on the route's floor.</summary>
    public const double SameFloor = 150;

    /// <summary>What is said for a shut door.</summary>
    public const string ShutText = "Shut door ahead";

    /// <summary>What is said for a shut door the game marks locked.</summary>
    public const string LockedText = "Shut door ahead, marked locked";

    private readonly Lock gate = new();
    private readonly IFieldReads field;
    private readonly FreeRoamGate roam;
    private readonly IAnnouncer announcer;
    private readonly Func<long> milliseconds;
    private readonly Func<bool> on;
    private readonly Action<string>? log;
    private readonly List<(Vector3 At, bool Locked)> said = [];
    private readonly GateWaits? gates;
    private int? saidOn;
    private int saidFor;
    private long checkedAt;
    private bool checkedOnce;

    /// <summary>Callouts that read <paramref name="field"/> while <paramref name="on"/> says so, speak through
    /// <paramref name="announcer"/>, keep time by <paramref name="milliseconds"/> and write each door said, as numbers, to
    /// <paramref name="log"/> when there is one (dev mode). <paramref name="gates"/> adds what a door waits for.</summary>
    public DoorAhead(
        IFieldReads field, IAnnouncer announcer, Func<long> milliseconds, Func<bool> on, Action<string>? log = null,
        GateWaits? gates = null)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(milliseconds);
        ArgumentNullException.ThrowIfNull(on);
        this.field = field;
        roam = new FreeRoamGate(field);
        this.announcer = announcer;
        this.milliseconds = milliseconds;
        this.on = on;
        this.log = log;
        this.gates = gates;
    }

    /// <summary>Looks along <paramref name="beacon"/>'s route when a check is due, and says its next door when that is
    /// shut and wasn't said yet. A read that throws says nothing, so it never reaches the game.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "A failed read must never reach the game; it says nothing.")]
    public void Check(Beacon beacon)
    {
        ArgumentNullException.ThrowIfNull(beacon);
        string? text = null;
        lock (gate)
        {
            var now = milliseconds();
            if (checkedOnce && now - checkedAt < CheckIntervalMilliseconds)
            {
                return;
            }
            (checkedOnce, checkedAt) = (true, now);
            try
            {
                if (!beacon.Active || !on())
                {
                    said.Clear();
                    return;
                }
                if (saidFor != beacon.Starts)
                {
                    saidFor = beacon.Starts;
                    said.Clear();
                }
                if (beacon.RouteAhead is { Count: > 0 } route && roam.Open() && field.Read() is { } view)
                {
                    text = Look(view, route, beacon.Target);
                }
            }
            catch (Exception)
            {
                return;
            }
        }
        if (text is not null)
        {
            // Queued: the beep goes on, and the player may have just heard where it leads.
            announcer.Announce(new Announcement(text, Interrupt: false));
        }
    }

    /// <summary>The next door <paramref name="route"/> leads through from where the view's player stands, within
    /// <see cref="LookAhead"/>, with how far along it is and how near the route passes it: the first that isn't known to
    /// be open; null for none. A door within <see cref="OnRoute"/> of <paramref name="goal"/>, a target that isn't a
    /// door, is left out.</summary>
    internal static (FieldUnit Door, double Along, double Off)? Next(
        FieldView view, IReadOnlyList<Vector3> route, Vector3? goal)
    {
        (FieldUnit Door, double Along, double Off)? next = null;
        foreach (var unit in view.Units)
        {
            if (unit.Kind != FieldKind.Door || unit.Door?.Opened == true ||
                (goal is { } end && Vector2.Distance(new(unit.X, unit.Z), new(end.X, end.Z)) <= OnRoute) ||
                Along(new(view.X, view.Y, view.Z), route, new(unit.X, unit.Y, unit.Z)) is not var (along, off) ||
                (next is { } nearer && nearer.Along <= along))
            {
                continue;
            }
            next = (unit, along, off);
        }
        return next;
    }

    private string? Look(FieldView view, IReadOnlyList<Vector3> route, BeaconTarget? target)
    {
        if (saidOn != view.MapId)
        {
            saidOn = view.MapId;
            said.Clear();
        }
        // A door seen open is said again should it shut.
        foreach (var unit in view.Units)
        {
            if (unit.Kind == FieldKind.Door && unit.Door?.Opened == true)
            {
                Forget(unit);
            }
        }
        // A door beside a target of another kind isn't on the way: the route ends before going through it.
        var goal = target is { Unit: { Kind: not FieldKind.Door } to } ? new Vector3(to.X, to.Y, to.Z) : (Vector3?)null;
        if (Next(view, route, goal) is not var (door, along, off) || door.Door is not { Shut: true } state)
        {
            return null;
        }
        var at = new Vector3(door.X, door.Y, door.Z);
        if (said.Contains((at, state.MarkedLocked)))
        {
            return null;
        }
        // Worked out before the door counts as said, so a read that throws leaves it to be said.
        var waits = gates?.For(view, door, shutSaid: true);
        Forget(door);
        said.Add((at, state.MarkedLocked));
        log?.Invoke(string.Create(CultureInfo.InvariantCulture,
            $"door ahead id={door.Id ?? "?"} along={along:0} off={off:0} {state.Log}"));
        var shut = state.MarkedLocked ? LockedText : ShutText;
        return waits is null ? shut : $"{shut}. {waits}";
    }

    private void Forget(FieldUnit door) => said.RemoveAll(was => was.At == new Vector3(door.X, door.Y, door.Z));

    // How far along the route from start it first passes within OnRoute of the door on its floor, at the nearest point of
    // that leg, and how near; null when it doesn't within LookAhead.
    private static (double Along, double Off)? Along(Vector3 start, IReadOnlyList<Vector3> route, Vector3 door)
    {
        var walked = 0.0;
        var from = start;
        foreach (var to in route)
        {
            var leg = new Vector2(to.X - from.X, to.Z - from.Z);
            var length = leg.Length();
            var t = length < 1e-3f
                ? 0 : Math.Clamp(Vector2.Dot(new(door.X - from.X, door.Z - from.Z), leg) / (length * length), 0, 1);
            var near = Vector3.Lerp(from, to, t);
            var off = Vector2.Distance(new(near.X, near.Z), new(door.X, door.Z));
            var along = walked + (t * length);
            if (along > LookAhead)
            {
                return null;
            }
            if (off <= OnRoute && Math.Abs(near.Y - door.Y) <= SameFloor)
            {
                return (along, off);
            }
            walked += length;
            from = to;
        }
        return null;
    }
}
