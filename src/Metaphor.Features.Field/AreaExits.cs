namespace Metaphor.Features.Field;

/// <summary>An area's ways out that aren't doors (#2526): the script-hit volumes that load another map when walked into
/// (<see cref="FieldExits"/>), such as a town's street ends. No unit list the mod reads holds them, so the area overview
/// adds them from the field's own files: only the ones open by their story flags now, and never one whose firing sets a
/// flag that shuts it, as those are mostly one-time story events and would tell where the story goes next (docs/findings/area-overview-missing-doors-and-shop-kinds.md, game build 548ddc95…, Steam build 18330018).</summary>
/// <param name="exits">A map's script exits; null while they load or for a map without files.</param>
/// <param name="placeName">What a map id's place is called, or null.</param>
/// <param name="flag">A story flag's state, or null when unread.</param>
public sealed class AreaExits(
    Func<int, IReadOnlyList<FieldExit>?> exits, Func<int, string?> placeName, Func<int, bool?> flag)
{
    /// <summary>How far, in game units, outside an exit's box a player who left by it may last have stood: 6 steps, as
    /// for a door come in by (<see cref="ExitVisits.ArriveWithin"/>). [NEEDS VERIFICATION] by ear.</summary>
    public const double UsedWithin = ExitVisits.ArriveWithin;

    /// <summary>How far outside an exit's box a floor's end is still that exit's (<see cref="SidePaths"/>): 3 steps, as
    /// for a door. [NEEDS VERIFICATION] by ear.</summary>
    public const double EndWithin = SidePaths.DoorWithin;

    /// <summary>Starts loading <paramref name="map"/>'s exits, so a later press has them.</summary>
    public void Prepare(int map) => _ = exits(map);

    /// <summary><paramref name="view"/> with its map's open exits to other maps added, each called "Exit to" the place
    /// it leads to, or left nameless ("Exit") when that has no name.</summary>
    public FieldView With(FieldView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        return view.MapId is { } map && Open(map).Select(Unit).ToArray() is { Length: > 0 } added
            ? view with { Units = [.. view.Units, .. added] }
            : view;
    }

    /// <summary>The open exit of map <paramref name="map"/> to map <paramref name="to"/> nearest
    /// (<paramref name="x"/>, <paramref name="z"/>), within <paramref name="within"/> of it; null for none.</summary>
    public FieldExit? Between(int map, int to, float x, float z, double within = UsedWithin) => Open(map)
        .Where(exit => exit.To.Map == to && Ground(exit, x, z) <= within)
        .OrderBy(exit => Ground(exit, x, z)).Select(exit => (FieldExit?)exit).FirstOrDefault();

    /// <summary>Whether an open exit of map <paramref name="map"/> is within <see cref="EndWithin"/> of
    /// (<paramref name="x"/>, <paramref name="z"/>) and on the level of <paramref name="y"/>.</summary>
    public bool Near(int map, float x, float y, float z) => Open(map).Any(
        exit => Math.Abs(exit.Y - y) < Nearby.HeightThreshold && Ground(exit, x, z) <= EndWithin);

    private IEnumerable<FieldExit> Open(int map) =>
        (exits(map) ?? []).Where(exit => exit.To.Map != map && exit.Done is null && FieldExits.IsOpen(exit, flag));

    // Listed as something to examine, which has no reach of its own, so an exit is never "in reach".
    private FieldUnit Unit(FieldExit exit) => new(
        FieldKind.Examinable, exit.X, exit.Y, exit.Z,
        placeName(exit.To.Map) is { Length: > 0 } place ? "Exit to " + place : null, Raw: exit.Volume,
        Called: NearbyKind.Exit);

    private static double Ground(FieldExit exit, float x, float z) => exit.Box.DistanceTo(x - exit.X, z - exit.Z);
}
