namespace Metaphor.Features.Field;

/// <summary>Which people of the area overview are shopkeepers (#2169), testing: for each shop spot of the field's people
/// table (<see cref="PersonPlacement.Shop"/>, a row whose talk opens a shop, proven from its script statically,
/// docs/findings/people-placements-static.md "Shopkeepers from the scripts", game build 548ddc95…, Steam build
/// 18330018), the person loaded nearest it within <see cref="Reach"/>. A loaded person isn't tied to their table row, so
/// the join is by place: that the nearest loaded person is that row's is [NEEDS VERIFICATION]. Only someone the game
/// has loaded counts, so the spots' guessed gates never decide; spots at one place give one shopkeeper. With the
/// shopkeeper away someone else standing near the spot is counted. Only people said as people count, as in the
/// overview's people.</summary>
public static class AreaShopkeepers
{
    /// <summary>How far from a spot its person may stand, as the objective's people (<see cref="ObjectivePeople.Reach"/>).
    /// </summary>
    public const float Reach = ObjectivePeople.Reach;

    /// <summary>Whether a unit of <paramref name="units"/> is the shopkeeper of one of <paramref name="spots"/>.</summary>
    public static Func<FieldUnit, bool> Of(IReadOnlyList<PersonPlacement> spots, IReadOnlyList<FieldUnit> units)
    {
        ArgumentNullException.ThrowIfNull(spots);
        ArgumentNullException.ThrowIfNull(units);
        var people = units.Where(unit => unit.Says == NearbyKind.Person).ToList();
        var keepers = new HashSet<FieldUnit>();
        foreach (var spot in spots.Where(spot => spot.Shop))
        {
            if (people.Where(person => Ground(spot, person) <= Reach * Reach).MinBy(person => Ground(spot, person)) is { } keeper)
            {
                keepers.Add(keeper);
            }
        }
        return keepers.Count == 0 ? _ => false : keepers.Contains;
    }

    private static float Ground(PersonPlacement spot, FieldUnit unit) =>
        ((spot.At.X - unit.X) * (spot.At.X - unit.X)) + ((spot.At.Z - unit.Z) * (spot.At.Z - unit.Z));
}
