using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Numerics;
using Metaphor.Core;
using Metaphor.Core.Cues;
using Metaphor.Core.Input;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>The enemy pulse (#693, #1704): every field enemy within <see cref="Range"/> pulses from where it stands, up to
/// <see cref="Slots"/> at once, so a blind player knows where enemies are even when not looking for them (the
/// maintainer's decision of 2026-12-05, replacing the warning that sounded only near an unaware enemy's sight). An enemy
/// that can't see the player pulses quietly and slowly, every <see cref="QuietEveryMilliseconds"/>, at up to
/// <see cref="QuietVolume"/> (nearer is louder, down to <see cref="FarVolume"/> at the range); one that can pulses at
/// <see cref="SeenVolume"/> every <see cref="SeenEveryMilliseconds"/>, almost twice as fast (#2487).
/// <para>An enemy that isn't stunned sees the player when it has noticed them (its state or the one it is asked to change to is in
/// <see cref="NoticedStates"/>, docs/findings/field-enemy-chase-states.md), or when the player stands inside its sight
/// with no wall between (<see cref="Walled"/>, the navmesh's <see cref="Core.Navigation.WalkGraph.DistanceToWall"/>).
/// Its sight is <see cref="FieldUnit.Sight"/>, the zone the game's own sector test reads: a radius
/// across the ground and a half-angle either side of the enemy's facing, settled from the code and the 2026-11-30 and
/// 2026-12-01 session logs on game build 548ddc95… (Steam build 18330018)
/// (docs/findings/field-enemy-sight-sector-angle-static.md). That the player is seen the moment they cross it is
/// [NEEDS VERIFICATION], as is whether every edge of the mesh, such as a railing, stops the game's own sight. An enemy
/// past <see cref="Height"/> above or below, or defeated, doesn't pulse.</para>
/// <para>It is the one sound an enemy makes (#2458): the sonar's enemy hiss went, and the pulse took its reach.</para>
/// <para>The nearest enemies take the slots, those that see the player first. Each keeps its slot while it stays chosen
/// (as the sonar's voices do), so its rhythm never restarts under the player. The pulse is the first
/// <see cref="PulseMilliseconds"/> of the sound <c>field.sightZoneSound</c> chooses (<see cref="SightZoneSounds"/>, from
/// <c>tools/Metaphor.NavSounds</c>, ADR 0030), shaped by <see cref="SonarBurst"/> into a loop as long as the enemy's
/// rate; or a tone at <see cref="Hertz"/> with the sound files off. The idea is Arcana's "Shadow sight" (Persona 3
/// Reload access mod, github.com/ChipsAhoiMcCoy/arcana, Zlib, <c>main</c> at <c>ed3b005f</c>, <c>src/sight.cpp</c>), a
/// sound from an enemy's sight, as docs/raw-sources/arcana-combat-navigation-2026-11-22.md describes it; idea only, no
/// code copied (CREDITS.md).</para>
/// <para>The field's input chain calls <see cref="Keys"/> on every keyboard read; it reads the field only in free roam,
/// at most once per <see cref="CheckIntervalMilliseconds"/>.</para></summary>
[Metaphor.Core.Settings.FeatureSetting<SoundFeature>(SoundFeature.SightZones)]
public sealed class SightZoneWarning : IInputControls
{
    /// <summary>The least time between two reads of the field: ten a second, as the strike-in-reach cue.</summary>
    public const long CheckIntervalMilliseconds = 100;

    /// <summary>How near, across the ground in the field's units, an enemy pulses: 30 steps
    /// (<see cref="Nearby.UnitsPerStep"/>), a fixed value, not tied to the sonar's range or the strikes' reach
    /// (<see cref="StrikeReach.ReachDistance"/>). It was 20 (the maintainer's accepted proposal of 2026-12-08), with the
    /// sonar's enemy hiss on to 30; #2458 made the pulse the one enemy sound, so it takes the hiss's reach and the 20 to
    /// 30 steps players heard are kept. The mod's choice, [NEEDS VERIFICATION by ear] and the value to tune.</summary>
    public const double Range = 3000;

    /// <summary>How many enemies pulse at once: the sonar's three voices (<see cref="Sonar"/>'s slots). Kept at three
    /// when the range grew (#2458): before it, up to three pulses and two hisses could sound at once, so a crowded
    /// dungeon now has fewer enemy sounds, not more.</summary>
    public const int Slots = 3;

    /// <summary>How long one pulse lasts: the part of the sound <c>field.sightZoneSound</c> chooses that is played, which
    /// every sound in <c>tools/Metaphor.NavSounds</c> fits.</summary>
    public const int PulseMilliseconds = 400;

    /// <summary>How often an enemy that can't see the player pulses: a third of the old warning's rate.</summary>
    public const int QuietEveryMilliseconds = 1200;

    /// <summary>How often an enemy that sees the player pulses: 700 ms, a 300 ms gap after the pulse (#2487; it was
    /// <see cref="PulseMilliseconds"/>, back to back, the old warning's 2.5 a second, which was too fast by ear
    /// 2026-12-21). Its own value, not tied to <see cref="PulseMilliseconds"/>.</summary>
    public const int SeenEveryMilliseconds = 700;

    // #1762 raised the first mix 2 dB and #1795 another 4 (to 99, 49, 25); #2458 took 2 dB off again (the maintainer's
    // by-ear decision of 2026-12-21). Gain is the volume's square (CueWave.Peak), so 2 dB down is x10^(-2/40) = 0.891
    // in volume: 88 and 44, rounded to the nearest (-2.05 and -1.87 dB). The fall-off keeps its old slope (24 volume
    // over 20 steps) out to the wider range, so the far end is 49 - 36 = 13 at 30 steps, 2 dB down to 12, and every
    // distance the old pulse reached sounds 1.3 to 2.1 dB quieter than it did (rounding to whole volumes).

    /// <summary>The volume of an enemy that can't see the player, at its nearest: half <see cref="SeenVolume"/>, 2 dB
    /// down on the 49 it was (#2458).</summary>
    public const int QuietVolume = FieldToneVolumes.EnemyPulseNearest;

    /// <summary>The volume of an enemy that sees the player, wherever it is: 2 dB down (#2458) on the 99 it was.
    /// </summary>
    public const int SeenVolume = 88;

    /// <summary>The volume of an enemy that can't see the player at <see cref="Range"/>: the old fall-off continued to
    /// 30 steps, 2 dB down (#2458).</summary>
    public const int FarVolume = 12;

    /// <summary>How far above or below an enemy pulses by default: <see cref="Nearby.HeightThreshold"/>. The game picks
    /// a zone by the height difference (docs/findings/field-enemy-sight-zones-static.md), so zone 1 alone past this is
    /// [NEEDS VERIFICATION].</summary>
    public const double HeightReach = Nearby.HeightThreshold;

    /// <summary>The settings file's <c>limits.field.sightZoneHeight</c>: how far above or below the player, in game
    /// units, an enemy still pulses; past it the enemy counts as on another floor (by ear 2026-12-04).</summary>
    public static SliderLimit Height { get; } = new("field", "sightZoneHeight", (int)HeightReach, 50, 1000, 50)
    {
        Spoken = "Sight zone height",
        Description = "How far above or below you an enemy can be and still pulse (`sightZones`), in game units; past " +
            "it the enemy is taken to be on another floor.",
        Order = 150,
    };

    /// <summary>How far short of the enemy the navmesh's wall can stop and still not count as between them: the enemy
    /// may stand in the strip along a wall the mesh leaves out. The mod's choice [NEEDS VERIFICATION: by ear].
    /// </summary>
    public const double WallSlack = 100;

    /// <summary>The fallback tone with no sound file: E4, broadband.</summary>
    public const double Hertz = 330;

    /// <summary>The states that mean the enemy has noticed: <see cref="EnemyAwareness.NoticedStates"/>, the attack
    /// (5, 6), the discovery (30) and the perception test's choice (31) (docs/findings/field-enemy-chase-states.md).
    /// </summary>
    public static IReadOnlySet<int> NoticedStates => EnemyAwareness.NoticedStates;

    /// <summary>The first of <see cref="NoticedStates"/>, for tests.</summary>
    public const int NoticedState = EnemyAwareness.NoticedState;

    private static readonly ToneChannel[] Channels =
        [ToneChannel.SightZone, ToneChannel.SightZoneSecond, ToneChannel.SightZoneThird];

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
    private readonly FreeRoamGate roam;
    private readonly Slot[] slots = [new(), new(), new()];
    private long checkedAt;
    private bool checkedOnce;

    /// <summary>Where the pulse's sound comes from; <see cref="NavSamples.None"/> when no sound files were given.</summary>
    public NavSamples Samples => samples;

    /// <summary>An enemy pulse that reads <paramref name="field"/>, holds its sounds on <paramref name="cues"/>,
    /// keeps time by <paramref name="milliseconds"/> and acts only while <paramref name="on"/> says so. Its far ear is
    /// shaded while <paramref name="headShadow"/> says so (#1035), off when null; with a sound in
    /// <paramref name="samples"/> it pulses that instead of its tone: the one <paramref name="sound"/> names on each read
    /// (<c>field.sightZoneSound</c>), the pulse when null. While <paramref name="hrtf"/> says so (#834,
    /// <see cref="SoundFeature.Hrtf"/>) it takes the HRTF from the enemy's bearing instead of the pan.
    /// <paramref name="walls"/> gives a map's walls once loaded (the wall tones' <see cref="MapEdges"/>), null before;
    /// with none nothing is walled. <paramref name="height"/>, read on each check, is <see cref="Height"/>;
    /// <see cref="HeightReach"/> when null.</summary>
    public SightZoneWarning(
        IFieldReads field, ICuePlayer cues, Func<long> milliseconds, Func<bool> on, Func<bool>? headShadow = null,
        NavSamples? samples = null, Func<SightZoneSound>? sound = null, Func<bool>? hrtf = null,
        Func<int, NavEdges?>? walls = null, Func<int>? height = null)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(cues);
        ArgumentNullException.ThrowIfNull(milliseconds);
        ArgumentNullException.ThrowIfNull(on);
        this.field = field;
        this.cues = cues;
        this.milliseconds = milliseconds;
        this.on = on;
        this.headShadow = headShadow ?? (() => false);
        this.hrtf = hrtf ?? (() => false);
        this.samples = samples ?? NavSamples.None;
        this.sound = sound ?? (() => SightZoneSound.Marimba);
        this.walls = walls ?? (_ => null);
        this.height = height ?? (() => (int)HeightReach);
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

    /// <summary>Reads the field when a check is due and pulses the chosen enemies, silencing every slot when none is
    /// near, the feature is off or the player isn't roaming freely. A read that throws silences them, so it never
    /// reaches the game.</summary>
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
                if (!on() || !roam.Open() || field.Read() is not { } view)
                {
                    Quiet();
                    return;
                }
                Voice(view, Chosen(view, height(), view.MapId is { } map ? walls(map) : null), now);
            }
            catch (Exception)
            {
                Quiet();
            }
        }
    }

    /// <summary>The volume of an enemy <paramref name="distance"/> away across the ground: <see cref="SeenVolume"/>
    /// when it <paramref name="sees"/> the player, else <see cref="QuietVolume"/> beside them down to
    /// <see cref="FarVolume"/> at <see cref="Range"/>.</summary>
    public static int Volume(double distance, bool sees) => sees
        ? SeenVolume
        : (int)Math.Round(QuietVolume - ((QuietVolume - FarVolume) * Math.Clamp(distance / Range, 0, 1)));

    /// <summary>How often an enemy pulses, in milliseconds: <see cref="SeenEveryMilliseconds"/> when it
    /// <paramref name="sees"/> the player, else <see cref="QuietEveryMilliseconds"/>.</summary>
    public static int Every(bool sees) => sees ? SeenEveryMilliseconds : QuietEveryMilliseconds;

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

    /// <summary>Whether <paramref name="unit"/> sees the player in <paramref name="view"/>: not stunned, it has noticed
    /// them or has them inside its sight with no wall between.</summary>
    public static bool Sees(FieldUnit unit, FieldView view, NavEdges? walls)
    {
        ArgumentNullException.ThrowIfNull(unit);
        ArgumentNullException.ThrowIfNull(view);
        return !unit.Stunned && (Noticed(unit) || (unit.Sight is { } sight &&
            EdgeDistance(sight, view.X, view.Z) <= 0 && !Walled(walls, view, sight)));
    }

    // The enemies that pulse: within the range on the player's floor and not defeated, those that see the player
    // first, then the nearest, at most Slots of them.
    private static List<(FieldUnit Unit, double Distance, bool Sees)> Chosen(FieldView view, int height, NavEdges? walls)
    {
        var near = new List<(FieldUnit Unit, double Distance, bool Sees)>();
        foreach (var unit in view.Units)
        {
            if (unit.Kind != FieldKind.Enemy || unit.Hp is <= 0 || Math.Abs(unit.Y - view.Y) >= height)
            {
                continue;
            }
            var dx = unit.X - view.X;
            var dz = unit.Z - view.Z;
            var distance = Math.Sqrt((dx * dx) + (dz * dz));
            if (distance <= Range)
            {
                near.Add((unit, distance, Sees(unit, view, walls)));
            }
        }
        return [.. near.OrderByDescending(n => n.Sees).ThenBy(n => n.Distance).Take(Slots)];
    }

    private static bool Noticed(FieldUnit unit) =>
        (unit.AiState is { } state && NoticedStates.Contains(state)) ||
        (unit.AiRequested is { } requested && NoticedStates.Contains(requested));

    // Keeps each chosen enemy on its slot, silences freed slots, and holds each pulse. Called under the gate.
    private void Voice(FieldView view, List<(FieldUnit Unit, double Distance, bool Sees)> chosen, long now)
    {
        var keys = chosen.Select(c => Key(c.Unit)).ToList();
        for (var i = 0; i < slots.Length; i++)
        {
            if (slots[i].Key is { } key && !keys.Contains(key, StringComparer.Ordinal))
            {
                slots[i].Clear();
                cues.Silence(Channels[i]);
            }
        }
        var source = samples.SightZone(sound());
        for (var c = 0; c < chosen.Count; c++)
        {
            var (unit, distance, sees) = chosen[c];
            var index = Array.FindIndex(slots, s => s.Key == keys[c]);
            index = index >= 0 ? index : Array.FindIndex(slots, s => s.Key is null);
            slots[index].Key = keys[c];
            var bearing = CameraFrame.Bearing(view.Pose, unit.X, unit.Z);
            var tone = new HeldTone(
                Hertz, CameraFrame.Pan(bearing), Volume(distance, sees), slots[index].Burst(source, Every(sees), index, now),
                Loops: true, Broadband: true, HeadShadow: headShadow(), Hrtf: hrtf(), Bearing: bearing);
            if (slots[index].Tone != tone)
            {
                slots[index].Tone = tone;
                cues.Hold(Channels[index], tone);
            }
        }
    }

    private static string Key(FieldUnit unit) =>
        unit.Id ?? string.Create(CultureInfo.InvariantCulture, $"{Math.Round(unit.X)},{Math.Round(unit.Z)}");

    // Silences every slot that plays. Called under the gate.
    private void Quiet()
    {
        for (var i = 0; i < slots.Length; i++)
        {
            if (slots[i].Key is not null)
            {
                slots[i].Clear();
                cues.Silence(Channels[i]);
            }
        }
    }

    /// <summary>Where in a loop of <paramref name="every"/> milliseconds slot <paramref name="index"/>'s pulse starts, so
    /// pulses together don't land at once: the slots spread evenly over the room the loop has after the pulse, 0, 400 and
    /// 800 ms in the quiet loop as before, 0, 150 and 300 ms in a seen enemy's (#2487: the old offsets were clamped to
    /// the room, so two slots coincided).</summary>
    public static int Offset(int every, int index) =>
        index * (every - PulseMilliseconds) / (Slots - 1);

    private sealed class Slot
    {
        private (CueSample? Source, int Every)? shapedFor;
        private CueSample? shaped;

        public string? Key { get; set; }

        public HeldTone? Tone { get; set; }

        // This slot's pulse loop, made once and kept while its sound and rate stay, so the held tone stays equal and
        // the loop never restarts; each slot starts a little later in the loop, so pulses together don't land at once.
        public CueSample Burst(CueSample? source, int every, int index, long now)
        {
            if (shaped is null || shapedFor != (source, every))
            {
                shapedFor = (source, every);
                shaped = SonarBurst.Make(
                    source?.Name ?? "sight-zone-tone", source, Hertz, every, PulseMilliseconds,
                    Offset(every, index), now);
            }
            return shaped;
        }

        public void Clear()
        {
            Key = null;
            Tone = null;
            shaped = null;
            shapedFor = null;
        }
    }
}
