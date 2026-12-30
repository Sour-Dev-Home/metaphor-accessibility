using System.Globalization;
using System.Numerics;
using System.Text.Json;

namespace Metaphor.Core.Navigation;

/// <summary>A crossable gap between two walkable areas of a field's <c>.NAV</c> cells: a stair or ramp that the file's
/// triangle mesh holds and its cells leave out. <see cref="Start"/> and <see cref="End"/> are the two cells' centres on
/// either side, in the game's units; it is walked both ways.</summary>
public readonly record struct NavLink(Vector3 Start, Vector3 End);

/// <summary>A door the data places (#1619): where it stands, the MD5 of the label naming where it leads (null for none),
/// the map its script loads (null for none), and its <c>.doortbl</c> row's name, the door script's function (#652).
/// </summary>
public readonly record struct FieldDoor(Vector3 At, string? Label, int? ToMap, string? Name = null);

/// <summary>The decoded links of one field's mesh (#652): its crossable gaps, plus its map ids and placed doors (#1619),
/// from the released fields of the world model, <c>data/fields/maps/</c> (#1624, #1869, game build 548ddc95, Steam
/// build 18330018; docs/findings/field-geometry-chapter1-static.md, docs/findings/world-model-static.md). A gap counts
/// when the mesh has a walkable surface along it and no wall (<c>"crossable": true</c>). A gap whose ends land on no walkable cell of the loaded <c>.NAV</c> is left out;
/// whether another game build moves the ends onto other cells isn't checked [NEEDS VERIFICATION on a new build].
/// </summary>
public sealed class FieldLinks
{
    /// <summary>What the embedded fields' names start with: one resource per released field of the world model
    /// (<c>data/fields/maps/</c>, #1869), as <c>data/fields/released-fields.txt</c> lists them.</summary>
    public const string ResourcePrefix = "Metaphor.Core.fields.";

    /// <summary>As <see cref="ResourcePrefix"/>, for the fields shipped for their action crossings (#2054) or
    /// holes (#1580) alone, as <c>Metaphor.Core.csproj</c> lists them. Their gaps and doors are read by nothing but
    /// <see cref="ForCrossings"/>'s callers.</summary>
    public const string CrossingsPrefix = "Metaphor.Core.crossings.";

    private static readonly Lazy<IReadOnlyDictionary<string, FieldLinks>> Shipped = new(() => Embedded(ResourcePrefix));

    private static readonly Lazy<IReadOnlyDictionary<string, FieldLinks>> ShippedForCrossings = new(() => Embedded(CrossingsPrefix));

    private static Dictionary<string, FieldLinks> Embedded(string prefix)
    {
        var assembly = typeof(FieldLinks).Assembly;
        var fields = new Dictionary<string, FieldLinks>(StringComparer.Ordinal);
        foreach (var resource in assembly.GetManifestResourceNames()
            .Where(n => n.StartsWith(prefix, StringComparison.Ordinal)).Order(StringComparer.Ordinal))
        {
            using var stream = assembly.GetManifestResourceStream(resource);
            if (stream is null)
            {
                continue;
            }
            foreach (var (name, links) in Parse(stream))
            {
                fields[name] = links;
            }
        }
        return fields;
    }

    private FieldLinks(
        IReadOnlyList<NavLink> gaps, IReadOnlyList<NavLink> holes, IReadOnlyList<int> maps,
        IReadOnlyList<FieldDoor> doors, IReadOnlyList<ActionCrossing> crossings, IReadOnlyList<ActionCrossing> ladders,
        IReadOnlyList<GroundBox> jumpOffs, IReadOnlyList<ActionCrossing> moves,
        IReadOnlyDictionary<string, int> mapByLabel)
    {
        MapByLabel = mapByLabel;
        Moves = moves;
        JumpOffs = jumpOffs;
        Crossings = crossings;
        Ladders = ladders;
        Gaps = gaps;
        Holes = holes;
        Maps = maps;
        Doors = doors;
    }

    /// <summary>The volumes of the jumps on entry that land on no walkable area (kind 6 without a <c>landArea</c>: map
    /// 223's <c>o_j</c> spots, #2394), each as a box on the ground: the game jumps the player off the ledge once inside, so
    /// a route keeps out (<see cref="JumpOffGraphs"/>). Game build 548ddc95
    /// (docs/findings/field-action-spot-kind-6-jumps-on-entry-static.md).</summary>
    public IReadOnlyList<GroundBox> JumpOffs { get; }

    /// <summary>The crossable gaps.</summary>
    public IReadOnlyList<NavLink> Gaps { get; }

    /// <summary>The gaps whose floor is whole but for one narrow, level hole (<c>"hole"</c>, #1580): map 169's stair ends
    /// 50 units short of the upper floor (docs/findings/map-169-lift-changes-maps-static.md). Kept apart from
    /// <see cref="Gaps"/>, since that the game lets the player walk over one is [NEEDS VERIFICATION]: only a route nothing
    /// else finds may use them.</summary>
    public IReadOnlyList<NavLink> Holes { get; }

    /// <summary>The map ids that load this field.</summary>
    public IReadOnlyList<int> Maps { get; }

    /// <summary>The doors with a position (docs/findings/field-door-positions-static.md); a door the data couldn't place
    /// is left out.</summary>
    public IReadOnlyList<FieldDoor> Doors { get; }

    /// <summary>The map each labelled door's script loads, by the door's label (32 upper-case hex digits), the doors the
    /// data couldn't place included (#2526); a label whose doors load different maps is left out.</summary>
    public IReadOnlyDictionary<string, int> MapByLabel { get; }

    /// <summary>The game's action spots that jump from one spot to another (#2054).</summary>
    public IReadOnlyList<ActionCrossing> Crossings { get; }

    /// <summary>The ladders whose table row is on and whose two ends are placed (#2224), each as two crossings of
    /// <see cref="CrossingKind.Ladder"/>, bottom to top and back, with the flag it waits for and the one that shuts it
    /// (docs/findings/ladders-join-the-warship-decks-static.md: maps 215 and 217's decks). Kept apart from
    /// <see cref="Crossings"/>, which the drop callouts and ledges read.</summary>
    public IReadOnlyList<ActionCrossing> Ladders { get; }

    /// <summary>The walk-in volumes that move the player to an arrival of the field's own map in another area, each with
    /// one back (<see cref="PairedMoves"/>, #2438), as crossings of <see cref="CrossingKind.Move"/> from the volume's
    /// centre to the arrival, reaching half the volume's narrower side. Kept apart from <see cref="Crossings"/>, as
    /// <see cref="Ladders"/> are.</summary>
    public IReadOnlyList<ActionCrossing> Moves { get; }

    /// <summary>Every story flag a shipped action crossing or ladder waits for or is shut by (#2054, #2224), each once.
    /// </summary>
    public static IReadOnlyList<int> CrossingFlags =>
        [.. Shipped.Value.Values.Concat(ShippedForCrossings.Value.Values)
            .SelectMany(links => links.Crossings.Concat(links.Ladders)).SelectMany(crossing => new[] { crossing.Flag, crossing.Shut })
            .OfType<int>().Distinct().Order()];

    /// <summary>The shipped links of file <c>f_AAAA_BBB</c> with its action crossings (#2054), for a route that nothing
    /// else finds: those of <see cref="For"/>, or of a field shipped for its crossings alone; null for any other.</summary>
    public static FieldLinks? ForCrossings(int a, int b) =>
        For(a, b) ?? (ShippedForCrossings.Value.TryGetValue(Name(a, b), out var links) ? links : null);

    /// <summary>The shipped links of file <c>f_AAAA_BBB</c>, or null for a field the data doesn't cover (its routes use
    /// the cells alone). The data is read on the first call.</summary>
    public static FieldLinks? For(int a, int b) =>
        Shipped.Value.TryGetValue(Name(a, b), out var links) ? links : null;

    /// <summary>The shipped links of the field map <paramref name="map"/> loads, or null for one the data doesn't cover.
    /// </summary>
    public static FieldLinks? ForMap(int map) => Shipped.Value.Values.FirstOrDefault(f => f.Maps.Contains(map));

    /// <summary>The door standing within <paramref name="within"/> units of <paramref name="at"/>, the nearest when
    /// several do, or null.</summary>
    public FieldDoor? DoorAt(Vector3 at, float within) => Doors
        .Where(d => Vector3.Distance(d.At, at) <= within)
        .OrderBy(d => Vector3.Distance(d.At, at))
        .Select(d => (FieldDoor?)d)
        .FirstOrDefault();

    /// <summary>Each field of a geometry file (as <c>data/fields/</c>), by its file name (<c>f_0150_002</c>). A gap
    /// whose ends aren't three finite numbers each is left out.</summary>
    public static IReadOnlyDictionary<string, FieldLinks> Parse(Stream json)
    {
        ArgumentNullException.ThrowIfNull(json);
        using var document = JsonDocument.Parse(json);
        var fields = new Dictionary<string, FieldLinks>(StringComparer.Ordinal);
        if (!document.RootElement.TryGetProperty("fields", out var list) || list.ValueKind != JsonValueKind.Array)
        {
            return fields;
        }
        foreach (var field in list.EnumerateArray())
        {
            if (field.ValueKind != JsonValueKind.Object ||
                !field.TryGetProperty("field", out var name) || name.ValueKind != JsonValueKind.String)
            {
                continue;
            }
            var gaps = new List<NavLink>();
            var holes = new List<NavLink>();
            if (field.TryGetProperty("gaps", out var rows) && rows.ValueKind == JsonValueKind.Array)
            {
                foreach (var gap in rows.EnumerateArray())
                {
                    if (gap.ValueKind != JsonValueKind.Object ||
                        Point(gap, "start") is not { } start || Point(gap, "end") is not { } end)
                    {
                        continue;
                    }
                    if (gap.TryGetProperty("crossable", out var crossable) && crossable.ValueKind == JsonValueKind.True)
                    {
                        gaps.Add(new(start, end));
                    }
                    else if (gap.TryGetProperty("hole", out var hole) && hole.ValueKind == JsonValueKind.Object)
                    {
                        holes.Add(new(start, end));
                    }
                }
            }
            fields[name.GetString()!] = new(
                gaps, holes, Ints(field, "maps"), DoorsOf(field), CrossingsOf(field), LaddersOf(field), JumpOffsOf(field),
                MovesOf(field), MapByLabelOf(field));
        }
        return fields;
    }

    private static List<int> Ints(JsonElement row, string property)
    {
        var ints = new List<int>();
        if (row.TryGetProperty(property, out var list) && list.ValueKind == JsonValueKind.Array)
        {
            ints.AddRange(list.EnumerateArray()
                .Where(v => v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out _))
                .Select(v => v.GetInt32()));
        }
        return ints;
    }

    // Doors with an "at"; a label of anything but 32 hex digits, a "to" without an int "map" and a name that isn't a
    // string read as none.
    private static List<FieldDoor> DoorsOf(JsonElement field)
    {
        var doors = new List<FieldDoor>();
        if (!field.TryGetProperty("doors", out var rows) || rows.ValueKind != JsonValueKind.Array)
        {
            return doors;
        }
        foreach (var door in rows.EnumerateArray())
        {
            if (door.ValueKind != JsonValueKind.Object || Point(door, "at") is not { } at)
            {
                continue;
            }
            var name = door.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString() : null;
            doors.Add(new(at, LabelOf(door), ToMapOf(door), name));
        }
        return doors;
    }

    private static string? LabelOf(JsonElement door) =>
        door.TryGetProperty("label", out var l) && l.ValueKind == JsonValueKind.String &&
        l.GetString() is { Length: 32 } hex && hex.All(char.IsAsciiHexDigit) ? hex.ToUpperInvariant() : null;

    private static int? ToMapOf(JsonElement door) =>
        door.TryGetProperty("to", out var t) && t.ValueKind == JsonValueKind.Object &&
        t.TryGetProperty("map", out var m) && m.ValueKind == JsonValueKind.Number && m.TryGetInt32(out var map)
            ? map : null;

    private static Dictionary<string, int> MapByLabelOf(JsonElement field) =>
        !field.TryGetProperty("doors", out var rows) || rows.ValueKind != JsonValueKind.Array
            ? new(StringComparer.Ordinal)
            : rows.EnumerateArray().Where(door => door.ValueKind == JsonValueKind.Object)
                .Select(door => (Label: LabelOf(door), To: ToMapOf(door)))
                .Where(door => door.Label is not null && door.To is not null)
                .GroupBy(door => door.Label!, door => door.To!.Value, StringComparer.Ordinal)
                .Where(maps => maps.Distinct().Count() == 1)
                .ToDictionary(maps => maps.Key, maps => maps.First(), StringComparer.Ordinal);

    // Crossings of a jump's kind (7 isn't decoded) with a spot, a landing and a size; one whose flag isn't null or "0x" and hex is left
    // out, since it waits for something unknown. A jump on entry (kind 6) counts only when it lands on a walkable area: map
    // 223's o_j spots land on none, beside its death volumes (docs/findings/field-action-spot-kind-6-jumps-on-entry-static.md).
    private static List<ActionCrossing> CrossingsOf(JsonElement field)
    {
        var crossings = new List<ActionCrossing>();
        if (!field.TryGetProperty("crossings", out var rows) || rows.ValueKind != JsonValueKind.Array)
        {
            return crossings;
        }
        foreach (var row in rows.EnumerateArray())
        {
            if (row.ValueKind == JsonValueKind.Object &&
                row.TryGetProperty("kind", out var k) && k.ValueKind == JsonValueKind.Number && k.TryGetInt32(out var kind) &&
                ((CrossingKind)kind is CrossingKind.JumpUp or CrossingKind.JumpDown or CrossingKind.DashJump ||
                    ((CrossingKind)kind == CrossingKind.AutoJump && LandsOnArea(row))) && Flag(row) is (true, var flag) &&
                Point(row, "at") is { } at && Point(row, "land") is { } land && Point(row, "size") is { } size)
            {
                // The game tests no flag for a jump on entry.
                crossings.Add(new(at, land, Math.Min(size.X, size.Y) / 2, (CrossingKind)kind == CrossingKind.AutoJump ? null : flag,
                    (CrossingKind)kind));
            }
        }
        return crossings;
    }

    // A kind 6 volume with no landing area, as the box the game tests the player against: size's first two numbers are the
    // ground extents (as the walk tool's Box), its third the height, the spot's height the middle.
    private static List<GroundBox> JumpOffsOf(JsonElement field)
    {
        var boxes = new List<GroundBox>();
        if (!field.TryGetProperty("crossings", out var rows) || rows.ValueKind != JsonValueKind.Array)
        {
            return boxes;
        }
        foreach (var row in rows.EnumerateArray())
        {
            if (row.ValueKind == JsonValueKind.Object &&
                row.TryGetProperty("kind", out var k) && k.ValueKind == JsonValueKind.Number && k.TryGetInt32(out var kind) &&
                (CrossingKind)kind == CrossingKind.AutoJump && !LandsOnArea(row) &&
                Point(row, "at") is { } at && Point(row, "size") is { } size)
            {
                var turn = row.TryGetProperty("turn", out var t) && t.ValueKind == JsonValueKind.Number ? t.GetSingle() : 0;
                boxes.Add(new(new(at.X, at.Z), new(size.X / 2, size.Y / 2), turn, at.Y, size.Z / 2));
            }
        }
        return boxes;
    }

    /// <summary>How near where a move sets the player down the volume back must stand, in game units: on the six side
    /// dungeon floors whose stairs and warps the data holds, each arrival is 100 to 286 units from the volume that leads
    /// back (data/fields/maps/, game build 548ddc95). Ours, with room to spare.</summary>
    public const float BackWithin = 500;

    /// <summary>The volumes of a field (as <c>data/fields/maps/</c>) that a route may take to move within its map
    /// (#2438), each with the arrival it moves the player to: walked into (<c>"kind": 1</c>), moving the player
    /// (<c>"moves"</c>) to an arrival in another area than the volume's, beside which (<see cref="BackWithin"/>) another
    /// such volume moves them back to the first one's area. The side dungeons' stairs and warps come in such pairs, by
    /// game build 548ddc95 (docs/findings/optional-side-dungeons-static.md); a death plane, a push-back stop or a one-off
    /// scene has none back (docs/findings/chapter3-story-steps-static.md), and a prompt volume (kind 2) needs a press,
    /// so none of them is taken.</summary>
    public static IReadOnlyList<(string Volume, int Arrival)> PairedMoves(JsonElement field)
    {
        var arrivals = new Dictionary<int, (int Area, Vector3 At)>();
        if (field.TryGetProperty("arrivals", out var rows) && rows.ValueKind == JsonValueKind.Array)
        {
            foreach (var arrival in rows.EnumerateArray())
            {
                if (Int(arrival, "index") is { } index && Int(arrival, "area") is { } area && Point(arrival, "at") is { } at)
                {
                    arrivals.TryAdd(index, (area, at));
                }
            }
        }
        var moves = new List<(string Volume, int Arrival, int From, int To, Vector3 At, Vector3 Land)>();
        if (field.TryGetProperty("volumes", out var volumes) && volumes.ValueKind == JsonValueKind.Array)
        {
            foreach (var volume in volumes.EnumerateArray())
            {
                if (volume.TryGetProperty("name", out var name) && name.ValueKind == JsonValueKind.String &&
                    Int(volume, "kind") == 1 && Int(volume, "moves") is { } to && arrivals.TryGetValue(to, out var lands) &&
                    Int(volume, "area") is { } from && from != lands.Area && Point(volume, "at") is { } at)
                {
                    moves.Add((name.GetString()!, to, from, lands.Area, at, lands.At));
                }
            }
        }
        return [.. moves.Where(m => moves.Any(back => (back.From, back.To) == (m.To, m.From) &&
            Vector3.Distance(back.At, m.Land) <= BackWithin)).Select(m => (m.Volume, m.Arrival))];
    }

    // The paired moves as crossings, each waiting for its volume's story flag ("requires": map 333's warps, 0x3343); a
    // volume or an arrival without a position or a size is left out.
    private static List<ActionCrossing> MovesOf(JsonElement field)
    {
        var paired = PairedMoves(field);
        var crossings = new List<ActionCrossing>();
        if (paired.Count == 0)
        {
            return crossings;
        }
        var arrivals = field.GetProperty("arrivals").EnumerateArray().Where(a => Int(a, "index") is not null)
            .GroupBy(a => Int(a, "index")!.Value).ToDictionary(g => g.Key, g => g.First());
        foreach (var volume in field.GetProperty("volumes").EnumerateArray())
        {
            if (volume.TryGetProperty("name", out var name) && name.ValueKind == JsonValueKind.String &&
                paired.FirstOrDefault(p => p.Volume == name.GetString()) is { Volume: not null } move &&
                Point(volume, "at") is { } at && Point(volume, "size") is { } size &&
                Point(arrivals[move.Arrival], "at") is { } land)
            {
                crossings.Add(new(at, land, Math.Min(size.X, size.Y) / 2, Flag(volume, "requires").Flag, CrossingKind.Move));
            }
        }
        return crossings;
    }

    private static int? Int(JsonElement row, string property) =>
        row.ValueKind == JsonValueKind.Object && row.TryGetProperty(property, out var value) &&
        value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var n) ? n : null;

    private static bool LandsOnArea(JsonElement row) =>
        row.TryGetProperty("landArea", out var area) && area.ValueKind == JsonValueKind.Number;

    /// <summary>How far across the ground from a ladder's end its volume reaches: <c>fldGmcLadder::vf7</c> builds each
    /// end's volume 150 units each way (game build 548ddc95, docs/findings/ladders-join-the-warship-decks-static.md).
    /// </summary>
    public const float LadderReach = 150;

    // Ladders that are on ("on": true) with a bottom and a top, both ways; one whose flags aren't null or "0x" and hex is
    // left out, as a crossing's is.
    private static List<ActionCrossing> LaddersOf(JsonElement field)
    {
        var ladders = new List<ActionCrossing>();
        if (!field.TryGetProperty("ladders", out var rows) || rows.ValueKind != JsonValueKind.Array)
        {
            return ladders;
        }
        foreach (var row in rows.EnumerateArray())
        {
            if (row.ValueKind == JsonValueKind.Object &&
                row.TryGetProperty("on", out var on) && on.ValueKind == JsonValueKind.True &&
                Flag(row) is (true, var flag) && Flag(row, "until") is (true, var shut) &&
                Point(row, "bottom") is { } bottom && Point(row, "top") is { } top)
            {
                ladders.Add(new(bottom, top, LadderReach, flag, CrossingKind.Ladder, shut));
                ladders.Add(new(top, bottom, LadderReach, flag, CrossingKind.Ladder, shut));
            }
        }
        return ladders;
    }

    private static (bool Known, int? Flag) Flag(JsonElement row, string property = "flag") =>
        !row.TryGetProperty(property, out var value) ? (false, null)
        : value.ValueKind == JsonValueKind.Null ? (true, null)
        : value.ValueKind == JsonValueKind.String && value.GetString() is ['0', 'x', .. var hex] &&
            int.TryParse(hex, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var flag) ? (true, flag)
        : (false, null);

    private static string Name(int a, int b) => string.Create(CultureInfo.InvariantCulture, $"f_{a:D4}_{b:D3}");

    private static Vector3? Point(JsonElement row, string property)
    {
        if (!row.TryGetProperty(property, out var value) || value.ValueKind != JsonValueKind.Array ||
            value.GetArrayLength() != 3)
        {
            return null;
        }
        var xyz = new float[3];
        for (var i = 0; i < 3; i++)
        {
            if (value[i].ValueKind != JsonValueKind.Number || !value[i].TryGetSingle(out xyz[i]) ||
                !float.IsFinite(xyz[i]))
            {
                return null;
            }
        }
        return new(xyz[0], xyz[1], xyz[2]);
    }
}
