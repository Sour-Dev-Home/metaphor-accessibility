using System.Numerics;
using Metaphor.Core.Navigation;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>What one ping of the scan pulse (#2287) sounds as: the sonar's kinds, a drop, or the objective.</summary>
public enum ScanKind
{
    People,
    Objects,
    Exits,
    Pickups,

    /// <summary>A living field enemy, with a piece of the enemy drone (#2458), not a sonar voice.</summary>
    Enemies,

    /// <summary>The nearest point of a ledge with a drop past it (#2215's edges data), with the wall's sound.</summary>
    Drop,

    /// <summary>Where the objective key would guide (#652), with the guidance beep's note.</summary>
    Objective,
}

/// <summary>A thing the scan may ping: its kind, where it is, and its ground distance from the listener.</summary>
public sealed record ScanThing(ScanKind Kind, float X, float Y, float Z, double Distance);

/// <summary>One ping of a scan: <paramref name="Thing"/>, <paramref name="At"/> milliseconds after the press.</summary>
public sealed record ScanPing(long At, ScanThing Thing);

/// <summary>The scan pulse's tunables (#2287), each a setting.</summary>
/// <param name="Milliseconds">How long the ring takes to reach the sonar's range.</param>
/// <param name="Pings">The most things one scan pings.</param>
public readonly record struct ScanPulseLimits(int Milliseconds, int Pings)
{
    /// <summary>The settings file's <c>limits.field.scanPulseTime</c>, in milliseconds: 2 s by default, the research
    /// note's recommendation, inside The Last of Us Part II's 1 to 5 s scan time
    /// (docs/contributors/explanation/sound-vocabulary-scan-rumble-research.md#the-scan-pulse-2287, GC 1).</summary>
    public static SliderLimit TimeSlider { get; } = new("field", "scanPulseTime", 2000, 1000, 5000, 250)
    {
        Spoken = "Scan pulse time",
        Description = "How long, in milliseconds, the scan pulse's ring (`scanPulse`) takes to reach the sonar's " +
            "range. Nearer things ping sooner; pings never start less than 300 milliseconds apart, so a full scan " +
            "can run a little longer.",
        Order = 105,
    };

    /// <summary>The settings file's <c>limits.field.scanPulsePings</c>: 8 by default, the research note's cap, so a
    /// crowded town doesn't turn into noise.</summary>
    public static SliderLimit PingsSlider { get; } = new("field", "scanPulsePings", 8, 1, 12, 1)
    {
        Spoken = "Scan pulse pings",
        Description = "The most things one scan pulse (`scanPulse`) pings. The objective is always one of them.",
        Order = 106,
    };

    /// <summary>The sliders, for the field's settings list.</summary>
    public static IReadOnlyList<SliderLimit> Sliders { get; } = [TimeSlider, PingsSlider];

    /// <summary>The limits <paramref name="settings"/> give.</summary>
    public static ScanPulseLimits From(ModSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return new(TimeSlider.From(settings), PingsSlider.From(settings));
    }
}

/// <summary>The scan pulse's plan (#2287, the maintainer's decision of 2026-12-19 to keep it beside the continuous
/// sonar): one press sends a ring out to the sonar's range over <see cref="ScanPulseLimits.Milliseconds"/>, and each
/// chosen thing pings once as the ring reaches it, so nearer things ping first and distance becomes delay. Modelled on
/// The Last of Us Part II's enhanced listen mode, whose scan "Send[s] out a scan triggering audio cues at the target's
/// location" with a scan time "to reach its maximum distance" (docs/contributors/explanation/
/// sound-vocabulary-scan-rumble-research.md#the-scan-pulse-2287, GC 1); that the scan time makes nearer targets ping
/// first is the note's reading. The idea only; no code copied.
/// <para>Which things, within the ping cap: the objective first, always, so the scan answers "where am I going"; then
/// the nearest of each kind, nearest kind first, so one scan lets the player point to the nearest door, person and drop
/// (the issue's by-ear question); then the rest, nearest first, at most <see cref="PerKind"/> of a kind while other kinds
/// wait, so eight people in a town square don't crowd out the door.</para></summary>
public static class ScanPulse
{
    /// <summary>The least time between two pings' starts: the sound palette's 300 ms between onsets (AD 1), as the
    /// sonar's grid keeps.</summary>
    public const int SpacingMilliseconds = 300;

    /// <summary>The most pings of one kind, after each kind's nearest. The mod's choice: three keeps a crowd audible as a
    /// crowd without filling the cap.</summary>
    public const int PerKind = 3;

    /// <summary>How near the objective, across the ground, a person, object, exit or pickup is taken as the objective
    /// itself and left out, so it doesn't ping twice: one of the nearby list's 100-unit steps. A drop or an enemy there
    /// still pings.</summary>
    public const double SameAsObjective = Nearby.UnitsPerStep;

    /// <summary>The things around <paramref name="view"/> the scan may ping: the sonar's things within
    /// <paramref name="radius"/> and its floor band (<see cref="Sonar.FloorBand"/>; passers-by and defeated enemies
    /// left out, pickups as objects with <paramref name="voicing"/>'s pickup voice off, and a voice whose volume is 0 left
    /// out, so it takes no place), the nearest point of each of
    /// <paramref name="ledges"/> as a drop, and <paramref name="objective"/>, wherever it is.</summary>
    public static IReadOnlyList<ScanThing> Gather(
        FieldView view, double radius, SonarLimits voicing, IReadOnlyList<LedgeLine> ledges, FieldUnit? objective)
    {
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(ledges);
        var found = new List<ScanThing>();
        foreach (var thing in Nearby.AllWithin(view, radius: radius))
        {
            if (Math.Abs(thing.Unit.Y - view.Y) > Sonar.FloorBand || KindOf(thing.Unit, voicing) is not { } kind)
            {
                continue;
            }
            found.Add(new(kind, thing.Unit.X, thing.Unit.Y, thing.Unit.Z, thing.Distance));
        }
        foreach (var ledge in ledges)
        {
            if (Nearest(ledge.Points, view) is { } point && point.Distance <= radius
                && Math.Abs(point.At.Y - view.Y) <= Sonar.FloorBand)
            {
                found.Add(new(ScanKind.Drop, point.At.X, point.At.Y, point.At.Z, point.Distance));
            }
        }
        if (objective is not null)
        {
            var target = new ScanThing(
                ScanKind.Objective, objective.X, objective.Y, objective.Z, Ground(view, objective.X, objective.Z));
            found.RemoveAll(thing => thing.Kind is not (ScanKind.Drop or ScanKind.Enemies)
                && Math.Sqrt(Square(thing.X - target.X) + Square(thing.Z - target.Z)) <= SameAsObjective);
            found.Add(target);
        }
        return found;
    }

    /// <summary>Up to <paramref name="pings"/> of <paramref name="things"/>, nearest first: the objective, then each
    /// kind's nearest, then the rest with at most <see cref="PerKind"/> of a kind, and only then more of a kind already
    /// at <see cref="PerKind"/>. The objective stays in with a cap of one.</summary>
    public static IReadOnlyList<ScanThing> Choose(IReadOnlyList<ScanThing> things, int pings)
    {
        ArgumentNullException.ThrowIfNull(things);
        var cap = Math.Max(1, pings);
        var ordered = things.OrderBy(thing => thing.Distance).ToList();
        var picked = new List<ScanThing>();
        var counts = new Dictionary<ScanKind, int>();
        void Take(ScanThing thing)
        {
            picked.Add(thing);
            counts[thing.Kind] = counts.GetValueOrDefault(thing.Kind) + 1;
        }
        if (ordered.Find(thing => thing.Kind == ScanKind.Objective) is { } objective)
        {
            Take(objective);
        }
        foreach (var first in ordered.Where(thing => thing.Kind != ScanKind.Objective).GroupBy(thing => thing.Kind)
            .Select(kind => kind.First()))
        {
            if (picked.Count < cap)
            {
                Take(first);
            }
        }
        foreach (var thing in ordered)
        {
            if (picked.Count >= cap)
            {
                break;
            }
            if (thing.Kind != ScanKind.Objective && !picked.Exists(taken => ReferenceEquals(taken, thing))
                && counts.GetValueOrDefault(thing.Kind) < PerKind)
            {
                Take(thing);
            }
        }
        // Room left with only crowded kinds around: the crowd fills it, nearest first.
        foreach (var thing in ordered)
        {
            if (picked.Count >= cap)
            {
                break;
            }
            if (thing.Kind != ScanKind.Objective && !picked.Exists(taken => ReferenceEquals(taken, thing)))
            {
                Take(thing);
            }
        }
        return [.. picked.OrderBy(thing => thing.Distance)];
    }

    /// <summary>When each of <paramref name="chosen"/> pings: as the ring, crossing <paramref name="radius"/> in
    /// <paramref name="milliseconds"/>, reaches it (a thing past the range, the objective, at the ring's end), and never
    /// within <see cref="SpacingMilliseconds"/> of the ping before, so a ping is pushed later rather than overlap.</summary>
    public static IReadOnlyList<ScanPing> Schedule(IReadOnlyList<ScanThing> chosen, double radius, int milliseconds)
    {
        ArgumentNullException.ThrowIfNull(chosen);
        var range = Math.Max(1, radius);
        var pings = new List<ScanPing>(chosen.Count);
        long? last = null;
        foreach (var thing in chosen.OrderBy(thing => thing.Distance))
        {
            var reached = (long)Math.Round(Math.Min(thing.Distance, range) / range * Math.Max(0, milliseconds));
            var at = last is { } before ? Math.Max(reached, before + SpacingMilliseconds) : reached;
            pings.Add(new(at, thing));
            last = at;
        }
        return pings;
    }

    /// <summary>The sonar kind whose sound <paramref name="kind"/> takes, or null for an enemy, a drop or the
    /// objective.</summary>
    public static SonarKind? SonarKindOf(ScanKind kind) => kind switch
    {
        ScanKind.People => SonarKind.People,
        ScanKind.Objects => SonarKind.Objects,
        ScanKind.Exits => SonarKind.Exits,
        ScanKind.Pickups => SonarKind.Pickups,
        _ => null,
    };

    // The sonar's kind for a unit, as Sonar.VoiceOf; and every living enemy within the scan's range, which the sonar
    // never sounds (#2458): it pings with its pulse.
    private static ScanKind? KindOf(FieldUnit unit, SonarLimits voicing)
    {
        if (unit.Says == NearbyKind.Enemy)
        {
            return unit.Hp is <= 0 ? null : ScanKind.Enemies;
        }
        return Sonar.KindOf(unit.Says) switch
        {
            SonarKind.People when PassersBy.Is(unit) => null,
            SonarKind.People => ScanKind.People,
            SonarKind.Pickups when voicing.PickupVoice && voicing.PickupVolume <= 0 => null,
            SonarKind.Pickups => voicing.PickupVoice ? ScanKind.Pickups : ScanKind.Objects,
            SonarKind.Objects => ScanKind.Objects,
            SonarKind.Exits => ScanKind.Exits,
            _ => null,
        };
    }

    private static (Vector3 At, double Distance)? Nearest(IReadOnlyList<Vector3> points, FieldView view)
    {
        (Vector3 At, double Distance)? best = null;
        foreach (var point in points)
        {
            var distance = Ground(view, point.X, point.Z);
            if (best is null || distance < best.Value.Distance)
            {
                best = (point, distance);
            }
        }
        return best;
    }

    private static double Ground(FieldView view, float x, float z) => Math.Sqrt(Square(x - view.X) + Square(z - view.Z));

    private static double Square(double value) => value * value;
}
