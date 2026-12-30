using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Metaphor.Core.Announcements;
using Metaphor.Core.Cues;
using Metaphor.Core.Input;
using Metaphor.Core.Messages;
using Metaphor.Core.Navigation;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>The field controls (#181), while the player roams the field: the nearby key speaks the list of things
/// nearby (<see cref="Nearby"/>), the pad's next and previous chords step through it one thing at a time, and the place
/// key and chord say where the player is (<see cref="FieldPlace"/>), then the current mission (<see cref="MissionLine"/>,
/// #658). Each read of the keys or a pad also lets the mission line look for a new mission. The game state is read on
/// the press, on the thread
/// that handed it the read, and copied into plain values. Only the exact press is hidden from the game, and only in free
/// roam: the key, or the chord's D-pad button (the held button stays, so the game never sees it let go and pressed
/// again). Elsewhere everything reaches the game. A press is an up-to-down edge of a binding held on any pad or the
/// keyboard, as for the menu controls. Speech goes to the announcer directly: each is an answer the player asked for.
/// The next and previous keys step as the chords do. The guide key and chord start the <see cref="Beacon"/> toward the
/// thing last stepped to, or the nearest not already reached once that step is forgotten, and stop it when it's on;
/// every read of the pad or keyboard moves it on. The nearby list, "where am I" and the guidance beep each have their
/// own setting (#661), read on each input read: one turned off leaves its keys and chords to the game. It takes the
/// reads and picks the press; what each press does is its own part (#724): <see cref="NearbyListControl"/>,
/// <see cref="WhereAmIControl"/>, <see cref="GuideControl"/> and <see cref="ObjectiveControl"/>.</summary>
[FeatureSetting<FieldFeature>(
    FieldFeature.Nearby, FieldFeature.NearbyCategories, FieldFeature.WhereAmI, FieldFeature.Guidance,
    FieldFeature.GuidancePause, FieldFeature.GuidanceResume, FieldFeature.CameraTilt, FieldFeature.ObjectiveGuidance)]
public sealed class FieldControls : IInputControls, IMouseControls, IMessageFileObserver
{
    /// <summary>How long the pad's place on the list lasts after a step; the next step after that starts again at the
    /// nearest.</summary>
    public const long StepMemoryMilliseconds = 10_000;

    /// <summary>How long after <see cref="GuideTo"/> auto-walk's start counts as the same press (#184).</summary>
    public const long HandOverMilliseconds = 500;

    private readonly Lock gate = new();
    private readonly Func<FieldBindings> liveBindings;
    private readonly Func<FieldFeature, bool> isOn;
    private readonly IAnnouncer announcer;
    private readonly Action<string>? log;
    private readonly MissionLine? mission;
    private readonly FieldStrikes? strikes;
    private readonly IReadOnlyList<Action> eachKeyboardRead;
    private readonly NearbyListControl list;
    private readonly WhereAmIControl whereAmI;
    private readonly GuideControl guiding;
    private readonly ObjectiveControl? objective;
    private readonly Func<long> clock;
    // What GuideTo last started and when: the map cursor's walk (#1028) hands its target over on the walk key's press.
    private BeaconTarget? handed;
    private long handedAt;
    // A zero slot in the key list holds an unbound field key, as the field has always read it (#722).
    private readonly KeyPress toObjective = new() { ZeroSlotHoldsUnboundKey = true };
    private readonly KeyPress nearby = new() { ZeroSlotHoldsUnboundKey = true };
    private readonly KeyPress next = new() { ZeroSlotHoldsUnboundKey = true };
    private readonly KeyPress previous = new() { ZeroSlotHoldsUnboundKey = true };
    private readonly KeyPress where = new() { ZeroSlotHoldsUnboundKey = true };
    private readonly KeyPress guide = new() { ZeroSlotHoldsUnboundKey = true };
    private readonly KeyPress categoryNext = new() { ZeroSlotHoldsUnboundKey = true };
    private readonly KeyPress categoryPrevious = new() { ZeroSlotHoldsUnboundKey = true };
    private readonly KeyPress identify = new() { ZeroSlotHoldsUnboundKey = true };
    private readonly KeyPress record = new() { ZeroSlotHoldsUnboundKey = true };
    private readonly Action<string>? recordWaypoint;
    private readonly Beacon beacon;
    private readonly FreeRoamGate roam;
    private readonly Func<bool> fieldIdle;

    /// <summary>Field controls on <paramref name="bindings"/> that read <paramref name="field"/>, name the place through
    /// <paramref name="place"/>, speak through <paramref name="announcer"/>, guide on <paramref name="cues"/>, keep time
    /// by <paramref name="milliseconds"/> and write what each press read, as numbers, to <paramref name="log"/> when
    /// there is one (dev mode, which alone has the identify key), name things by <paramref name="names"/>, and
    /// run <paramref name="reach"/>'s check on each keyboard read when there is one (#644). "Where am I" ends with
    /// <paramref name="mission"/>'s current mission when there is one (#658). With a log and
    /// <paramref name="storyFlag"/>, its record also lists the main-mission flags (<see cref="MainMissionFlags"/>).
    /// The beacon guides along routes from <paramref name="routes"/> when given (#690). <paramref name="stuns"/>' check
    /// runs on each keyboard read when there is one (#772). Every feature is on but the compass words (#700), which
    /// replace the screen's directions rather than add to them, leaving out passers-by (#1405), which lists less, and
    /// guidance carrying on by itself (#2073), which is tested.
    /// </summary>
    public FieldControls(
        FieldBindings bindings, IFieldReads field, FieldPlace place, IAnnouncer announcer, ICuePlayer cues,
        Func<long> milliseconds, Action<string>? log = null, NamesTable? names = null, ReachCallouts? reach = null,
        MissionLine? mission = null, Func<int, bool?>? storyFlag = null, IRoutePlanner? routes = null,
        StunCallouts? stuns = null, TiltWarning? tilt = null, Sonar? sonar = null, WallTones? walls = null,
        RoutePings? routePings = null, ObjectiveGuide? objective = null, FieldStrikes? strikes = null,
        Func<bool>? fieldIdle = null)
        : this(
            () => bindings,
            feature => feature is not (FieldFeature.Compass or FieldFeature.HidePassersBy or FieldFeature.GuidanceResume
                or FieldFeature.ClockHours),
            field, place, announcer, cues, milliseconds, log, names, reach, mission,
            storyFlag, routes, stuns, tilt, sonar, walls, routePings, objective, strikes, fieldIdle: fieldIdle)
    {
        ArgumentNullException.ThrowIfNull(bindings);
    }

    /// <summary>Field controls on the bindings and settings in force, read on each input read (#661):
    /// <paramref name="isOn"/> says whether <see cref="FieldFeature.Nearby"/>, <see cref="FieldFeature.WhereAmI"/> and
    /// <see cref="FieldFeature.Guidance"/> are on, and <see cref="FieldFeature.NearbyCategories"/> the category keys.
    /// <paramref name="tilt"/>'s check and <paramref name="sonar"/>'s tick run on each keyboard read when there are ones
    /// (#828, #827), and "where am I" ends with the tilt's line while <see cref="FieldFeature.CameraTilt"/> is on.
    /// <paramref name="walls"/> tick on each keyboard read too (#830), and <paramref name="routePings"/> ping each place
    /// the list steps to (#831). The objective key starts the beacon toward <paramref name="objective"/>'s answer
    /// (#652) while <see cref="FieldFeature.ObjectiveGuidance"/> is on, and with a log "where am I" also writes its
    /// record. <paramref name="strikes"/>' check runs on each keyboard read when there is one (#696), and it takes each
    /// made pad read and mouse press, for the player's attack (#1154). The beep is placed
    /// by <paramref name="placement"/> (#903, #650). <paramref name="nearbyRadius"/> gives the list's radius in game
    /// units on each use (#931); <see cref="Nearby.Radius"/> when null. With <paramref name="recordWaypoint"/> (dev
    /// mode) and an objective, the record key writes <see cref="ObjectiveGuide.Record"/>'s line to it (#652, #1097);
    /// without one the key reaches the game. "Where am I" ends with <paramref name="date"/>'s line while
    /// <see cref="FieldFeature.HudDate"/> is on (#192). While <paramref name="fieldIdle"/> reads true (the game's own
    /// free roam, before the gates) a held key of a feature that is on is kept from the game even with the gate shut, so
    /// the first press after a map loads doesn't turn the camera (#1539); it acts once the gate opens.
    /// <paramref name="doors"/>' check runs on each keyboard read, along the beacon's route (#2056). The beacon beats
    /// <paramref name="heartbeat"/> on the controller as it guides (#2296).</summary>
    public FieldControls(
        Func<FieldBindings> bindings, Func<FieldFeature, bool> isOn, IFieldReads field, FieldPlace place,
        IAnnouncer announcer, ICuePlayer cues, Func<long> milliseconds, Action<string>? log = null,
        NamesTable? names = null, ReachCallouts? reach = null, MissionLine? mission = null,
        Func<int, bool?>? storyFlag = null, IRoutePlanner? routes = null, StunCallouts? stuns = null,
        TiltWarning? tilt = null, Sonar? sonar = null, WallTones? walls = null, RoutePings? routePings = null,
        ObjectiveGuide? objective = null, FieldStrikes? strikes = null, CuePlacement? placement = null,
        Func<double>? nearbyRadius = null, Landmarks? landmarks = null, Action<string>? recordWaypoint = null,
        HudDate? date = null, Func<bool>? fieldIdle = null, Func<Func<RoutePlan>, Task<RoutePlan>>? routeRun = null,
        DoorAhead? doors = null, Func<InputDevice?>? device = null, BeaconHeartbeat? heartbeat = null)
    {
        ArgumentNullException.ThrowIfNull(bindings);
        ArgumentNullException.ThrowIfNull(isOn);
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(place);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(milliseconds);
        liveBindings = bindings;
        // Without a device source the hint names the keyboard key, as before; a source that knows no device names none.
        var inUse = device ?? (() => InputDevice.Keyboard);
        clock = milliseconds;
        this.isOn = isOn;
        this.announcer = announcer;
        this.log = log;
        this.mission = mission;
        this.strikes = strikes;
        // The checks each keyboard read runs, in the order they always ran.
        eachKeyboardRead = [.. new Action?[]
        {
            mission is null ? null : () => mission.Poll(), reach is null ? null : () => reach.Check(),
            stuns is null ? null : () => stuns.Check(), tilt is null ? null : () => tilt.Check(),
            sonar is null ? null : () => sonar.Tick(), walls is null ? null : () => walls.Tick(),
            routePings is null ? null : () => routePings.Tick(), strikes is null ? null : () => strikes.Check(),
            landmarks is null ? null : () => landmarks.Tick(), doors is null ? null : () => doors.Check(beacon!),
        }.OfType<Action>()];
        beacon = new Beacon(
            field, cues, announcer, milliseconds, log, routes, routeRun, pauseOn: () => this.isOn(FieldFeature.GuidancePause),
            placement: placement, resumeOn: () => this.isOn(FieldFeature.GuidanceResume), heartbeat: heartbeat,
            // The hint said the first time guidance ends by itself (#1581): the objective key or chord of the device last
            // used (#2066), or nothing when there is none or the device isn't known.
            nextStep: () => ObjectiveOn() && liveBindings().ObjectiveName(inUse())
                is { } key ? $"Press {key} for the next step" : null);
        list = new NearbyListControl(
            field, names ?? NamesTable.Empty, isOn, milliseconds, nearbyRadius ?? (() => Nearby.Radius), log,
            routePings, reach?.Gates);
        whereAmI = new WhereAmIControl(field, place, isOn, log, mission, storyFlag, tilt, objective, date);
        guiding = new GuideControl(beacon, field, list, () => this.isOn(FieldFeature.Guidance));
        this.objective = objective is null ? null : new ObjectiveControl(objective, field, milliseconds, log, beacon, ObjectiveOn);
        this.recordWaypoint = objective is null ? null : recordWaypoint;
        roam = new FreeRoamGate(field);
        this.fieldIdle = fieldIdle ?? (() => false);
    }

    private enum Press
    {
        None,
        List,
        Next,
        Previous,
        Place,
        Guide,
        CategoryNext,
        CategoryPrevious,
        Identify,
        Objective,
        Record,
    }

    /// <summary>Takes one read of <paramref name="pad"/>'s buttons, made or not (#225), acts on a press, moves the
    /// beacon on, and returns the buttons to hand on: without a chord's D-pad button while it is held in free roam.
    /// </summary>
    public int Pad(int pad, int buttons, bool made)
    {
        mission?.Poll();
        if (!made)
        {
            beacon.Tick();
            return buttons;
        }
        strikes?.Pad(buttons);
        var bindings = liveBindings();
        var listOn = isOn(FieldFeature.Nearby);
        var holding = KeyPress.HoldsChord(buttons, bindings.HoldButtons);
        var nextHeld = holding && listOn && next.Holds(buttons, bindings.NextButton);
        var previousHeld = holding && listOn && previous.Holds(buttons, bindings.PreviousButton);
        var placeHeld = holding && isOn(FieldFeature.WhereAmI) && where.Holds(buttons, bindings.PlaceButton);
        var guideHeld = holding && isOn(FieldFeature.Guidance) && guide.Holds(buttons, bindings.GuideButton);
        var categoryHolding = isOn(FieldFeature.NearbyCategories) &&
            KeyPress.HoldsChord(buttons, bindings.CategoryHoldButtons);
        var categoryHeld = categoryHolding && categoryNext.Holds(buttons, bindings.CategoryButton);
        var categoryPreviousHeld =
            categoryHolding && categoryPrevious.Holds(buttons, bindings.CategoryPreviousButton);
        var objectiveHeld = holding && ObjectiveOn() && toObjective.Holds(buttons, bindings.ObjectiveButton);
        var listHeld = holding && listOn && nearby.Holds(buttons, bindings.NearbyButton);
        var roaming = (nextHeld || previousHeld || placeHeld || guideHeld || categoryHeld || categoryPreviousHeld ||
            objectiveHeld || listHeld) && roam.Open();
        Press press;
        lock (gate)
        {
            var nextPressed = next.Update(pad, nextHeld && roaming);
            var previousPressed = previous.Update(pad, previousHeld && roaming);
            var placePressed = where.Update(pad, placeHeld && roaming);
            var guidePressed = guide.Update(pad, guideHeld && roaming);
            var categoryPressed = categoryNext.Update(pad, categoryHeld && roaming);
            var categoryPreviousPressed = categoryPrevious.Update(pad, categoryPreviousHeld && roaming);
            var objectivePressed = toObjective.Update(pad, objectiveHeld && roaming);
            var listPressed = nearby.Update(pad, listHeld && roaming);
            press = nextPressed ? Press.Next : previousPressed ? Press.Previous : placePressed ? Press.Place :
                guidePressed ? Press.Guide : categoryPressed ? Press.CategoryNext :
                categoryPreviousPressed ? Press.CategoryPrevious : objectivePressed ? Press.Objective :
                listPressed ? Press.List : Press.None;
        }
        Act(press);
        beacon.Tick();
        if (!roaming)
        {
            return buttons;
        }
        return buttons & ~((nextHeld ? bindings.NextButton : 0) | (previousHeld ? bindings.PreviousButton : 0) |
            (placeHeld ? bindings.PlaceButton : 0) | (guideHeld ? bindings.GuideButton : 0) |
            (categoryHeld ? bindings.CategoryButton : 0) | (objectiveHeld ? bindings.ObjectiveButton : 0) |
            (categoryPreviousHeld ? bindings.CategoryPreviousButton : 0) | (listHeld ? bindings.NearbyButton : 0));
    }

    /// <summary>Hands one press of a mouse <paramref name="button"/> to the strike callouts, for the player's attack
    /// (#1154).</summary>
    public void MouseDown(MouseButton button) => strikes?.Mouse(button);

    /// <summary>Takes one read of the keys held down, acts on a press, moves the beacon on, and returns the keys to hand
    /// on: without the field's keys while held in free roam.</summary>
    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        foreach (var check in eachKeyboardRead)
        {
            check();
        }
        if (ObjectiveOn())
        {
            objective!.Poll();
        }
        var bindings = liveBindings();
        var listOn = isOn(FieldFeature.Nearby);
        var categoriesOn = isOn(FieldFeature.NearbyCategories);
        var listHeld = listOn && nearby.Holds(keys, bindings.NearbyKey);
        var placeHeld = isOn(FieldFeature.WhereAmI) && where.Holds(keys, bindings.PlaceKey);
        var guideHeld = isOn(FieldFeature.Guidance) && guide.Holds(keys, bindings.GuideKey);
        var nextHeld = listOn && next.Holds(keys, bindings.NextKey);
        var previousHeld = listOn && previous.Holds(keys, bindings.PreviousKey);
        var categoryNextHeld = categoriesOn && categoryNext.Holds(keys, bindings.CategoryNextKey);
        var categoryPreviousHeld = categoriesOn && categoryPrevious.Holds(keys, bindings.CategoryPreviousKey);
        var identifyHeld = log is not null && identify.Holds(keys, bindings.IdentifyKey);
        var objectiveHeld = ObjectiveOn() && toObjective.Holds(keys, bindings.ObjectiveKey);
        var recordHeld = recordWaypoint is not null && record.Holds(keys, bindings.RecordKey);
        var anyHeld = listHeld || placeHeld || guideHeld || nextHeld || previousHeld || categoryNextHeld ||
            categoryPreviousHeld || identifyHeld || objectiveHeld || recordHeld;
        var roaming = anyHeld && roam.Open();
        // In the field's idle scene the held key is kept from the game even while the gate is shut (#1539): after a map
        // loads the input lock shuts it for a moment while the camera still reads the key
        // (docs/raw-sources/field-key-first-press-leak-2026-12-04.md).
        var withheld = roaming || (anyHeld && fieldIdle());
        Press press;
        lock (gate)
        {
            var listPressed = nearby.Update(KeyPress.KeyboardSource, listHeld && roaming);
            var placePressed = where.Update(KeyPress.KeyboardSource, placeHeld && roaming);
            var guidePressed = guide.Update(KeyPress.KeyboardSource, guideHeld && roaming);
            var nextPressed = next.Update(KeyPress.KeyboardSource, nextHeld && roaming);
            var previousPressed = previous.Update(KeyPress.KeyboardSource, previousHeld && roaming);
            var categoryNextPressed = categoryNext.Update(KeyPress.KeyboardSource, categoryNextHeld && roaming);
            var categoryPreviousPressed = categoryPrevious.Update(KeyPress.KeyboardSource, categoryPreviousHeld && roaming);
            var identifyPressed = identify.Update(KeyPress.KeyboardSource, identifyHeld && roaming);
            var objectivePressed = toObjective.Update(KeyPress.KeyboardSource, objectiveHeld && roaming);
            var recordPressed = record.Update(KeyPress.KeyboardSource, recordHeld && roaming);
            press = listPressed ? Press.List : placePressed ? Press.Place : guidePressed ? Press.Guide :
                nextPressed ? Press.Next : previousPressed ? Press.Previous :
                categoryNextPressed ? Press.CategoryNext : categoryPreviousPressed ? Press.CategoryPrevious :
                identifyPressed ? Press.Identify : objectivePressed ? Press.Objective :
                recordPressed ? Press.Record : Press.None;
        }
        Act(press);
        beacon.Tick();
        // Only a held key of a feature that is on: one turned off reaches the game.
        return withheld
            ? [.. keys.Where(key => key == 0 || !(
                (listHeld && key == bindings.NearbyKey) || (placeHeld && key == bindings.PlaceKey) ||
                (guideHeld && key == bindings.GuideKey) || (nextHeld && key == bindings.NextKey) ||
                (previousHeld && key == bindings.PreviousKey) ||
                (categoryNextHeld && key == bindings.CategoryNextKey) ||
                (categoryPreviousHeld && key == bindings.CategoryPreviousKey) ||
                (identifyHeld && key == bindings.IdentifyKey) || (objectiveHeld && key == bindings.ObjectiveKey) ||
                (recordHeld && key == bindings.RecordKey)))]
            : keys;
    }

    /// <summary>Whether the beacon is guiding.</summary>
    public bool Guiding => beacon.Active;

    /// <summary>Whether the beep has the field's sounds to itself: guiding, and not waiting for another map
    /// (<see cref="Beacon.Held"/>).</summary>
    public bool Beeping => beacon.Active && !beacon.Held;

    /// <summary>As <see cref="Beacon.Interruptions"/>, which stop auto-walk.</summary>
    public int Interruptions => beacon.Interruptions;

    /// <summary>Who gives or takes a quest in a view, for the nearby list's people (#2429,
    /// <see cref="NearbyListControl.QuestRoles"/>).</summary>
    public Func<FieldView, Func<FieldUnit, QuestRole>?>? QuestRoles
    {
        get => list.QuestRoles;
        set => list.QuestRoles = value;
    }

    /// <summary>The whole area's doors and exits, for the nearby list's places category (#2525,
    /// <see cref="NearbyListControl.Places"/>).</summary>
    public Func<AreaPlaces?>? Places
    {
        get => list.Places;
        set => list.Places = value;
    }

    /// <summary>The load question opened, or was declined (<see cref="Beacon.LoadAsked"/>).</summary>
    internal void LoadAsked(bool asked) => beacon.LoadAsked(asked);

    /// <summary>The player is leaving for the title screen (<see cref="Beacon.SaveLeft"/>).</summary>
    internal void SaveLeft() => beacon.SaveLeft();

    /// <summary>Plans the guidance route again around <paramref name="spot"/>: auto-walk's re-plan when it stands still
    /// (#1755).</summary>
    public void Replan(Vector3 spot) => beacon.Replan(spot);

    /// <summary>A message file compiled: an event scene's ends the beacon's guiding (<see cref="Beacon.SceneStarted"/>,
    /// #1581), as the trail marks it (PR #1587).</summary>
    public void Observe(MessageFileCompiled file)
    {
        ArgumentNullException.ThrowIfNull(file);
        if (EventStartHold.SceneOf(file.Path) is { } scene)
        {
            beacon.SceneStarted(scene);
        }
    }

    /// <summary>Where the beacon points, as <see cref="Beacon.Bearing"/>: what auto-walk steers by (#184).</summary>
    public double? GuideBearing => beacon.Bearing;

    /// <summary>The guidance route's corners still to walk (<see cref="Beacon.RouteAhead"/>): what auto-walk steers
    /// along (#2143).</summary>
    internal IReadOnlyList<Vector3> GuideRoute => beacon.RouteAhead;

    /// <summary>Auto-walk's start (#184): guidance toward the thing picked on the nearby list, what it already guides
    /// to, or the objective (<see cref="GuideControl.Walk"/>); with guidance off, says so. Right after
    /// <see cref="GuideTo"/> (the map cursor's walk on the same press) it walks there and says nothing more, the beep
    /// having said "Guiding to".</summary>
    public WalkStart WalkStart()
    {
        if (!isOn(FieldFeature.Guidance))
        {
            return new(false, AutoWalk.GuidanceOffText);
        }
        if (Interlocked.Exchange(ref handed, null) is { } given && clock() - handedAt <= HandOverMilliseconds &&
            Equals(beacon.Target, given))
        {
            return new(true, null);
        }
        return guiding.Walk(ObjectiveOn() ? objective!.Guide : null);
    }

    /// <summary>Starts the beacon toward <paramref name="target"/>, in place of any target before, as the guide key
    /// does: the map cursor's spot or a bookmark (#877). Does nothing, and returns false, with guidance off.</summary>
    public bool GuideTo(BeaconTarget target)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (!isOn(FieldFeature.Guidance))
        {
            return false;
        }
        beacon.Start(target, BeaconSource.Place(target, () => isOn(FieldFeature.Guidance)));
        handedAt = clock();
        Volatile.Write(ref handed, target);
        return true;
    }

    private bool ObjectiveOn() => objective is not null && isOn(FieldFeature.ObjectiveGuidance);

    /// <summary>Reads the game for <paramref name="press"/> and speaks the answer, outside the lock: the announcer may
    /// take its time. A read that throws says nothing, so it never reaches the game.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "A failed read must never reach the game; it says nothing.")]
    private void Act(Press press)
    {
        if (press == Press.None)
        {
            return;
        }
        if (press is Press.Guide or Press.Objective)
        {
            if ((press == Press.Guide ? guiding.Toggle() : objective!.Guide()) is { } said)
            {
                announcer.Announce(new Announcement(said, Interrupt: true));
            }
            return;
        }
        string text;
        string? dateLine = null;
        string? tiltLine = null;
        try
        {
            text = press switch
            {
                Press.Record => objective!.Record(recordWaypoint!),
                Press.Place => whereAmI.Line(out dateLine, out tiltLine),
                Press.CategoryNext => list.Cycle(1),
                Press.CategoryPrevious => list.Cycle(-1),
                Press.Identify => list.Identify(),
                Press.Next => list.Step(1),
                Press.Previous => list.Step(-1),
                _ => list.Whole(),
            };
        }
        catch (Exception)
        {
            return;
        }
        announcer.Announce(new Announcement(text, Interrupt: true));
        // The date and the tilt are their own queued lines, so the reader pauses between them and the mission line
        // (#856, #192).
        if (dateLine is not null)
        {
            announcer.Announce(new Announcement(dateLine, Interrupt: false));
        }
        if (tiltLine is not null)
        {
            announcer.Announce(new Announcement(tiltLine, Interrupt: false));
        }
    }
}
