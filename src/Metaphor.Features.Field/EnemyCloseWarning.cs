using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Metaphor.Core.Announcements;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>The enemy-close warning (#2144): "Enemy close, left" when an awake, live field enemy comes within
/// <see cref="RangeSlider"/> of the player across the ground, or its sight (<see cref="FieldUnit.Sight"/>) is within
/// <see cref="SightLead"/> of reaching them with no wall between (<see cref="SightZoneWarning.EdgeDistance"/>,
/// <see cref="SightZoneWarning.Walled"/>), so a blind player can stop before a stealth section's enemy sees them. Said
/// once per approach, from the nearest such enemy's side; again only after every one has gone past the range and the
/// lead by <see cref="LeaveSlack"/> more, when it says "Clear". While it lasts <see cref="Close"/> holds, which pauses
/// auto-walk (<see cref="AutoWalk"/>'s hold): it says "Auto-walk paused, enemy close, left" instead while auto-walk
/// walks, or when auto-walk starts during it, and "Clear, auto-walk on" as it walks on. The walk chord still stops it.
/// A new map, a failed read, the setting off, the end of free roam or leaving the stealth section let go silently.
/// <para>It speaks only inside a stealth section (<see cref="StealthSections"/>): the game marks one by registering a
/// script to run when a field enemy discovers the player, bounded by story flags: the mine's sneak-past on map 145
/// (<c>f_0151_007</c>), between two trigger volumes, and dungeon 7's three on maps 212, 215 and 217 (<c>f_0156</c>),
/// from a talk or the map's entry scene until the last enemy is stunned (#2384,
/// docs/findings/stealth-section-discover-script-static.md). The 2026-12-17 by-ear session placed it on map 144;
/// which map the player was on is [NEEDS VERIFICATION by ear]. An enemy counts as awake when not stunned
/// (<see cref="FieldUnit.Stunned"/>); whether a stealth section's enemies have another idle state that can't see is
/// [NEEDS VERIFICATION].</para>
/// <para>The field's input chain calls <see cref="Keys"/> on every keyboard read; it reads the field only in free roam,
/// at most once per <see cref="CheckIntervalMilliseconds"/>, as the Squad Battle cue does.</para></summary>
[FeatureSetting<FieldFeature>(FieldFeature.EnemyClose)]
public sealed class EnemyCloseWarning : IInputControls
{
    /// <summary>The least time between two reads of the field: ten a second, as the other enemy cues.</summary>
    public const long CheckIntervalMilliseconds = 100;

    /// <summary>How much farther than the range, or the sight lead, every enemy goes before it is clear, so one at the
    /// edge isn't said again and again.</summary>
    public const double LeaveSlack = 200;

    /// <summary>How near the edge of an enemy's sight the player counts as about to be seen: 3 steps
    /// (<see cref="Nearby.UnitsPerStep"/>), the mod's choice, [NEEDS VERIFICATION by ear].</summary>
    public const double SightLead = 300;

    /// <summary>How far above or below an enemy still counts, as the Squad Battle cue: past it the enemy is taken to be
    /// on another floor.</summary>
    public const double HeightReach = Nearby.HeightThreshold;

    /// <summary>The settings file's <c>limits.field.enemyCloseRange</c>, in game units: how near, across the ground, an
    /// enemy is close. 800 (8 steps) by default, twice the Squad Battle reach, so there's time to stop; the mod's
    /// choice, [NEEDS VERIFICATION by ear].</summary>
    public static SliderLimit RangeSlider { get; } = new("field", "enemyCloseRange", 800, 200, 2000, 100)
    {
        Spoken = "Enemy close range",
        Description = "How near, in game units (100 is a step), a field enemy must be for the enemy close warning " +
            "(`enemyClose`).",
        Order = 104,
    };

    private readonly Lock gate = new();
    private readonly IFieldReads field;
    private readonly IAnnouncer announcer;
    private readonly Func<long> milliseconds;
    private readonly Func<bool> on;
    private readonly Func<bool> walking;
    private readonly Func<int, bool> section;
    private readonly Func<double> range;
    private readonly Func<int, NavEdges?> walls;
    private readonly Action<string>? note;
    private readonly FreeRoamGate roam;
    private long checkedAt;
    private bool checkedOnce;
    private volatile bool close;
    private bool pausedSaid;
    private int? map;

    /// <summary>A warning that reads <paramref name="field"/>, speaks through <paramref name="announcer"/>, keeps time
    /// by <paramref name="milliseconds"/> and acts only while <paramref name="on"/> says so, within
    /// <paramref name="range"/> game units (<see cref="RangeSlider"/>'s default when null). <paramref name="walking"/>
    /// says whether auto-walk walks, for its lines; <paramref name="section"/> whether a map's stealth section is under
    /// way (<see cref="StealthSections.Live"/>); <paramref name="walls"/> gives a map's walls once loaded, null
    /// before; <paramref name="note"/> takes a report-log line for each warning.</summary>
    public EnemyCloseWarning(
        IFieldReads field, IAnnouncer announcer, Func<long> milliseconds, Func<bool> on, Func<bool> walking,
        Func<int, bool> section, Func<double>? range = null, Func<int, NavEdges?>? walls = null, Action<string>? note = null)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(milliseconds);
        ArgumentNullException.ThrowIfNull(on);
        ArgumentNullException.ThrowIfNull(walking);
        ArgumentNullException.ThrowIfNull(section);
        this.field = field;
        this.announcer = announcer;
        this.milliseconds = milliseconds;
        this.on = on;
        this.walking = walking;
        this.section = section;
        this.range = range ?? (() => RangeSlider.Default);
        this.walls = walls ?? (_ => null);
        this.note = note;
        roam = new FreeRoamGate(field);
    }

    /// <summary>Whether the side is said as a clock hour (#2450, <see cref="FieldFeature.ClockHours"/>), read on each
    /// warning; words when not set.</summary>
    public Func<bool> ClockHours { get; init; } = () => false;

    /// <summary>Whether an enemy is close right now, so auto-walk stands still. Read without the gate, so auto-walk
    /// never waits on it.</summary>
    public bool Close => close;

    /// <summary>Hands the pad's buttons on untouched.</summary>
    public int Pad(int pad, int buttons, bool made) => buttons;

    /// <summary>Checks the enemies, then hands the keys on untouched.</summary>
    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        Check();
        return keys;
    }

    /// <summary>Reads the field when a check is due, the feature is on and the player roams freely, and says what has
    /// changed. Off, out of free roam or outside a stealth section nothing is close, silently. A read that throws does nothing, so it never
    /// reaches the game.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "A failed read must never reach the game; it does nothing.")]
    public void Check()
    {
        // Asked outside the gate: auto-walk holds its own lock while it asks Close.
        var walks = walking();
        string? say = null;
        string? logged = null;
        lock (gate)
        {
            var now = milliseconds();
            if (checkedOnce && now - checkedAt < CheckIntervalMilliseconds)
            {
                return;
            }
            checkedOnce = true;
            checkedAt = now;
            try
            {
                if (!on() || !roam.Open() || field.Read() is not { } view)
                {
                    close = false;
                    pausedSaid = false;
                    return;
                }
                if (view.MapId != map)
                {
                    // A new map starts afresh, silently: no "Clear" for enemies left on the last one.
                    map = view.MapId;
                    close = false;
                    pausedSaid = false;
                }
                if (view.MapId is not { } here || !section(here))
                {
                    close = false;
                    pausedSaid = false;
                    return;
                }
                var was = close;
                var edges = walls(here);
                var nearest = Nearest(view, range() + (was ? LeaveSlack : 0), SightLead + (was ? LeaveSlack : 0), edges);
                close = nearest is not null;
                if (nearest is { } enemy && (!was || (walks && !pausedSaid)))
                {
                    var side = Directions.Word(
                        CameraFrame.Bearing(view.Pose, enemy.Unit.X, enemy.Unit.Z), ClockHours());
                    say = (walks ? "Auto-walk paused, enemy close, " : "Enemy close, ") + side;
                    pausedSaid = walks;
                    logged = string.Create(CultureInfo.InvariantCulture,
                        $"enemy close: {side} distance={enemy.Distance:0} sightEdge={enemy.Edge:0} walking={walks}");
                }
                else if (was && nearest is null)
                {
                    say = pausedSaid && walks ? "Clear, auto-walk on" : "Clear";
                    pausedSaid = false;
                }
                else if (!walks)
                {
                    pausedSaid = false;
                }
            }
            catch (Exception)
            {
                // A read that keeps failing must not hold auto-walk for good.
                close = false;
                pausedSaid = false;
                return;
            }
        }
        if (logged is not null)
        {
            note?.Invoke(logged);
        }
        if (say is not null)
        {
            announcer.Announce(new Announcement(say, Interrupt: true));
        }
    }

    // The nearest awake, live enemy on the player's floor within the range across the ground, or within the lead of
    // its sight with no wall between; null when none is.
    private static (FieldUnit Unit, double Distance, double Edge)? Nearest(
        FieldView view, double within, double lead, NavEdges? walls)
    {
        (FieldUnit Unit, double Distance, double Edge)? nearest = null;
        foreach (var unit in view.Units)
        {
            if (unit.Kind != FieldKind.Enemy || unit.Hp is <= 0 || unit.Stunned || Math.Abs(unit.Y - view.Y) >= HeightReach)
            {
                continue;
            }
            var dx = unit.X - view.X;
            var dz = unit.Z - view.Z;
            var distance = Math.Sqrt((dx * dx) + (dz * dz));
            var edge = unit.Sight is { } sight ? SightZoneWarning.EdgeDistance(sight, view.X, view.Z) : double.PositiveInfinity;
            var seen = edge <= lead && unit.Sight is { } zone && !SightZoneWarning.Walled(walls, view, zone);
            if ((distance <= within || seen) && (nearest is not { } best || distance < best.Distance))
            {
                nearest = (unit, distance, edge);
            }
        }
        return nearest;
    }
}
