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
/// "Auto-walk off", on any button, key or stick the player presses, and silently when the beep ends (it says "Reached")
/// or free roam ends (a line, a menu, a battle, a scripted move), or the map changes. That the field's movement reads
/// the left stick from the pad read the mod changes is [NEEDS VERIFICATION] (docs/findings/pad-sticks-in-pad-state-static.md);
/// so is the game's movement following the camera as the beep does. With no pad connected the pad read isn't made
/// ([NEEDS VERIFICATION], as in PadReadHook; a virtual pad such as Steam Input's may make it with none held), so
/// while no pad read has been made for <see cref="PadGoneMilliseconds"/> it sends the game's movement keys instead
/// (#1502, <see cref="MoveKeys"/>) through the keyboard read the mod already hooks, a movement key the player holds
/// winning; with that off (keyboard walk) it says <see cref="NeedsControllerText"/> and doesn't start. That the field
/// walks on keys added to that read is [NEEDS VERIFICATION] (#1503).</summary>
[FeatureSetting<FieldFeature>(FieldFeature.AutoWalk, FieldFeature.KeyboardWalk)]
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
    private int startedAfter;
    private readonly Action<Vector3>? avoid;
    private Vector2? anchor;
    private long anchorAt;
    private bool replanned;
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
    /// itself, the walk doesn't.</summary>
    public AutoWalk(
        IFieldReads field, Func<double?> aim, IAnnouncer announcer, Func<bool> on, Func<WalkBindings> bindings,
        Func<long> clock, Func<MoveKeys?>? moveKeys = null, Func<WalkStart>? start = null,
        Func<bool>? guiding = null, Action<Vector3>? avoid = null, Func<int>? interruptions = null)
    {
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
                walking = false;
                say = "Auto-walk off";
            }
            heldButtons &= buttons;
        }
        if (pressed && on() && roam.Open())
        {
            say = Toggle(buttons, null);
        }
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
                walking = false;
                say = "Auto-walk off";
            }
            heldKeys.IntersectWith(keys);
        }
        if (!down || !on() || !roam.Open())
        {
            Say(say);
            return keys;
        }
        if (pressed)
        {
            say = Toggle(0, keys);
        }
        Say(say);
        return [.. keys.Where(k => k != key)];
    }

    /// <summary>Takes one made read of the sticks: while walking, hands the game the left stick pushed fully toward the
    /// beep's aim; stops on a stick the player pushes, the beep ending, free roam ending or a new map.</summary>
    public PadSticks Sticks(int pad, int buttons, PadSticks sticks)
    {
        string? say = null;
        double? toward = null;
        lock (gate)
        {
            // The frame hands the sticks of made pad reads alone.
            padRead = clock();
            if (!walking)
            {
                return sticks;
            }
            if (sticks.Moved)
            {
                walking = false;
                say = "Auto-walk off";
            }
            else
            {
                toward = Steer();
            }
        }
        say ??= TakeStuck();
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
                walking = false;
                toward = null;
            }
            else
            {
                toward = Steer();
            }
        }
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
        if (!on() || !roam.Open() || field.MapId() != map || !guiding() ||
            interruptions() != startedAfter)
        {
            walking = false;
            return null;
        }
        var bearing = aim();
        if (bearing is { } way)
        {
            CheckProgress(way);
        }
        else
        {
            // Standing still with no bearing yet is no stall; the count starts again once there is one.
            anchor = null;
        }
        return walking ? bearing : null;
    }

    // The player standing still while it walks (#1755, by ear 2026-12-08: it pushed into an object, the beacon's route
    // asked again and found the same way): after StuckMilliseconds with less than ProgressDistance moved, the first
    // time it plans the route again around the spot ahead, and the second time, still stuck, it stops and says so.
    // Both are the route follower's own stuck test (RouteFollower.StuckMilliseconds, ProgressDistance). Called under
    // the gate; what it wants done outside it is left in stuckLine and avoidSpot.
    private void CheckProgress(double bearing)
    {
        if (field.ReadPose() is not { } pose)
        {
            return;
        }
        var here = new Vector2(pose.X, pose.Z);
        var now = clock();
        if (anchor is not { } at || Vector2.Distance(at, here) >= RouteFollower.ProgressDistance)
        {
            (anchor, anchorAt, replanned) = (here, now, false);
            return;
        }
        if (now - anchorAt < RouteFollower.StuckMilliseconds)
        {
            return;
        }
        anchorAt = now;
        if (replanned)
        {
            walking = false;
            stuckLine = StuckText;
            return;
        }
        replanned = true;
        var heading = CameraFrame.Ahead(pose) + bearing;
        avoidSpot = new Vector3(
            pose.X + (float)(Math.Sin(heading) * AvoidAheadUnits), pose.Y, pose.Z + (float)(Math.Cos(heading) * AvoidAheadUnits));
    }

    // Does what CheckProgress left for outside the gate: asks the route again, or the line to say.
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
                walking = false;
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
            (anchor, replanned) = (null, false);
            map = field.MapId();
            heldButtons = buttons;
            heldKeys = keys is null ? [] : [.. keys];
            return guided.Line;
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

/// <summary>What auto-walk's start found (#184): whether guidance now guides, and the line to say, or null when the
/// beep said its own "Guiding to".</summary>
/// <param name="Guiding">Whether the beep guides, so it may walk.</param>
/// <param name="Line">What to say, or null.</param>
public sealed record WalkStart(bool Guiding, string? Line);

/// <summary>Auto-walk's keys (#184): the key, and the pad's chord of the field's hold button with the walk button.
/// </summary>
/// <param name="WalkKey">The key that starts or stops it.</param>
/// <param name="HoldButtons">The button held for the chord: the field's (<see cref="FieldBindings.HoldButtons"/>).</param>
/// <param name="WalkButton">With <paramref name="HoldButtons"/>: starts or stops it, or 0 for none.</param>
public sealed record WalkBindings(int WalkKey, int HoldButtons, int WalkButton);

/// <summary>The keys of the stick features (#701, #184), in the settings file's <c>keys.field</c>. Buttons are bits of
/// the game's 16-bit pad mask; keys are Windows virtual-key codes.</summary>
/// <param name="ScanKey">The key that says the nearest thing ahead, left, right and behind (#701).</param>
/// <param name="WalkKey">The key that starts or stops auto-walk (#184).</param>
/// <param name="WalkButton">With the field's hold button (<see cref="FieldBindings.HoldButtons"/>): as
/// <paramref name="WalkKey"/>, or 0 for none.</param>
/// <param name="ScanButtons">The pad chord for <paramref name="ScanKey"/>, or 0 for none: RB with R3 (<c>0x0800</c>
/// and <c>0x0004</c>, docs/raw-sources/pad-and-keyboard-state-2026-11-16.md, build 548ddc95, Steam 18330018), a click
/// of the stick the RB scan layer pushes (#1787). RB is held back in free roam (FieldShoulderHold), and R3 is no
/// single-button mod binding in the field; R3 is hidden from the game while the chord is held.</param>
public sealed record StickBindings(int ScanKey, int WalkKey, int WalkButton, int ScanButtons = 0x0800 | 0x0004)
{
    /// <summary>U (<c>0x55</c>) to scan, H (<c>0x48</c>) to walk, and Y on the pad (<c>0x1000</c>) with the field's LB:
    /// proposed, the mod's own choices, free among the mod's field keys and within the game's keyboard read of 8 to
    /// <c>0xEF</c> (docs/raw-sources/pad-and-keyboard-state-2026-11-16.md, which also maps Y to <c>0x1000</c>, game build
    /// 548ddc95…, Steam build 18330018). Whether the game's own keyboard map uses U or H is [NEEDS VERIFICATION], as
    /// for J and K; Y under the held LB never reaches the game (#811's chord rule).</summary>
    public static StickBindings Default { get; } = new(0x55, 0x48, 0x1000);

    /// <summary>The bindings the settings file's <c>keys.field</c> object names, each missing or unusable one the
    /// default.</summary>
    public static StickBindings From(ModSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return new(
            settings.Binding("field", "scanKey", Default.ScanKey),
            settings.Binding("field", "walkKey", Default.WalkKey),
            settings.Binding("field", "walkButton", Default.WalkButton),
            settings.Binding("field", "scanButtons", Default.ScanButtons));
    }
}
