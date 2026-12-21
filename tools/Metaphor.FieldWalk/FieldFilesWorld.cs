using System.Globalization;
using System.Numerics;
using System.Text.Json;
using Metaphor.Core.Navigation;
using Metaphor.FieldGeometry;

namespace Metaphor.FieldWalk;

/// <summary>One map's entry in the world model's index (#1869): its field and whether it parsed, and why not.</summary>
public sealed record FieldIndexEntry(int Map, string? Field, string Status, IReadOnlyList<string> Reasons);

/// <summary>The world model of #1869 as a virtual walk's <see cref="IWorldModel"/> (#1871): <c>data/fields/maps/</c>'s
/// index and per-field files (format 2, docs/findings/world-model-static.md, game build 548ddc95…). Each map of a parsed
/// or partial field walks on that field's navmesh, read through <c>nav</c> when first walked, and holds the field's
/// doors (<see cref="ThingKind.Door"/>, by name), its collision volumes (<see cref="ThingKind.Trigger"/>, by name, in
/// their box; those with a destination lead there), its action spots that jump (<see cref="ThingKind.Crossing"/>,
/// #2054; kind 6 by itself, #2387) and, when the file has placed objects, its NPCs
/// (<see cref="ThingKind.Person"/>, by name). A volume's <c>size</c> is its full extent, scale applied: the first value
/// across, the second the ground depth, the third its height (docs/findings/field-hit-volume-scale.md), within which, or
/// <see cref="OneFloor"/> when that is more, the player must stand: map 169 has a way on 5,200 units over another path.
/// Whether the game measures the height from the volume's middle is [NEEDS VERIFICATION]. Its <c>turn</c> is degrees about the vertical (<see cref="Box"/>).</summary>
public sealed class FieldFilesWorld : IWorldModel
{
    /// <summary>The format of the per-field files this reads.</summary>
    public const int Format = 2;

    /// <summary>How far above or below a door, a person or a volume the player may be and still be on its floor. Ours,
    /// between how far things stand off their ground and how far floors lie over one another on the dungeon maps; the
    /// game's own reach is [NEEDS VERIFICATION].</summary>
    public const float OneFloor = 300;

    // The rest area, map 499 (f_3020_001), has no volume and no door: its script opens a menu whose last row loads the map
    // and arrival it was given, for the mine's map 144 (f_0151_006), position 5
    // (docs/findings/rest-area-menu-is-a-masked-talk-choice-static.md, build 548ddc95). Nobody has yet seen the game do it.
    private const string RestField = "f_3020_001";
    private const int RestLeadsTo = 144;
    private const int RestPosition = 5;

    // Map 144's door_0001, the mine's boss: its script opens it, plays the fight and puts the player at position 4, past it
    // (FldSetPlayerPos(4) in door_0151_006.cnut, build 548ddc95; docs/findings/mine-walk-stage-by-stage-static.md).
    private const string BossDoor = "door_0001";
    private const int BossPosition = 4;

    private readonly Dictionary<int, WorldMap> maps = [];
    private readonly Dictionary<int, IReadOnlyList<Arrival>> arrivals = [];
    private readonly Dictionary<(string Field, string Volume), string> functions = [];
    private readonly Dictionary<int, IReadOnlyList<(PlacedThing Volume, Arrival To)>> moves = [];
    private readonly Dictionary<int, IReadOnlyList<(Arrival Start, Arrival End)>> links = [];

    private FieldFilesWorld(IReadOnlyList<FieldIndexEntry> index) => Index = index;

    /// <summary>Every map of the index, with its status.</summary>
    public IReadOnlyList<FieldIndexEntry> Index { get; }

    public IReadOnlyList<WorldMap> Maps => [.. maps.Values.OrderBy(map => map.Id)];

    public WorldMap? Map(int id) => maps.GetValueOrDefault(id);

    /// <summary>Map <paramref name="id"/>'s arrival points (the field's <c>arrivals</c>, in index order), each
    /// arriving on that map.</summary>
    public IReadOnlyList<Arrival> Arrivals(int id) => arrivals.GetValueOrDefault(id) ?? [];

    /// <summary>Map <paramref name="id"/>'s volumes whose script moves the player to one of its own arrivals
    /// (<c>moves</c>, <c>FldPlayerSetPos(n)</c> with a constant, docs/findings/chapter3-story-steps-static.md: map 114's
    /// <c>collision_011</c> to arrival 6, game build 548ddc95), each with that arrival. The volume stays among the map's
    /// things as a trigger, and the walk doesn't move the player by it: many are death planes, push-back stops or one-off
    /// scenes, which the same finding names. Each still sets the player down there, so the map table's reach takes it.
    /// The walk-in ones with one back, the side dungeons' stairs and warps (<see cref="FieldLinks.PairedMoves"/>, #2438),
    /// also move the player, as a jump on entry does (<see cref="ThingKind.Crossing"/>).</summary>
    public IReadOnlyList<(PlacedThing Volume, Arrival To)> Moves(int id) => moves.GetValueOrDefault(id) ?? [];

    /// <summary>Map <paramref name="id"/>'s crossable gaps (<c>gaps</c> with <c>"crossable": true</c>): a stair or ramp
    /// between two areas of the <c>.NAV</c> cells that the triangle mesh holds and the cells leave out, walked both ways,
    /// as the mod's routes take them (<c>FieldLinks</c>, #652; docs/findings/field-geometry-chapter1-static.md, game build
    /// 548ddc95). Each is the two cells' centres either side; an end on no walkable cell reaches nothing.</summary>
    public IReadOnlyList<(Arrival Start, Arrival End)> Links(int id) => links.GetValueOrDefault(id) ?? [];

    /// <summary>Adds <paramref name="things"/> to each map of its field (#2397: a stealth section's enemies).</summary>
    public void Add(IEnumerable<(string Field, PlacedThing Thing)> things)
    {
        ArgumentNullException.ThrowIfNull(things);
        foreach (var group in things.GroupBy(pair => pair.Field, StringComparer.Ordinal))
        {
            foreach (var id in MapsOf(group.Key).ToList())
            {
                maps[id] = maps[id] with { Things = [.. maps[id].Things, .. group.Select(pair => pair.Thing)] };
            }
        }
    }

    /// <summary>The field of map <paramref name="id"/>, such as <c>f_0001_001</c>, or null.</summary>
    public string? FieldOf(int id) => Index.FirstOrDefault(entry => entry.Map == id)?.Field;

    /// <summary>The script function of volume <paramref name="thing"/> on map <paramref name="map"/>, or null.</summary>
    public string? FunctionOf(int map, string thing) =>
        FieldOf(map) is { } field ? functions.GetValueOrDefault((field, thing)) : null;

    /// <summary>The maps of field <paramref name="field"/>.</summary>
    public IEnumerable<int> MapsOf(string field) =>
        Index.Where(entry => entry.Field == field && maps.ContainsKey(entry.Map)).Select(entry => entry.Map);

    /// <summary>Reads the index and per-field files under <paramref name="mapsFolder"/>
    /// (<c>data/fields/maps</c>); <paramref name="nav"/> reads field <c>f_a_b</c>'s navmesh, or null when it has none, and
    /// <paramref name="mesh"/> its triangle mesh, when given, for the floor the cells leave out.</summary>
    public static FieldFilesWorld Load(
        string mapsFolder, Func<int, int, WalkGraph?> nav, Func<int, int, NavSourceMesh?>? mesh = null)
    {
        ArgumentNullException.ThrowIfNull(mapsFolder);
        ArgumentNullException.ThrowIfNull(nav);
        using var indexFile = JsonDocument.Parse(File.ReadAllText(Path.Combine(mapsFolder, "index.json")));
        var index = indexFile.RootElement.GetProperty("maps").EnumerateArray().Select(entry => new FieldIndexEntry(
            entry.GetProperty("map").GetInt32(),
            entry.GetProperty("field").ValueKind == JsonValueKind.String ? entry.GetProperty("field").GetString() : null,
            entry.GetProperty("status").GetString() ?? "failed",
            [.. entry.GetProperty("reasons").EnumerateArray().Select(reason => reason.GetString() ?? "")])).ToList();
        var world = new FieldFilesWorld(index);
        foreach (var field in index.Where(entry => entry is { Field: not null, Status: not "failed" }).Select(entry => entry.Field!).Distinct())
        {
            var path = Path.Combine(mapsFolder, field + ".json");
            if (File.Exists(path) && FileNumbers(field) is { } numbers)
            {
                world.Read(path, numbers, nav, mesh);
            }
        }
        world.AddRestMenu();
        world.AddBossDoor();
        return world;
    }

    // The rest menu's way out, at the rest area's arrival, when the files have both maps.
    private void AddRestMenu()
    {
        if (Arrivals(RestLeadsTo).Count <= RestPosition)
        {
            return;
        }
        foreach (var map in MapsOf(RestField).Where(map => Arrivals(map).Count > 0).ToList())
        {
            var at = Arrivals(map)[0];
            maps[map] = maps[map] with
            {
                Things = [.. maps[map].Things,
                    new("rest menu", ThingKind.Menu, at.X, at.Y, at.Z, Leads: Arrivals(RestLeadsTo)[RestPosition])],
            };
        }
    }

    private void AddBossDoor()
    {
        if (Map(RestLeadsTo) is { } map && Arrivals(map.Id).Count > BossPosition)
        {
            maps[map.Id] = map with
            {
                Things = [.. map.Things.Select(thing => thing is { Kind: ThingKind.Door, Id: BossDoor }
                    ? thing with { Lands = Arrivals(map.Id)[BossPosition] } : thing)],
            };
        }
    }

    /// <summary>The file numbers of field <paramref name="field"/> (<c>f_0001_002</c> is 1, 2), or null.</summary>
    public static (int A, int B)? FileNumbers(string field)
    {
        ArgumentNullException.ThrowIfNull(field);
        var parts = field.Split('_');
        return parts is ["f", var a, var b] &&
            int.TryParse(a, NumberStyles.None, CultureInfo.InvariantCulture, out var first) &&
            int.TryParse(b, NumberStyles.None, CultureInfo.InvariantCulture, out var second)
            ? (first, second)
            : null;
    }

    private void Read(string path, (int A, int B) numbers, Func<int, int, WalkGraph?> nav, Func<int, int, NavSourceMesh?>? mesh)
    {
        using var file = JsonDocument.Parse(File.ReadAllText(path));
        if (file.RootElement.GetProperty("format").GetInt32() != Format)
        {
            return;
        }
        var surface = new NavSurface(() => nav(numbers.A, numbers.B), () => mesh?.Invoke(numbers.A, numbers.B));
        foreach (var field in file.RootElement.GetProperty("fields").EnumerateArray())
        {
            var name = field.GetProperty("field").GetString() ?? "";
            var things = new List<PlacedThing>();
            things.AddRange(Array(field, "doors").Select(Door).OfType<PlacedThing>());
            things.AddRange(Array(field, "volumes").Select(Volume).OfType<PlacedThing>());
            things.AddRange(Array(field, "crossings").Select(crossing => Crossing(crossing, Array(field, "maps"))).OfType<PlacedThing>());
            things.AddRange(PairedMoves(field));
            things.AddRange(Array(field, "objects").Select(Person).OfType<PlacedThing>());
            things.AddRange(Array(field, "objects").Select(Gimmick).OfType<PlacedThing>());
            foreach (var volume in Array(field, "volumes"))
            {
                if (Text(volume, "name") is { } volumeName && Text(volume, "function") is { } function)
                {
                    functions[(name, volumeName)] = function;
                }
            }
            var holes = Array(field, "gaps").Select(Hole).OfType<FloorHole>().ToList();
            foreach (var id in Array(field, "maps").Select(map => map.GetInt32()))
            {
                maps[id] = new WorldMap(id, name, numbers.A, numbers.B, [], things, Surface: surface) { Holes = holes };
                arrivals[id] = [.. Array(field, "arrivals").Select(arrival => At(arrival, "at") is { } at
                    ? new Arrival(id, at.X, at.Y, at.Z) : null).OfType<Arrival>()];
                links[id] = [.. Array(field, "gaps")
                    .Where(gap => gap.TryGetProperty("crossable", out var crossable) && crossable.ValueKind == JsonValueKind.True)
                    .Select(gap => (At(gap, "start"), At(gap, "end")))
                    .Where(ends => ends is (not null, not null))
                    .Select(ends => (Place(id, ends.Item1!.Value), Place(id, ends.Item2!.Value)))];
                moves[id] = [.. Array(field, "volumes")
                    .Where(volume => Leads(volume) is null && volume.TryGetProperty("moves", out var to) &&
                        to.ValueKind == JsonValueKind.Number && to.GetInt32() >= 0 && to.GetInt32() < arrivals[id].Count)
                    .Select(volume => (Volume(volume), arrivals[id][volume.GetProperty("moves").GetInt32()]))
                    .Where(move => move.Item1 is not null)
                    .Select(move => (move.Item1!, move.Item2))];
            }
        }
    }

    private static PlacedThing? Door(JsonElement door) =>
        Text(door, "name") is { } name && At(door, "at") is { } at
            ? new PlacedThing(name, ThingKind.Door, at.X, at.Y, at.Z, Leads: Leads(door), Rise: OneFloor)
            : null;

    private static PlacedThing? Volume(JsonElement volume)
    {
        if (Text(volume, "name") is not { } name || At(volume, "at") is not { } at || At(volume, "size") is not { } size)
        {
            return null;
        }
        var turn = volume.TryGetProperty("turn", out var value) && value.ValueKind == JsonValueKind.Number ? value.GetDouble() : 0;
        return new PlacedThing(
            name, ThingKind.Trigger, at.X, at.Y, at.Z, Leads: Leads(volume), Box: new Box(size.X / 2, size.Y / 2, turn),
            Requires: Flag(volume, "requires"), Done: Flag(volume, "done"),
            Rise: Math.Max(size.Z, OneFloor),
            Prompt: volume.TryGetProperty("kind", out var kind) && kind.ValueKind == JsonValueKind.Number && kind.GetInt32() == 2);
    }

    // An action spot of a jump's kind (docs/findings/field-action-spots-join-areas-static.md), or null. Kind 6 jumps
    // once the player is in its box, wherever it lands, on the floor or off it (#2387,
    // docs/findings/field-action-spot-kind-6-jumps-on-entry-static.md).
    private static PlacedThing? Crossing(JsonElement crossing, JsonElement[] maps) =>
        Text(crossing, "name") is { } name && At(crossing, "at") is { } at && At(crossing, "size") is { } size &&
        At(crossing, "land") is { } land && maps.Length > 0 && crossing.GetProperty("kind").GetInt32() is (>= 1 and <= 3) or 6
            ? new PlacedThing(
                name, ThingKind.Crossing, at.X, at.Y, at.Z,
                Box: new Box(size.X / 2, size.Y / 2, crossing.GetProperty("turn").GetDouble()),
                Requires: crossing.GetProperty("kind").GetInt32() == 6 ? null : Flag(crossing, "flag"), Rise: size.Z / 2,
                Lands: new Arrival(maps[0].GetInt32(), land.X, land.Y, land.Z),
                Auto: crossing.GetProperty("kind").GetInt32() == 6,
                JumpsOff: crossing.GetProperty("kind").GetInt32() == 6 &&
                    !(crossing.TryGetProperty("landArea", out var area) && area.ValueKind == JsonValueKind.Number))
            : null;

    // The walk-in volumes that move the player to an arrival in another area, with one back (#2438): each a crossing
    // the player takes once in its box, on its floor, as a jump on entry (kind 6) is, landing at the arrival.
    private static IEnumerable<PlacedThing> PairedMoves(JsonElement field)
    {
        var maps = Array(field, "maps");
        if (maps.Length == 0)
        {
            yield break;
        }
        var arrivals = Array(field, "arrivals");
        foreach (var (name, index) in FieldLinks.PairedMoves(field))
        {
            if (Array(field, "volumes").FirstOrDefault(v => Text(v, "name") == name) is { ValueKind: JsonValueKind.Object } volume &&
                Volume(volume) is { } box &&
                arrivals.FirstOrDefault(a => a.TryGetProperty("index", out var i) && i.ValueKind == JsonValueKind.Number &&
                    i.GetInt32() == index) is { ValueKind: JsonValueKind.Object } arrival && At(arrival, "at") is { } land)
            {
                yield return box with
                {
                    Kind = ThingKind.Crossing,
                    Leads = null,
                    Requires = null,
                    Done = null,
                    Prompt = false,
                    Auto = true,
                    Lands = new Arrival(maps[0].GetInt32(), land.X, land.Y, land.Z),
                };
            }
        }
    }

    // The hole in a gap's floor (#1580), or null.
    private static FloorHole? Hole(JsonElement gap) =>
        gap.TryGetProperty("hole", out var hole) && hole.ValueKind == JsonValueKind.Object &&
        At(hole, "from") is { } from && At(hole, "to") is { } to
            ? new FloorHole(from, to)
            : null;

    // A story flag written "0x118b", or null.
    private static int? Flag(JsonElement owner, string name) =>
        Text(owner, name) is ['0', 'x', .. var hex] &&
        int.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var flag)
            ? flag
            : null;

    // A .gmk record (docs/findings/world-model-objects-classified-static.md), which a gimmick script's function of its
    // name runs when the player uses it (docs/findings/story-events-from-scripts-static.md, item 11).
    private static PlacedThing? Gimmick(JsonElement placed) =>
        Text(placed, "source") == ".gmk" && Text(placed, "name") is { } name && At(placed, "at") is { } at
            ? new PlacedThing(name, ThingKind.Gimmick, at.X, at.Y, at.Z, Rise: OneFloor)
            : null;

    private static PlacedThing? Person(JsonElement placed) =>
        Text(placed, "kind") == "npc" && Text(placed, "name") is { } name && At(placed, "at") is { } at
            ? new PlacedThing(name, ThingKind.Person, at.X, at.Y, at.Z, Rise: OneFloor)
            : null;

    // Where a door or volume leads: its destination map and spot, or null.
    private static Arrival? Leads(JsonElement thing) =>
        thing.TryGetProperty("to", out var to) && to.ValueKind == JsonValueKind.Object &&
        to.TryGetProperty("map", out var map) && map.ValueKind == JsonValueKind.Number && At(to, "at") is { } at
            ? new Arrival(map.GetInt32(), at.X, at.Y, at.Z)
            : null;

    private static JsonElement[] Array(JsonElement owner, string name) =>
        owner.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Array ? [.. value.EnumerateArray()] : [];

    private static string? Text(JsonElement owner, string name) =>
        owner.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static Arrival Place(int map, Vector3 at) => new(map, at.X, at.Y, at.Z);

    private static Vector3? At(JsonElement owner, string name) =>
        owner.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Array && value.GetArrayLength() == 3 &&
        value.EnumerateArray().All(part => part.ValueKind == JsonValueKind.Number)
            ? new Vector3(value[0].GetSingle(), value[1].GetSingle(), value[2].GetSingle())
            : null;
}
