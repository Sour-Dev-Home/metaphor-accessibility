using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Metaphor.Core;
using Metaphor.Core.Cues;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>The sight-zone warning (#693): a soft held sound from an awake field enemy that hasn't noticed the player,
/// while the player is within <see cref="Margin"/> of the edge of its sight or inside it, louder nearer the edge, so a
/// blind player can sneak up for a first strike or keep clear. Its sight is <see cref="FieldUnit.Sight"/>, the zone the
/// game's own sector test reads: a radius across the ground and a half-angle either side of the enemy's facing, settled
/// from the code and the 2026-11-30 and 2026-12-01 session logs on game build 548ddc95… (Steam build 18330018)
/// (docs/findings/field-enemy-sight-sector-angle-static.md). That the player is seen the moment they cross it is
/// [NEEDS VERIFICATION]. It stays quiet for an enemy past <see cref="Height"/> above or below, and for one with a wall
/// between it and the player, as the wall tones find walls (<see cref="NavEdges"/>, the navmesh's
/// <see cref="Core.Navigation.WalkGraph.DistanceToWall"/>) (by ear 2026-12-04: it sounded through walls and floors).
/// Whether the game's own sight is stopped by every edge of the mesh, such as a railing or a drop it can see across, is
/// [NEEDS VERIFICATION].
/// <para>It goes quiet once any read enemy has noticed (its state or the one it is asked to change to is in
/// <see cref="NoticedStates"/>), so <see cref="EnemyAwareness"/>'s cue, or on an attack the game's own sound, takes
/// over; a chase's later states 3 and 4 aren't among them, so it may sound again once the chase leaves the attack
/// (docs/findings/field-enemy-chase-states.md). Like that cue it needs the AI state, which only Debug builds read, so
/// it is heard only in by-ear sessions until the states are settled. Nothing plays behind an enemy: past
/// <see cref="AngleMargin"/> outside its half-angle, however close, since that is where a first strike comes from.</para>
/// <para>The sound is the one <c>field.sightZoneSound</c> chooses (<see cref="SightZoneSounds"/>), from
/// <c>tools/Metaphor.NavSounds</c> (ADR 0030), looped, at
/// <see cref="EdgeVolume"/> within the sonar's volume, about the sonar's people sound at its loudest; or a tone at
/// <see cref="Hertz"/> with the sound files off. The idea is Arcana's "Shadow sight" (Persona 3 Reload access mod,
/// github.com/ChipsAhoiMcCoy/arcana, Zlib, <c>main</c> at <c>ed3b005f</c>, <c>src/sight.cpp</c>), a sizzle from the
/// nearest point of an enemy's sight, as docs/raw-sources/arcana-combat-navigation-2026-11-22.md describes it; idea
/// only, no code copied (CREDITS.md).
/// </para>
/// <para>The field's input chain calls <see cref="Keys"/> on every keyboard read; it reads the field only in free roam,
/// at most once per <see cref="CheckIntervalMilliseconds"/>.</para></summary>
[Metaphor.Core.Settings.FeatureSetting<FieldFeature>(FieldFeature.SightZones)]
public sealed class SightZoneWarning : IInputControls
{
    /// <summary>The least time between two reads of the field: ten a second, as the strike-in-reach cue.</summary>
    public const long CheckIntervalMilliseconds = 100;

    /// <summary>How far outside an enemy's sight the sound starts, in the field's units: over twice a strike's reach
    /// (<see cref="StrikeReach.ReachDistance"/>, 400), so the player hears it well before it matters; it was 500 until by ear
    /// 2026-12-01d.</summary>
    public const double Margin = 1000;

    /// <summary>How far past an enemy's half-angle, in radians (about 29°), it still warns; behind that it is silent.
    /// </summary>
    public const double AngleMargin = 0.5;

    /// <summary>How far above or below an enemy it warns by default: <see cref="Nearby.HeightThreshold"/>. The game picks
    /// a zone by the height difference (docs/findings/field-enemy-sight-zones-static.md), so zone 1 alone past this is
    /// [NEEDS VERIFICATION].</summary>
    public const double HeightReach = Nearby.HeightThreshold;

    /// <summary>The settings file's <c>limits.field.sightZoneHeight</c>: how far above or below the player, in game
    /// units, an enemy's sight still sounds; past it the enemy counts as on another floor (by ear 2026-12-04).</summary>
    public static SliderLimit Height { get; } = new("field", "sightZoneHeight", (int)HeightReach, 50, 1000, 50)
    {
        Spoken = "Sight zone height",
        Description = "How far above or below you an enemy can be and its sight zone (`sightZones`) still sound, in " +
            "game units; past it the enemy is taken to be on another floor.",
        Order = 150,
    };

    /// <summary>How far short of the enemy the navmesh's wall can stop and still not count as between them: the enemy
    /// may stand in the strip along a wall the mesh leaves out. The mod's choice [NEEDS VERIFICATION: by ear].
    /// </summary>
    public const double WallSlack = 100;

    /// <summary>The volume on the edge and inside: the sonar's loudest by default
    /// (<see cref="SonarLimits.LoudestSlider"/>, 70).</summary>
    public const int EdgeVolume = 70;

    /// <summary>The volume at <see cref="Margin"/>: the sonar's at its edge (<see cref="Sonar.FarVolume"/>).</summary>
    public const int FarVolume = Sonar.FarVolume;

    /// <summary>The fallback tone with no sound file: E4, broadband.</summary>
    public const double Hertz = 330;

    /// <summary>The states that mean the enemy has noticed: <see cref="EnemyAwareness.NoticedStates"/>, the attack
    /// (5, 6), the discovery (30) and the perception test's choice (31) (docs/findings/field-enemy-chase-states.md).
    /// </summary>
    public static IReadOnlySet<int> NoticedStates => EnemyAwareness.NoticedStates;

    /// <summary>The first of <see cref="NoticedStates"/>, for tests.</summary>
    public const int NoticedState = EnemyAwareness.NoticedState;

    private readonly Lock gate = new();
    private readonly IFieldReads field;
    private readonly ICuePlayer cues;
    private readonly Func<long> milliseconds;
    private readonly Func<bool> on;
    private readonly Func<bool> headShadow;
    private readonly Func<bool> hrtf;
    private readonly NavSamples samples;
    private readonly Func<SightZoneSound> sound;
    private readonly Func<int, NavEdges?> walls;
    private readonly Func<int> height;

    /// <summary>Where the warning's sound comes from; <see cref="NavSamples.None"/> when no sound files were given.</summary>
    public NavSamples Samples => samples;
    private readonly FreeRoamGate roam;
    private long checkedAt;
    private bool checkedOnce;
    private bool holding;

    /// <summary>A sight-zone warning that reads <paramref name="field"/>, holds its sound on <paramref name="cues"/>,
    /// keeps time by <paramref name="milliseconds"/> and acts only while <paramref name="on"/> says so. Its far ear is
    /// shaded while <paramref name="headShadow"/> says so (#1035), off when null; with a sound in
    /// <paramref name="samples"/> it plays that instead of its tone: the one <paramref name="sound"/> names on each read
    /// (<c>field.sightZoneSound</c>), the pulse when null. While <paramref name="hrtf"/> says so (#834,
    /// <see cref="FieldFeature.Hrtf"/>) it takes the HRTF from the enemy's bearing instead of the pan.
    /// <paramref name="walls"/> gives a map's walls once loaded (the wall tones' <see cref="MapEdges"/>), null before;
    /// with none nothing is blocked. <paramref name="height"/>, read on each check, is <see cref="Height"/>;
    /// <see cref="HeightReach"/> when null.</summary>
    public SightZoneWarning(
        IFieldReads field, ICuePlayer cues, Func<long> milliseconds, Func<bool> on, Func<bool>? headShadow = null,
        NavSamples? samples = null, Func<SightZoneSound>? sound = null, Func<bool>? hrtf = null,
        Func<int, NavEdges?>? walls = null, Func<int>? height = null)
    {
        this.hrtf = hrtf ?? (() => false);
        this.sound = sound ?? (() => SightZoneSound.Pulse);
        this.walls = walls ?? (_ => null);
        this.height = height ?? (() => (int)HeightReach);
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(cues);
        ArgumentNullException.ThrowIfNull(milliseconds);
        ArgumentNullException.ThrowIfNull(on);
        this.field = field;
        this.cues = cues;
        this.milliseconds = milliseconds;
        this.on = on;
        this.headShadow = headShadow ?? (() => false);
        this.samples = samples ?? NavSamples.None;
        roam = new FreeRoamGate(field);
    }

    /// <summary>Hands the pad's buttons on untouched.</summary>
    public int Pad(int pad, int buttons, bool made) => buttons;

    /// <summary>Checks the enemies, then hands the keys on untouched.</summary>
    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        Check();
        return keys;
    }

    /// <summary>Reads the field when a check is due, and holds the sizzle from the enemy whose sight's edge is nearest,
    /// or silences it when none is near, one has noticed, the feature is off or the player isn't roaming freely. A read
    /// that throws silences it, so it never reaches the game.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "A failed read must never reach the game; it goes quiet.")]
    public void Check()
    {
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
                if (!on() || !roam.Open() || field.Read() is not { } view ||
                    Nearest(view, height(), view.MapId is { } map ? walls(map) : null) is not { } near)
                {
                    Quiet();
                    return;
                }
                var bearing = CameraFrame.Bearing(view.Pose, near.Unit.X, near.Unit.Z);
                holding = true;
                cues.Hold(ToneChannel.SightZone, new HeldTone(
                    Hertz, CameraFrame.Pan(bearing), Volume(near.Edge), samples.SightZone(sound()), Loops: true,
                    Broadband: true, HeadShadow: headShadow(), Hrtf: hrtf(), Bearing: bearing));
            }
            catch (Exception)
            {
                Quiet();
            }
        }
    }

    /// <summary>The volume <paramref name="edge"/> units outside a sight gives: <see cref="EdgeVolume"/> on it or
    /// inside, down to <see cref="FarVolume"/> at <see cref="Margin"/>.</summary>
    public static int Volume(double edge) =>
        (int)Math.Round(EdgeVolume - ((EdgeVolume - FarVolume) * Math.Clamp(edge / Margin, 0, 1)));

    /// <summary>How far across the ground (<paramref name="x"/>, <paramref name="z"/>) is outside
    /// <paramref name="sight"/>: 0 inside, else the distance to the nearest point of its sector. A sight with no
    /// facing is never near.</summary>
    public static double EdgeDistance(EnemySight sight, double x, double z)
    {
        var dx = x - sight.X;
        var dz = z - sight.Z;
        var distance = Math.Sqrt((dx * dx) + (dz * dz));
        if (OffFacing(sight, dx, dz, distance) is not { } off)
        {
            return double.PositiveInfinity;
        }
        var half = HalfAngle(sight);
        if (off <= half)
        {
            return Math.Max(0, distance - sight.Radius);
        }
        // Nearest the edge ray on the player's side: its start, a point along it, or its end.
        var past = off - half;
        var along = distance * Math.Cos(past);
        return along <= 0 ? distance
            : along >= sight.Radius
                ? Math.Sqrt((distance * distance) + (sight.Radius * sight.Radius) - (2 * sight.Radius * along))
                : distance * Math.Sin(past);
    }

    /// <summary>The half-angle the game's test really gives <paramref name="sight"/>, 0 to π: it compares cosines, so
    /// an angle between π and 2π sees as 2π less it does, and 2π or more skips the test and sees all round.</summary>
    public static double HalfAngle(EnemySight sight) => sight.HalfAngle switch
    {
        >= 2 * MathF.PI => Math.PI,
        > MathF.PI => Math.Min(Math.PI, (2 * Math.PI) - sight.HalfAngle),
        < 0 => 0,
        var angle => Math.Min(Math.PI, angle),
    };

    // The angle, 0 to π, between the sight's facing and the way to the point; 0 at its origin, null with no facing.
    private static double? OffFacing(EnemySight sight, double dx, double dz, double distance)
    {
        var length = Math.Sqrt((sight.ForwardX * (double)sight.ForwardX) + (sight.ForwardZ * (double)sight.ForwardZ));
        if (length < 1e-6)
        {
            return null;
        }
        return distance < 1e-6 ? 0
            : Math.Acos(Math.Clamp(((dx * sight.ForwardX) + (dz * sight.ForwardZ)) / (distance * length), -1, 1));
    }

    /// <summary>Whether <paramref name="walls"/> put a wall between the player in <paramref name="view"/> and
    /// <paramref name="sight"/>'s origin: the wall tones' probe from the player toward it stops more than
    /// <see cref="WallSlack"/> short. False with no walls known, or when the probe finds no start on the mesh.</summary>
    public static bool Walled(NavEdges? walls, FieldView view, EnemySight sight)
    {
        ArgumentNullException.ThrowIfNull(view);
        if (walls is null)
        {
            return false;
        }
        var dx = sight.X - view.X;
        var dz = sight.Z - view.Z;
        var distance = MathF.Sqrt((dx * dx) + (dz * dz));
        return distance > WallSlack &&
            walls.Distance(new Vector3(view.X, view.Y, view.Z), new Vector2(dx, dz), distance) is { } wall &&
            wall + WallSlack < distance;
    }

    // The awake, unaware enemy whose sight's edge is nearest the player, within the margins, on the player's floor and
    // with no wall between; none once any has noticed.
    private static (FieldUnit Unit, double Edge)? Nearest(FieldView view, int height, NavEdges? walls)
    {
        (FieldUnit Unit, double Edge)? nearest = null;
        foreach (var unit in view.Units)
        {
            if (unit.Kind != FieldKind.Enemy)
            {
                continue;
            }
            if (Noticed(unit))
            {
                return null;
            }
            if (unit is not { Sight: { } sight, AiState: not null, Stunned: false } || unit.Hp is <= 0 ||
                Math.Abs(unit.Y - view.Y) >= height)
            {
                continue;
            }
            var dx = view.X - sight.X;
            var dz = view.Z - sight.Z;
            var off = OffFacing(sight, dx, dz, Math.Sqrt((dx * dx) + (dz * dz)));
            if (off is null || (HalfAngle(sight) < Math.PI && off > HalfAngle(sight) + AngleMargin))
            {
                continue;
            }
            var edge = EdgeDistance(sight, view.X, view.Z);
            if (edge <= Margin && (nearest is null || edge < nearest.Value.Edge) && !Walled(walls, view, sight))
            {
                nearest = (unit, edge);
            }
        }
        return nearest;
    }

    private static bool Noticed(FieldUnit unit) =>
        (unit.AiState is { } state && NoticedStates.Contains(state)) ||
        (unit.AiRequested is { } requested && NoticedStates.Contains(requested));

    // Silences the sizzle if it plays. Called under the gate.
    private void Quiet()
    {
        if (holding)
        {
            holding = false;
            cues.Silence(ToneChannel.SightZone);
        }
    }
}
