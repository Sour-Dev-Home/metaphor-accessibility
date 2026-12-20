namespace Metaphor.FieldWalk;

/// <summary>Which ways on of the world's maps a player reaches over the ground (#2349): from each map's first arrival,
/// and from every place a way on or a join so reached puts them, on another map or the same one, until no new place
/// turns up. A part of a map only another map's way on leads into is then reached when that way on is.</summary>
public static class WaysReached
{
    /// <summary>The ways on reached on each map of <paramref name="starts"/>, by map id. <paramref name="starts"/> are the
    /// maps a walk can stand on, each with its first arrival; <paramref name="puts"/> gives where arriving at a way on's
    /// lead sets the player down (itself, or where its entry script loads them); <paramref name="joins"/> the things of a
    /// map that move the player within it, no ways on, each with where (an action spot's landing, a volume's move);
    /// <paramref name="reaches"/> whether a player at an arrival sets off a thing (<see cref="RealWalks.ReachesThing(WorldMap, Arrival, PlacedThing)"/>
    /// over real maps).</summary>
    public static IReadOnlyDictionary<int, IReadOnlySet<PlacedThing>> Of(
        IReadOnlyList<(WorldMap Map, Arrival Start)> starts, Func<Arrival, IEnumerable<Arrival>> puts,
        Func<WorldMap, IEnumerable<(PlacedThing Thing, Arrival To)>> joins, Func<WorldMap, Arrival, PlacedThing, bool> reaches)
    {
        ArgumentNullException.ThrowIfNull(starts);
        ArgumentNullException.ThrowIfNull(puts);
        ArgumentNullException.ThrowIfNull(joins);
        ArgumentNullException.ThrowIfNull(reaches);
        var maps = starts.ToDictionary(start => start.Map.Id, start => start.Map);
        var reached = maps.Keys.ToDictionary(id => id, _ => new HashSet<PlacedThing>());
        var joined = maps.Values.ToDictionary(map => map.Id, map => joins(map).ToList());
        var places = new Queue<Arrival>(starts.Select(start => start.Start));
        var seen = new HashSet<Arrival>(places);
        while (places.TryDequeue(out var at))
        {
            if (!maps.TryGetValue(at.Map, out var map))
            {
                continue;
            }
            foreach (var way in map.Things.Where(thing => thing.Leads is not null && !reached[map.Id].Contains(thing) &&
                reaches(map, at, thing)).ToList())
            {
                reached[map.Id].Add(way);
                foreach (var next in puts(way.Leads!).Where(seen.Add))
                {
                    places.Enqueue(next);
                }
            }
            foreach (var join in joined[map.Id].Where(join => !seen.Contains(join.To) && reaches(map, at, join.Thing)).ToList())
            {
                seen.Add(join.To);
                places.Enqueue(join.To);
            }
        }
        return reached.ToDictionary(pair => pair.Key, pair => (IReadOnlySet<PlacedThing>)pair.Value);
    }
}
