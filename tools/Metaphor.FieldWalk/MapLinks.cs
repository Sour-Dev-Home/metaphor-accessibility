namespace Metaphor.FieldWalk;

/// <summary>The ways between maps (#1871): every door, exit and trigger that leads to another map, for a route that
/// crosses maps.</summary>
public static class MapLinks
{
    /// <summary>Each map's fewest crossings to <paramref name="target"/>, over every thing that leads on; maps that
    /// can't reach it are missing.</summary>
    public static IReadOnlyDictionary<int, int> Hops(IWorldModel world, int target)
    {
        ArgumentNullException.ThrowIfNull(world);
        var into = new Dictionary<int, HashSet<int>>();
        foreach (var map in world.Maps)
        {
            foreach (var to in map.Things.Where(thing => thing.Leads is not null).Select(thing => thing.Leads!.Map))
            {
                if (to != map.Id)
                {
                    (into.TryGetValue(to, out var from) ? from : into[to] = []).Add(map.Id);
                }
            }
        }
        var hops = new Dictionary<int, int> { [target] = 0 };
        var queue = new Queue<int>([target]);
        while (queue.TryDequeue(out var map))
        {
            foreach (var from in into.GetValueOrDefault(map) ?? [])
            {
                if (hops.TryAdd(from, hops[map] + 1))
                {
                    queue.Enqueue(from);
                }
            }
        }
        return hops;
    }

    /// <summary>The things on <paramref name="map"/> that lead nearer the target of <paramref name="hops"/>: fewest crossings first, then nearest (<paramref name="x"/>, <paramref name="z"/>).
    /// </summary>
    public static IReadOnlyList<PlacedThing> Onward(WorldMap map, IReadOnlyDictionary<int, int> hops, float x, float z)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(hops);
        var here = hops.GetValueOrDefault(map.Id, int.MaxValue);
        return [.. map.Things
            .Where(thing => thing.Leads is { } leads && leads.Map != map.Id && hops.TryGetValue(leads.Map, out var left) && left < here)
            .OrderBy(thing => hops[thing.Leads!.Map])
            .ThenBy(thing => ((thing.X - x) * (thing.X - x)) + ((thing.Z - z) * (thing.Z - z)))];
    }
}
