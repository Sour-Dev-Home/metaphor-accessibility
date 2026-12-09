namespace Metaphor.Settings.Tests.FieldWalk;

/// <summary>The maps a virtual walk of the field moves over (#1871): ground, and the things placed on it. In memory
/// for now; the world model of #1869 fills one from its per-map files once their format is final.</summary>
public interface IWorldModel
{
    /// <summary>Map <paramref name="id"/>, or null when the model has none.</summary>
    WorldMap? Map(int id);

    /// <summary>Every map the model holds.</summary>
    IReadOnlyList<WorldMap> Maps { get; }
}

/// <summary>What a placed thing is to the fake game: which of the game's lists it is read from, and how the mod learns
/// its name.</summary>
public enum ThingKind
{
    /// <summary>A door: read from the doors' list, named by the game's label for where it leads.</summary>
    Door,

    /// <summary>An exit: read from the doors' list, named by a names-table row of kind <c>exit</c>.</summary>
    Exit,

    /// <summary>A field object to examine: read from the objects' list, named by a names-table row.</summary>
    Examine,

    /// <summary>An invisible trigger the player walks into, such as a story step's spot: read by no list.</summary>
    Trigger,
}

/// <summary>A walkable rectangle of ground, level at <paramref name="Y"/>, or a ramp (stairs) rising along Z from
/// <paramref name="Y"/> at <paramref name="MinZ"/> to <paramref name="YAtMaxZ"/> at <paramref name="MaxZ"/>.</summary>
public sealed record Ground(float MinX, float MinZ, float MaxX, float MaxZ, float Y, float? YAtMaxZ = null)
{
    /// <summary>Whether (<paramref name="x"/>, <paramref name="z"/>) is on it.</summary>
    public bool Contains(float x, float z) => x >= MinX && x <= MaxX && z >= MinZ && z <= MaxZ;

    /// <summary>Its height at <paramref name="z"/>.</summary>
    public float HeightAt(float z) => YAtMaxZ is not { } top || MaxZ <= MinZ
        ? Y
        : Y + ((top - Y) * (z - MinZ) / (MaxZ - MinZ));
}

/// <summary>Where a door leads: a map and the spot the player arrives on, facing <paramref name="Heading"/>.</summary>
public sealed record Arrival(int Map, float X, float Y, float Z, double Heading = 0);

/// <summary>One thing placed on a map.</summary>
/// <param name="Id">Its object id, as the field reads give one (<c>door-0</c>, <c>object-3</c>).</param>
/// <param name="Kind">What it is.</param>
/// <param name="X">Its position, in the game's units, as <c>FieldUnit</c>'s.</param>
/// <param name="Y">Its height.</param>
/// <param name="Z">Its other ground axis.</param>
/// <param name="Name">Its name: a door's is the place it leads to, said "Door to" it; an exit's or an examine
/// point's is its names-table row's.</param>
/// <param name="Leads">For a door or an exit, where it leads.</param>
/// <param name="Radius">For a trigger, how near the player must come.</param>
public sealed record PlacedThing(
    string Id, ThingKind Kind, float X, float Y, float Z, string? Name = null, Arrival? Leads = null, float Radius = 100);

/// <summary>One map: its id, its own name, its field file numbers (<c>f_&lt;a&gt;_&lt;b&gt;</c>), its ground and its
/// things. <paramref name="CameraHeading"/> is the fixed way the camera looks, which the movement keys follow.</summary>
public sealed record WorldMap(
    int Id, string Name, int FileA, int FileB, IReadOnlyList<Ground> Ground, IReadOnlyList<PlacedThing> Things,
    double CameraHeading = 0)
{
    /// <summary>The highest stretch of ground under (<paramref name="x"/>, <paramref name="z"/>) no more than
    /// <paramref name="climb"/> above <paramref name="fromY"/>, or null when there is none: a wall.</summary>
    public float? GroundAt(float x, float z, float fromY, float climb)
    {
        float? best = null;
        foreach (var ground in Ground)
        {
            if (ground.Contains(x, z) && ground.HeightAt(z) is var y && Math.Abs(y - fromY) <= climb &&
                (best is null || y > best))
            {
                best = y;
            }
        }
        return best;
    }
}

/// <summary>A world model held in memory, for hand-built test maps.</summary>
public sealed class InMemoryWorldModel(params WorldMap[] maps) : IWorldModel
{
    public IReadOnlyList<WorldMap> Maps { get; } = maps;

    public WorldMap? Map(int id) => Maps.FirstOrDefault(map => map.Id == id);
}
