using System.Numerics;
using Metaphor.FieldGeometry;

namespace Metaphor.FieldWalk;

/// <summary>The maps a virtual walk of the field moves over (#1871): ground, and the things placed on it. In memory
/// for now; the world model of #1869 fills one from its per-map files once their format is final.</summary>
public interface IWorldModel
{
    /// <summary>Map <paramref name="id"/>, or null when the model has none.</summary>
    WorldMap? Map(int id);

    /// <summary>Every map the model holds.</summary>
    IReadOnlyList<WorldMap> Maps { get; }

    /// <summary>Map <paramref name="id"/>'s arrival points in index order, the position a map load names (#2377); none
    /// unless the model knows them.</summary>
    IReadOnlyList<Arrival> Arrivals(int id) => [];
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

    /// <summary>An invisible trigger the player walks into, such as a story step's spot or a map's exit volume: read by
    /// no list. One that <see cref="PlacedThing.Leads"/> somewhere takes the player there.</summary>
    Trigger,

    /// <summary>A person the player talks to by confirming near them: read by no list.</summary>
    Person,

    /// <summary>One of the game's own action spots (#2054): confirming in its box, facing the landing, takes the player
    /// over a break in the floor to where it <see cref="PlacedThing.Lands"/>. Read by no list.</summary>
    Crossing,

    /// <summary>A hole in the floor the player walked over (#1580, <see cref="WorldMap.Holes"/>): only in
    /// <see cref="FakeFieldGame.Crossed"/>, never among a map's things.</summary>
    Hole,

    /// <summary>A menu the game opens as the player arrives, whose way out is the only way off the map (#1871): the rest
    /// area's. Confirming anywhere on the map takes it, where nothing else is in reach. Read by no list.</summary>
    Menu,

    /// <summary>A gimmick the player uses by confirming near it, such as a lever (#2397): read from the objects' list, a
    /// <c>.gmk</c> record by its name, which its field's gimmick script names a function for. Not among the field reads
    /// the mod is given.</summary>
    Gimmick,

    /// <summary>A stealth section's enemy the player stuns by confirming near it (#2397, <see cref="SneakSections"/>): at
    /// its spawn, by the spawn's name. Not among the field reads the mod is given.</summary>
    Enemy,
}

/// <summary>A trigger's box on the ground: <paramref name="HalfX"/> and <paramref name="HalfZ"/> each way from its
/// middle, turned <paramref name="TurnDegrees"/> about the vertical: its first axis, +X, toward -Z. That way the arrivals
/// stand in front of the ways on they came by, the other way beside them (docs/findings/field-hit-volume-scale.md, "The
/// turn's sign").</summary>
public sealed record Box(float HalfX, float HalfZ, double TurnDegrees = 0)
{
    /// <summary>Whether a point (<paramref name="dx"/>, <paramref name="dz"/>) from the box's middle is in it, or within
    /// <paramref name="reach"/> of it each way.</summary>
    public bool Contains(float dx, float dz, float reach = 0)
    {
        var turn = TurnDegrees * Math.PI / 180;
        var (sin, cos) = Math.SinCos(turn);
        var x = (dx * cos) - (dz * sin);
        var z = (dx * sin) + (dz * cos);
        return Math.Abs(x) <= HalfX + reach && Math.Abs(z) <= HalfZ + reach;
    }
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
/// <param name="Box">For a trigger, its box, which then stands in for <paramref name="Radius"/>.</param>
/// <param name="Requires">For a trigger or a crossing, the story flag it waits for, or null: until it is set, it does
/// nothing.</param>
/// <param name="Done">For a trigger, the story flag that retires it, or null.</param>
/// <param name="Rise">How far above or below <paramref name="Y"/> the player may stand to set it off or confirm on it,
/// or null for any height: on a map with floors over one another, a thing on another floor is out of reach.</param>
/// <param name="Lands">For a crossing, the spot on the same map it lands the player on; for a door, the one its scene puts
/// them on the first time they open it.</param>
/// <param name="Prompt">For a trigger, whether it is a prompt the player confirms in (a <c>.hittbl</c> row of kind 2,
/// docs/findings/field-prompt-volumes-are-kind-2-rows.md), not one they walk into.</param>
/// <param name="Auto">For a crossing, whether the game takes it by itself once the player is in its box, with no confirm,
/// facing or flag (a kind 6 row, #2387, docs/findings/field-action-spot-kind-6-jumps-on-entry-static.md).</param>
/// <param name="JumpsOff">For an <paramref name="Auto"/> crossing, whether it lands on no walkable area: map 223's
/// <c>o_j</c> spots, which a route keeps out of (#2394).</param>
public sealed record PlacedThing(
    string Id, ThingKind Kind, float X, float Y, float Z, string? Name = null, Arrival? Leads = null, float Radius = 100,
    Box? Box = null, int? Requires = null, int? Done = null,
    float? Rise = null, Arrival? Lands = null, bool Prompt = false, bool Auto = false,
    bool JumpsOff = false)
{
    /// <summary>Whether it acts while the flags read as <paramref name="flags"/> says.</summary>
    public bool Active(Func<int, bool> flags)
    {
        ArgumentNullException.ThrowIfNull(flags);
        return (Requires is not { } needed || flags(needed)) && (Done is not { } done || !flags(done));
    }

    /// <summary>Whether a player at height <paramref name="y"/> is on its floor (<see cref="Rise"/>).</summary>
    public bool OnFloor(float y) => Rise is not { } rise || MathF.Abs(y - Y) <= rise;

    /// <summary>Whether a point (<paramref name="x"/>, <paramref name="z"/>) is in it: in its box, or within its
    /// radius; a box reaches <paramref name="body"/> further, for a player's body rather than a point.</summary>
    public bool Holds(float x, float z, float body = 0) => Box is { } box
        ? box.Contains(x - X, z - Z, body)
        : MathF.Sqrt(((x - X) * (x - X)) + ((z - Z) * (z - Z))) <= Radius;
}

/// <summary>Ground the walk reads point by point, such as a navmesh, in place of <see cref="Ground"/> rectangles.
/// </summary>
public interface IWalkSurface
{
    /// <summary>The ground's height under (<paramref name="x"/>, <paramref name="z"/>) within <paramref name="climb"/>
    /// of <paramref name="fromY"/>, or null: a wall, or off the ground.</summary>
    float? GroundAt(float x, float z, float fromY, float climb);

    /// <summary>Whether no floor lies within <paramref name="climb"/> of the point (<paramref name="x"/>,
    /// <paramref name="y"/>, <paramref name="z"/>) and a body there clears every wall: a hole, not a place
    /// <see cref="GroundAt"/> refuses for a wall or a low roof.</summary>
    bool IsOpenHole(float x, float y, float z, float climb) => GroundAt(x, z, y, climb) is null;
}

/// <summary>One map: its id, its own name, its field file numbers (<c>f_&lt;a&gt;_&lt;b&gt;</c>), its ground and its
/// things. <paramref name="CameraHeading"/> is the fixed way the camera looks, which the movement keys follow. A map
/// with a <paramref name="Surface"/> walks on it, not on <paramref name="Ground"/>.</summary>
public sealed record WorldMap(
    int Id, string Name, int FileA, int FileB, IReadOnlyList<Ground> Ground, IReadOnlyList<PlacedThing> Things,
    double CameraHeading = 0, IWalkSurface? Surface = null)
{
    /// <summary>How far, across the ground, from the line over a <see cref="FloorHole"/> the walk lets the player cross: the
    /// mesh agent's radius.</summary>
    public const float HoleReach = 100;

    /// <summary>The narrow holes the world model lists in this map's floor (#1580). The walk takes the player over them,
    /// which nobody has yet seen the game do, so <see cref="FakeFieldGame.Crossed"/> has each one used.</summary>
    public IReadOnlyList<FloorHole> Holes { get; init; } = [];

    /// <summary>The navmesh file the mod finds for this map in the fake archive, for its routes, or null for none. A
    /// made-up map's only: a walk over real maps opens the game's archive.</summary>
    public byte[]? Nav { get; init; }

    /// <summary>The hole under (<paramref name="x"/>, <paramref name="z"/>) within <paramref name="climb"/> of
    /// <paramref name="fromY"/>, where the floor itself has no ground, or null.</summary>
    public FloorHole? HoleAt(float x, float z, float fromY, float climb)
    {
        foreach (var hole in Holes)
        {
            Vector2 from = new(hole.From.X, hole.From.Z), along = new Vector2(hole.To.X, hole.To.Z) - from;
            var off = new Vector2(x, z) - from;
            var part = Vector2.Dot(off, along) / along.LengthSquared();
            if (part is >= 0 and <= 1 && Vector2.Distance(off, along * part) <= HoleReach &&
                MathF.Abs(hole.From.Y - fromY) <= climb && FloorAt(x, z, fromY, climb) is null &&
                Surface?.IsOpenHole(x, hole.From.Y, z, climb) != false)
            {
                return hole;
            }
        }
        return null;
    }

    /// <summary>The highest stretch of ground under (<paramref name="x"/>, <paramref name="z"/>) no more than
    /// <paramref name="climb"/> above <paramref name="fromY"/>, or a listed hole's edge there, or null when there is none:
    /// a wall.</summary>
    public float? GroundAt(float x, float z, float fromY, float climb) =>
        FloorAt(x, z, fromY, climb) ?? HoleAt(x, z, fromY, climb)?.From.Y;

    private float? FloorAt(float x, float z, float fromY, float climb)
    {
        if (Surface is { } surface)
        {
            return surface.GroundAt(x, z, fromY, climb);
        }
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
