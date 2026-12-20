using System.Numerics;

namespace Metaphor.FieldWalk;

/// <summary>Why a way on of a map isn't reached over the ground from its first arrival (#2349): what the walk would have to
/// take to get there, from the world model alone.</summary>
public static class WayCauses
{
    /// <summary>The way on stands where no ground lies within reach of it: a door or volume placed off the floor.</summary>
    public const string OffTheGround = "off the ground";

    /// <summary>Only a place another map's way on leads to reaches it, and no way on that leads there is reached itself
    /// (<see cref="WaysReached"/>): a part of the map entered from elsewhere, which nothing reached joins.</summary>
    public const string EnteredElsewhere = "entered from another map";

    /// <summary>Only another of the map's arrivals reaches it, one no way on of any map leads to: a part entered by a
    /// scene, a script's call or nothing.</summary>
    public const string UnusedArrival = "an arrival no way on uses";

    /// <summary>An action spot that lands the player at least <see cref="Floor"/> higher.</summary>
    public const string Climb = "climb";

    /// <summary>An action spot that lands the player at least <see cref="Floor"/> lower.</summary>
    public const string Drop = "drop";

    /// <summary>An action spot that lands the player at about the same height.</summary>
    public const string Jump = "jump";

    /// <summary>A volume or door that moves the player to another spot of the same map.</summary>
    public const string Move = "move";

    /// <summary>Nothing in the world model joins it.</summary>
    public const string NoneFound = "none found";

    /// <summary>How far an action spot's landing rises or falls before it counts as a climb or a drop: about half the
    /// 303 to 361 units the game's kind 1 and kind 2 rows rise and fall
    /// (docs/findings/field-action-spots-join-areas-static.md).</summary>
    public const float Floor = 150;

    /// <summary>Each of <paramref name="map"/>'s ways on in <paramref name="unreached"/>, which no route reaches from
    /// <paramref name="start"/>, with its cause: the action spots and moves within the map a search over them by
    /// <paramref name="reaches"/> took (joined with "+", in the order taken), or why none did. <paramref name="arrivals"/>
    /// are the map's arrivals on ground; <paramref name="entries"/> the places on it other maps' ways on lead to.</summary>
    public static IReadOnlyList<(PlacedThing Way, string Cause)> Of(
        WorldMap map, Arrival start, IReadOnlyList<PlacedThing> unreached, IReadOnlyList<Arrival> arrivals,
        IReadOnlyList<Arrival> entries, Reach reaches)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(start);
        ArgumentNullException.ThrowIfNull(unreached);
        ArgumentNullException.ThrowIfNull(arrivals);
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(reaches);
        if (unreached.Count == 0)
        {
            return [];
        }
        var joins = map.Things
            .Select(thing => thing switch
            {
                { Kind: ThingKind.Crossing, Lands: { } lands } => (Thing: thing, To: lands, Cause: Spot(thing, lands)),
                { Leads: { } leads } when leads.Map == map.Id => (Thing: thing, To: leads, Cause: Move),
                _ => (Thing: thing, To: (Arrival?)null, Cause: ""),
            })
            .Where(join => join.To is not null)
            .ToList();
        // Breadth first over the joins: each place the player stands, with what they took to get there.
        var places = new List<(float X, float Y, float Z, string Cause)> { (start.X, start.Y, start.Z, "") };
        var taken = new HashSet<PlacedThing>();
        for (var i = 0; i < places.Count; i++)
        {
            var (x, y, z, cause) = places[i];
            foreach (var join in joins.Where(join => !taken.Contains(join.Thing) &&
                reaches(map, x, y, z, join.Thing.X, join.Thing.Y, join.Thing.Z)))
            {
                taken.Add(join.Thing);
                places.Add((join.To!.X, join.To.Y, join.To.Z, cause.Length == 0 ? join.Cause : $"{cause}+{join.Cause}"));
            }
        }
        return [.. unreached.Select(way => (way, places.Skip(1)
            .FirstOrDefault(place => reaches(map, place.X, place.Y, place.Z, way.X, way.Y, way.Z)) is { Cause.Length: > 0 } found
            ? Distinct(found.Cause)
            : !OnGround(map, way) ? OffTheGround
            : entries.Any(entry => reaches(map, entry.X, entry.Y, entry.Z, way.X, way.Y, way.Z)) ? EnteredElsewhere
            : arrivals.Any(arrival => reaches(map, arrival.X, arrival.Y, arrival.Z, way.X, way.Y, way.Z)) ? UnusedArrival
            : NoneFound))];
    }

    /// <summary>Whether the ground joins one point of a map to another: <see cref="RealWalks.Reaches"/> over real maps.
    /// </summary>
    public delegate bool Reach(WorldMap map, float x, float y, float z, float toX, float toY, float toZ);

    private static string Spot(PlacedThing spot, Arrival lands) =>
        lands.Y - spot.Y >= Floor ? Climb : spot.Y - lands.Y >= Floor ? Drop : Jump;

    // Each cause once, in the order first taken.
    private static string Distinct(string causes) => string.Join("+", causes.Split('+').Distinct());

    // Whether any navmesh cell lies within 200 of the way, as RealWalks.Reaches asks of a target; true on a map without
    // a navmesh.
    private static bool OnGround(WorldMap map, PlacedThing way) =>
        map.Surface is not NavSurface { Graph: { } graph } ||
        graph.CellsNear(new Vector3(way.X, way.Y, way.Z), 200, 10).Any();
}
