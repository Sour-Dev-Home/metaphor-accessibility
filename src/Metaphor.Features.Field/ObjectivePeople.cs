using System.Numerics;
using Metaphor.Core;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>What <see cref="ObjectivePeople"/> makes of the objective's target.</summary>
/// <param name="Stand">Where the person the target stands at is placed now, when they aren't loaded; null to keep the
/// target where it is.</param>
/// <param name="When">When they stand there, such as "at night", when it isn't now; null to say nothing extra.</param>
public sealed record ObjectivePerson(Vector3? Stand, string? When);

/// <summary>The person the objective stands at, when the engine hasn't loaded them (#2247), only while
/// <see cref="FieldFeature.ObjectivePeople"/> is on: the spots of <c>data/people/placements.json</c> on the target's
/// field within <see cref="Reach"/> of it, checked against the date and the story flags now
/// (<see cref="PlacementCheck"/>). A loaded person near the spot wins and changes nothing. A spot placed now and not
/// loaded (out of the units' read range) moves the target to it; one placed at another time of day or weekday adds when;
/// any gate that can't be read says nothing extra. That the game's marker for a row stands at the person to talk to is
/// [NEEDS VERIFICATION]. The nearby list keeps to loaded people: the units are read out past its longest range
/// (<see cref="Nearby.MaxRadius"/>), so a spot in its range with no one loaded is one the engine hasn't placed, and a row
/// for it would be a person who isn't there.</summary>
[FeatureSetting<FieldFeature>(FieldFeature.ObjectivePeople)]
public sealed class ObjectivePeople
{
    /// <summary>How near the target a spot must be to count as the person it stands at, in game units: the game's
    /// far reach for a talk (docs/findings/field-interaction-prompt-static.md). The mod's choice; [NEEDS VERIFICATION]
    /// against how far the converted markers sit from the people they mark.</summary>
    public const float Reach = 300;

    private readonly Lazy<PeoplePlacements> placements;
    private readonly Func<GameDate?> today;
    private readonly Func<int, bool?> storyFlag;
    private readonly Func<IReadOnlyList<FieldUnit>?> live;
    private readonly Func<bool> isOn;

    /// <summary>A check over <paramref name="placements"/> (read once, on first use), the date from
    /// <paramref name="today"/>, the story flags through <paramref name="storyFlag"/> and the loaded units from
    /// <paramref name="live"/> (null when unread), on while <paramref name="isOn"/> says so.</summary>
    public ObjectivePeople(
        Func<PeoplePlacements> placements, Func<GameDate?> today, Func<int, bool?> storyFlag,
        Func<IReadOnlyList<FieldUnit>?> live, Func<bool> isOn)
    {
        ArgumentNullException.ThrowIfNull(placements);
        ArgumentNullException.ThrowIfNull(today);
        ArgumentNullException.ThrowIfNull(storyFlag);
        ArgumentNullException.ThrowIfNull(live);
        ArgumentNullException.ThrowIfNull(isOn);
        this.placements = new(placements);
        this.today = today;
        this.storyFlag = storyFlag;
        this.live = live;
        this.isOn = isOn;
    }

    /// <summary>Starts reading the placements off the caller's thread while the setting is on, so the first press
    /// doesn't wait for them.</summary>
    public void Warm()
    {
        if (isOn() && !placements.IsValueCreated)
        {
            _ = Task.Run(() => placements.Value);
        }
    }

    /// <summary>The person the target at <paramref name="x"/>, <paramref name="z"/> on field <paramref name="field"/>
    /// stands at, for a player at <paramref name="player"/>, or null to leave the target as it is: with the setting off,
    /// with no spot near it, with a loaded person there or the units unread, or when a gate can't be read. A spot placed
    /// now moves the target only from beyond the units' read range (<see cref="Nearby.MaxRadius"/>): within it, no one
    /// loaded there means the engine hasn't placed them, whatever our guessed gates say.</summary>
    public ObjectivePerson? At(string field, float x, float z, FieldPose player)
    {
        if (!isOn())
        {
            return null;
        }
        var near = placements.Value.On(field).Where(spot => Ground(spot.At, x, z) <= Reach * Reach).ToList();
        if (near.Count == 0)
        {
            return null;
        }
        // Live wins: a person loaded at a spot is where the target already leads.
        if (live() is not { } units ||
            units.Any(unit => unit.Kind == FieldKind.Person && near.Any(spot => Ground(spot.At, unit.X, unit.Z) <= Reach * Reach)))
        {
            return null;
        }
        var date = today();
        var checks = near.Select(spot => (spot, check: PlacementCheck.Of(spot.Gates, date, storyFlag))).ToList();
        if (checks.Where(c => c.check.State == PlacementState.Here).Select(c => c.spot).MinBy(spot => Ground(spot.At, x, z))
            is { } here)
        {
            return Ground(here.At, player.X, player.Z) > Nearby.MaxRadius * Nearby.MaxRadius ? new(here.At, null) : null;
        }
        if (checks.Any(c => c.check.State == PlacementState.Unknown))
        {
            return null;
        }
        var whens = checks.Where(c => c.check.State == PlacementState.NotNow).Select(c => When(c.spot.Gates, c.check))
            .Distinct().ToList();
        return whens.Count switch
        {
            0 => null,
            1 => new(null, whens[0]),
            _ => new(null, "at another time"),
        };
    }

    /// <summary>The target's name with <paramref name="when"/>: "the objective, there at night".</summary>
    public static string Named(string name, string when) => $"{name}, there {when}";

    /// <summary>When a spot that fails only on the time of day or the weekday stands there: "at night", "by day", "on
    /// another day", "at another time of day" or "at another time". Shared with <see cref="WhereNow"/>.</summary>
    internal static string When(PlacementGates gates, PlacementCheck check) => check switch
    {
        { WrongSlot: true, WrongWeekday: true } => "at another time",
        { WrongWeekday: true } => "on another day",
        _ when (gates.Slots & ~PlacementGates.NightSlots) == 0 => "at night",
        _ when (gates.Slots & ~PlacementGates.DaySlots) == 0 => "by day",
        _ => "at another time of day",
    };

    private static float Ground(Vector3 at, float x, float z) => ((at.X - x) * (at.X - x)) + ((at.Z - z) * (at.Z - z));
}
