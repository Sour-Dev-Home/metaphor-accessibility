namespace Metaphor.Features.Field;

/// <summary>The lifts of <c>data/fields/mechanisms.json</c> as ways to another map (#2224), for the objective key's exit
/// fallback and story guess (<see cref="ObjectiveFallback"/>): while <paramref name="on"/> (the testing setting) says so,
/// each lift on a map leads to each other map it stops at, from its control's place. A lift's ride loads the map chosen
/// from its list (docs/findings/map-169-lift-changes-maps-static.md, game build 548ddc95…, Steam build 18330018), so
/// it is a way between maps, like a script exit, not a step within one; it goes both ways, so it counts only toward a
/// map that holds the objective, as a shared exit does (<see cref="FieldExit.Shared"/>).</summary>
/// <param name="data">The shared mechanisms data (<see cref="FieldMechanisms.Shipped"/>, as the gate waits read it).</param>
/// <param name="on">Whether lifts are offered, read on each ask.</param>
/// <param name="mapName">A map's name as the game shows it, or null while unknown.</param>
[Metaphor.Core.Settings.FeatureSetting<FieldFeature>(FieldFeature.ObjectiveLifts)]
public sealed class FieldLifts(FieldMechanisms data, Func<bool> on, Func<int, string?> mapName)
{
    /// <summary>What the beacon calls a lift: "Guiding to the lift".</summary>
    public const string TargetName = "the lift";

    /// <summary>What is said at the lift, before the stop's name: the player interacts and picks it from the game's
    /// list, as with <see cref="Beacon.JumpDownText"/>'s spots. The name is the stop's <c>MapName.msg</c> name; that the
    /// lift's list shows the same words is [NEEDS VERIFICATION by ear].</summary>
    public const string HereText = "Lift here. Interact and choose ";

    /// <summary>As <see cref="HereText"/>, when the stop's name isn't known.</summary>
    public const string HereUnnamedText = "Lift here. Interact and ride it on";

    private readonly FieldMechanisms data = data ?? throw new ArgumentNullException(nameof(data));
    private readonly Func<bool> on = on ?? throw new ArgumentNullException(nameof(on));
    private readonly Func<int, string?> mapName = mapName ?? throw new ArgumentNullException(nameof(mapName));

    /// <summary>Whether lifts are offered now.</summary>
    public bool IsOn => on();

    /// <summary>The lifts of map <paramref name="map"/> as exits, one per other stop, named by the lift's own name
    /// (<c>gimmick_002</c>), at its control's layout position, whose height is taken as its floor's
    /// [NEEDS VERIFICATION by ear]; none while off. Only a lift whose flags <paramref name="flag"/> reads as set counts,
    /// as <see cref="CrossingFlags.Usable"/> takes a crossing's: map 169's finding shows each lift's flag must be on
    /// (without <c>0x2b3c</c> it gives only a message), and a flag not yet read leaves it out. That holds for a flag the
    /// lift sets itself too: map 168's lift, while <c>0x2b3e</c> is off, offers map 169 alone, which the data doesn't
    /// say, so it waits for that first ride; the game's own marker already leads to it then (the finding's "Map 168
    /// already leads there"). One that also wants an item, a quest or a side is left out: the data doesn't say which.
    /// </summary>
    public IReadOnlyList<FieldExit> From(int map, Func<int, bool?> flag)
    {
        ArgumentNullException.ThrowIfNull(flag);
        if (!on())
        {
            return [];
        }
        return [.. data.OnMap(map)
            .Where(lift => lift.Kind == "lift" && !lift.Items && !lift.Quests && !lift.Side &&
                lift.Flags.All(id => flag(id) is true))
            .SelectMany(lift => (lift.Maps ?? []).Where(stop => stop != map).Select(stop =>
                new FieldExit(lift.Name, lift.At.X, lift.At.Y, lift.At.Z, new MapCall(stop, 0), Shared: true)))];
    }

    /// <summary>What is said at the lift toward map <paramref name="stop"/>: <see cref="HereText"/> and its name, or
    /// <see cref="HereUnnamedText"/>.</summary>
    public string Here(int stop) => mapName(stop) is { Length: > 0 } name ? HereText + name : HereUnnamedText;
}
