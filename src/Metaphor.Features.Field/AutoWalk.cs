using System.Globalization;
using System.Numerics;
using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Navigation;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>Auto-walk (#184): the walk key or chord starts the guidance beep (#183) toward what the player picked when
/// it isn't already guiding there (<see cref="FieldControls.WalkStart"/>), and while the beep guides it pushes the
/// game's own left stick toward where the beep points (the next corner of the route, or the target), on the screen's frame (#686), so
/// the player walks there as if holding the stick. It never writes the player's position and never presses a button:
/// all it hands the game is the left stick of a pad read the game made (<see cref="Sticks"/>). It stops, saying
/// "Auto-walk off", on any button, key or left stick the player presses (the right stick turns the camera as it walks,
/// #2147), and silently when the beep ends (it says "Reached") or free roam ends (a line, a menu, a battle, a scripted move), or the map changes. That the field's movement reads
/// the left stick from the pad read the mod changes is [NEEDS VERIFICATION] (docs/findings/pad-sticks-in-pad-state-static.md);
/// so is the game's movement following the camera as the beep does. With no pad connected the pad read isn't made
/// ([NEEDS VERIFICATION], as in PadReadHook; a virtual pad such as Steam Input's may make it with none held), so
/// while no pad read has been made for <see cref="PadGoneMilliseconds"/> it sends the game's movement keys instead
/// (#1502, <see cref="MoveKeys"/>) through the keyboard read the mod already hooks, a movement key the player holds
/// winning; with that off (keyboard walk) it says <see cref="NeedsControllerText"/> and doesn't start. That the field
/// walks on keys added to that read is [NEEDS VERIFICATION] (#1503).</summary>
[FeatureSetting<FieldFeature>(FieldFeature.AutoWalk, FieldFeature.KeyboardWalk, FieldFeature.AutoWalkRoute)]
public sealed class AutoWalk : IInputControls, IStickControls, IKeySender
{
    /// <summary>What is said when the player starts it with nothing picked, nothing guided to and no objective.</summary>
    public const string NoTargetText = "Pick something from the nearby list first";

    /// <summary>What is said when the player starts it with guidance off in the settings.</summary>
    public const string GuidanceOffText = "Guidance is off";

    /// <summary>What is said when the player starts it with no pad read and keyboard walk off (#1502).</summary>
    public const string NeedsControllerText = "Auto-walk needs a controller";

    /// <summary>How long after the last made pad read the pad counts as gone: half a second, many reads at any frame
    /// rate the game runs at.</summary>
    public const long PadGoneMilliseconds = 500;

    /// <summary>What is said when it stops because the player has not moved, even after planning the route again
    /// (#1755, the maintainer's decision of 2026-12-08), so the player takes over.</summary>
    public const string StuckText = "Auto-walk stuck";

    /// <summary>How far ahead of the player, toward where it walks, the spot is that the route is planned around
    /// (#1755): a little short of the 129 units the wall probe read ahead in the by-ear log, so the object it pushed
    /// against is inside <see cref="NavRoutePlanner.AvoidRadius"/> of it; the mod's own choice, [NEEDS VERIFICATION] by
    /// ear (the 129 is from the maintainer's by-ear log of 2026-12-08, game build 548ddc95, not a saved source).
    /// </summary>
    public const double AvoidAheadUnits = 120;

    private readonly Lock gate = new();
    private readonly IFieldReads field;
    private readonly Func<double?> aim;
    private readonly IAnnouncer announcer;
    private readonly Func<bool> on;
    private readonly Func<WalkBindings> bindings;
    private readonly FreeRoamGate roam;
    private readonly Func<MoveKeys?> moveKeys;
    private readonly Func<long> clock;
    private readonly Func<WalkStart> start;
    private readonly Func<bool> guiding;
    private readonly Func<int> interruptions;
    private readonly Func<bool> hold;
    private readonly Action<string>? note;
    private string? stopReason;
    private bool stickMoved;
    private bool stickHeld;
    private int startedAfter;
    private readonly Action<Vector3>? avoid;
    private readonly WalkStall stall;
    private readonly Func<IReadOnlyList<Vector3>> route;
    private readonly RouteSteer steer = new();
    private readonly List<string> steerNotes = [];
    private Vector3? avoidSpot;
    private string? stuckLine;
    private bool walking;
    private int? map;
    private long? padRead;
    private int heldButtons;
    private HashSet<int> heldKeys = [];
    private int previousButtons;
    private bool keyWasDown;

    /// <summary>Auto-walk over <paramref name="field"/>, steering by <paramref name="aim"/> (the beep's bearing from the
    /// screen's facing, left positive, or null when it isn't guiding: <see cref="Beacon.Bearing"/>), speaking through
    /// <paramref name="announcer"/>, on while <paramref name="on"/> says so, on <paramref name="bindings"/>. With no pad
    /// it sends the keys <paramref name="moveKeys"/> gives, or says it needs a controller while that gives null (keyboard
    /// walk off, the default); <paramref name="clock"/> is the mod's clock in milliseconds (#1872). Each start asks <paramref name="start"/> for guidance (<see cref="FieldControls.WalkStart"/>: it starts the
    /// beep toward what the player picked), and it walks while <paramref name="guiding"/> holds, standing still while the
    /// beep has no bearing yet; without them, it walks only while the beep already has a bearing. It stops for good when
    /// <paramref name="interruptions"/> changes (<see cref="Beacon.Interruptions"/>, #2073): guidance carries on by
    /// itself, the walk doesn't. With <paramref name="route"/> giving the guidance route's corners still to walk
    /// (<see cref="Beacon.RouteAhead"/>, none with <see cref="FieldFeature.AutoWalkRoute"/> off), it steers along them
    /// and recovers when stuck (<see cref="RouteSteer"/>, #2143); with none, by the beep's bearing as before. While
    /// <paramref name="hold"/> says so (<see cref="EnemyCloseWarning.Close"/>, #2144) it stands still without stopping,
    /// and walks on when it lets go; the hold speaks for itself.</summary>
    public AutoWalk(
        IFieldReads field, Func<double?> aim, IAnnouncer announcer, Func<bool> on, Func<WalkBindings> bindings,
        Func<long> clock, Func<MoveKeys?>? moveKeys = null, Func<WalkStart>? start = null,
        Func<bool>? guiding = null, Action<Vector3>? avoid = null, Func<int>? interruptions = null,
        Action<string>? note = null, Func<IReadOnlyList<Vector3>>? route = null, Func<bool>? hold = null)
    {
        this.hold = hold ?? (() => false);
        this.note = note;
        this.route = route ?? (() => []);
        this.interruptions = interruptions ?? (() => 0);
        ArgumentNullException.ThrowIfNull(clock);
        this.avoid = avoid;
        this.moveKeys = moveKeys ?? (() => null);
        this.clock = clock;
        this.start = start ?? (() => aim() is null ? new(false, NoTargetText) : new(true, "Auto-walk on"));
        this.guiding = guiding ?? (() => aim() is not null);
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(aim);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(on);
        ArgumentNullException.ThrowIfNull(bindings);
        this.field = field;
        this.aim = aim;
        this.announcer = announcer;
        this.on = on;
        this.bindings = bindings;
        roam = new FreeRoamGate(field);
        stall = new WalkStall(field, clock);
    }

    /// <summary>Whether it is walking.</summary>
    public bool Walking
    {
        get
        {
            lock (gate)
            {
                return walking;
            }
        }
    }

    /// <summary>Takes one read of the buttons: the walk chord in free roam starts or stops it, and its button is
    /// hidden; while walking, any other button pressed stops it.</summary>
    public int Pad(int pad, int buttons, bool made)
    {
        if (!made)
        {
            return buttons;
        }
        var b = bindings();
        var chord = b.HoldButtons != 0 && b.WalkButton != 0 &&
            (buttons & (b.HoldButtons | b.WalkButton)) == (b.HoldButtons | b.WalkButton);
        bool pressed;
        string? say = null;
        lock (gate)
        {
            padRead = clock();
            pressed = chord && (previousButtons & b.WalkButton) == 0;
            previousButtons = buttons;
            if (walking && !pressed && (buttons & ~heldButtons) != 0)
            {
                Stop(string.Create(CultureInfo.InvariantCulture, $"button 0x{buttons & ~heldButtons:x4}"));
                say = "Auto-walk off";
            }
            heldButtons &= buttons;
        }
        if (pressed && on() && roam.Open())
        {
            say = Toggle(buttons, null);
        }
        NoteStop();
        Say(say);
        return chord && on() && roam.Open() ? buttons & ~b.WalkButton : buttons;
    }

    /// <summary>Takes one read of the keys: the walk key in free roam starts or stops it, and is hidden; while walking,
    /// any other key pressed stops it.</summary>
    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        var key = bindings().WalkKey;
        var down = key != 0 && keys.Contains(key);
        bool pressed;
        string? say = null;
        lock (gate)
        {
            pressed = down && !keyWasDown;
            keyWasDown = down;
            if (walking && keys.Any(k => k != key && !heldKeys.Contains(k)))
            {
                Stop("key pressed");
                say = "Auto-walk off";
            }
            heldKeys.IntersectWith(keys);
        }
        if (!down || !on() || !roam.Open())
        {
            NoteStop();
            Say(say);
            return keys;
        }
        if (pressed)
        {
            say = Toggle(0, keys);
        }
        NoteStop();
        Say(say);
        return [.. keys.Where(k => k != key)];
    }

    /// <summary>Takes one made read of the sticks: while walking, hands the game the left stick pushed fully toward the
    /// beep's aim and the right stick (the camera) as it is; stops on a left stick the player pushes, the beep ending,
    /// free roam ending or a new map. A left stick already pushed when it starts is the player handing over (#2132),
    /// not a push: it stops only on a push after that stick has been let go.</summary>
    public PadSticks Sticks(int pad, int buttons, PadSticks sticks)
    {
        string? say = null;
        double? toward = null;
        lock (gate)
        {
            // The frame hands the sticks of made pad reads alone.
            padRead = clock();
            // Only the left stick walks, so only it can be held over at the start; the right turns the camera.
            var left = sticks with { RightX = PadSticks.Rest.RightX, RightY = PadSticks.Rest.RightY };
            stickMoved = left.Moved;
            stickHeld &= left.Moved;
            if (!walking)
            {
                return sticks;
            }
            // The right stick turns the camera and walks on (#2147): the beep's bearing is from the camera's heading.
            if (left.Moved && !stickHeld)
            {
                Stop(string.Create(CultureInfo.InvariantCulture, $"left stick pushed ({sticks.LeftX}, {sticks.LeftY})"));
                say = "Auto-walk off";
            }
            else
            {
                toward = Steer();
            }
        }
        say ??= TakeStuck();
        NoteStop();
        Say(say);
        // Bearings are left positive and up on the stick is ahead (docs/findings/pad-sticks-in-pad-state-static.md).
        return toward is { } way ? sticks.WithLeft(-Math.Sin(way), Math.Cos(way)) : sticks;
    }

    /// <summary>Takes one made keyboard read's held keys, after every control (#1502): while walking with no pad read
    /// made lately and keyboard walk on, the movement keys toward the beep's aim; none while the player holds one of
    /// them. It stops as the sticks do on the beep ending, free roam ending or a new map.</summary>
    public IReadOnlyList<int> Sent(IReadOnlyList<int> held)
    {
        ArgumentNullException.ThrowIfNull(held);
        var keys = moveKeys();
        double? toward;
        lock (gate)
        {
            if (!walking || PadSeen())
            {
                return [];
            }
            if (keys is null)
            {
                // The pad went while walking with keyboard walk off: nothing can walk it on.
                Stop("pad gone, keyboard walk off");
                toward = null;
            }
            else
            {
                toward = Steer();
            }
        }
        NoteStop();
        if (TakeStuck() is { } stuck)
        {
            Say(stuck);
            return [];
        }
        if (keys is null)
        {
            Say("Auto-walk off");
            return [];
        }
        return toward is not { } way || held.Any(key => key != 0 && (key == keys.Up || key == keys.Left ||
            key == keys.Down || key == keys.Right))
            ? []
            : keys.Toward(way);
    }

    // The beep's bearing while it may walk on, else null: having stopped, or, while the beep just started has no
    // bearing yet, standing still. Called under the gate.
    private double? Steer()
    {
        var reason = !on() ? "setting off"
            : !roam.Open() ? "free roam ended"
            : field.MapId() != map ? "map changed"
            : !guiding() ? "guidance ended"
            : interruptions() != startedAfter ? "guidance interrupted"
            : null;
        if (reason is not null)
        {
            Stop(reason);
            return null;
        }
        if (hold())
        {
            // Paused (#2144): standing still is no stall, and the route's recovery starts afresh after.
            stall.Restart();
            steer.Restart();
            return null;
        }
        var bearing = aim();
        if (bearing is { } beep && field.ReadPose() is { } pose &&
            steer.Step(pose, route(), beep, clock()) is { Following: true } step)
        {
            // Along the route (#2143): its own stuck test and recovery stand in for the stall test below.
            stall.Restart();
            avoidSpot = step.Avoid ?? avoidSpot;
            if (step.Note is { } line)
            {
                steerNotes.Add(line);
            }
            if (step.Stuck)
            {
                Stop("stuck");
                stuckLine = StuckText;
            }
            return walking ? step.Bearing : null;
        }
        if (bearing is { } way)
        {
            // Stalled (#1755): the first time it plans the route again around the spot ahead, the second it stops.
            var (stuck, around) = stall.Check(way);
            if (stuck)
            {
                Stop("stuck");
                stuckLine = StuckText;
            }
            avoidSpot = around ?? avoidSpot;
        }
        else
        {
            stall.Restart();
        }
        return walking ? bearing : null;
    }

    // Does what the stall check left for outside the gate: asks the route again, or the line to say.
    private string? TakeStuck()
    {
        Vector3? spot;
        string? line;
        lock (gate)
        {
            (spot, avoidSpot, line, stuckLine) = (avoidSpot, null, stuckLine, null);
        }
        if (spot is { } around)
        {
            avoid?.Invoke(around);
        }
        return line;
    }

    // Whether a pad read was made lately. Called under the gate.
    private bool PadSeen() => padRead is { } at && clock() - at <= PadGoneMilliseconds;

    // Stops it, or starts guidance and walks; the line to say, or null when the beep said its own.
    private string? Toggle(int buttons, IReadOnlyList<int>? keys)
    {
        lock (gate)
        {
            if (walking)
            {
                Stop(keys is null ? "walk chord" : "walk key");
                return "Auto-walk off";
            }
            if (!PadSeen() && moveKeys() is null)
            {
                return NeedsControllerText;
            }
        }
        // Outside the gate: starting the beep speaks. Counted first, so an interruption meanwhile stops the walk.
        var before = interruptions();
        var guided = start();
        if (!guided.Guiding)
        {
            return guided.Line;
        }
        lock (gate)
        {
            walking = true;
            startedAfter = before;
            stall.Restart();
            steer.Restart();
            map = field.MapId();
            heldButtons = buttons;
            heldKeys = keys is null ? [] : [.. keys];
            stickHeld = stickMoved && PadSeen();
            return guided.Line;
        }
    }

    // Stops it, keeping why for NoteStop. Called under the gate.
    private void Stop(string reason)
    {
        walking = false;
        stopReason = reason;
    }

    // Notes why it last stopped (#2132), outside the gate, so a session's report log names what stopped the walk; and
    // before that what the route steering did when stuck (#2143).
    private void NoteStop()
    {
        string? reason;
        string[] steered;
        lock (gate)
        {
            (reason, stopReason) = (stopReason, null);
            steered = [.. steerNotes];
            steerNotes.Clear();
        }
        foreach (var line in steered)
        {
            note?.Invoke(line);
        }
        if (reason is not null)
        {
            note?.Invoke("auto-walk off: " + reason);
        }
    }

    private void Say(string? text)
    {
        if (text is not null)
        {
            announcer.Announce(new Announcement(text, Interrupt: true));
        }
    }
}
