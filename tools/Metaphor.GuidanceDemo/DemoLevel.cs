using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using Metaphor.Core.Navigation;
using Metaphor.Features.Field;

namespace Metaphor.GuidanceDemo;

/// <summary>A thing a made-up level guides to (#2408): its id for the API, and the field unit the beacon takes.</summary>
/// <param name="Id">The level's own id for it.</param>
/// <param name="Unit">The unit, as the nearby list would read it in the game.</param>
public sealed record DemoThing(string Id, FieldUnit Unit);

/// <summary>A level for the guidance demo (#2408), read from JSON: walkable floors drawn as rows of cells
/// (<c>.</c> walkable, anything else not), the world model's own shape for its doors, crossings and ladders
/// (<c>world</c>, as <c>data/fields/maps/</c>, read by <see cref="FieldLinks.Parse"/>), and the things to guide to.
/// The floors become a <c>.NAV</c> file the mod's reader parses, so routes run on the real walk graph. A level is made
/// up, or traced from a real map by <c>tools/Metaphor.FieldGeometry --demo-levels</c>.</summary>
public sealed class DemoLevel
{
    /// <summary>The widest or deepest a level is, in cells: a layer's size is a byte.</summary>
    public const int MaxCells = 255;

    // The made-up agent: its height (also how far below or above a position a cell is looked for), radius and climb,
    // and the height of one floor step, in world units.
    private const float AgentHeight = 180;
    private const float AgentRadius = 30;
    private const float Climb = 40;
    private const float CellHeight = 10;

    private DemoLevel(
        int map, int fileA, int fileB, WalkGraph graph, FieldLinks links, IReadOnlyList<DemoThing> things,
        FieldPose start)
    {
        Map = map;
        FileA = fileA;
        FileB = fileB;
        Graph = graph;
        Links = links;
        Things = things;
        Start = start;
    }

    /// <summary>The level's map id.</summary>
    public int Map { get; }

    /// <summary>The first number of its field's file name (<c>f_&lt;a&gt;_&lt;b&gt;</c>).</summary>
    public int FileA { get; }

    /// <summary>The second number of its field's file name.</summary>
    public int FileB { get; }

    /// <summary>Its floors' walk graph, as the mod reads a map's <c>.NAV</c> file.</summary>
    public WalkGraph Graph { get; }

    /// <summary>Its field in the world model: doors, crossings, ladders and jump-off spots.</summary>
    public FieldLinks Links { get; }

    /// <summary>What can be guided to.</summary>
    public IReadOnlyList<DemoThing> Things { get; }

    /// <summary>Where the visitor starts, and the way they face.</summary>
    public FieldPose Start { get; }

    /// <summary>The thing with <paramref name="id"/>, or null.</summary>
    public DemoThing? Thing(string id) => Things.FirstOrDefault(t => t.Id == id);

    /// <summary>The level in <paramref name="json"/>. Throws <see cref="FormatException"/> naming what is wrong.</summary>
    public static DemoLevel Parse(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var map = Required(root, "map").GetInt32();
        var origin = Point(Required(root, "origin"), "origin");
        var cellSize = Required(root, "cellSize").GetSingle();
        if (!(cellSize > 0) || !float.IsFinite(cellSize))
        {
            throw new FormatException("cellSize must be a positive number");
        }
        var (floors, width, depth) = FloorsOf(Required(root, "floors"));
        var climb = root.TryGetProperty("climb", out var c) && c.ValueKind == JsonValueKind.Number ? c.GetSingle() : Climb;
        if (!(climb > CellHeight) || !float.IsFinite(climb))
        {
            throw new FormatException($"climb must be a number over {CellHeight}");
        }
        var bytes = NavFileWriter.Write(floors, width, depth, origin, cellSize, CellHeight, AgentHeight, AgentRadius, climb);
        var file = NavMeshFile.Parse(bytes) ?? throw new FormatException("the floors made no .NAV file the reader takes");
        var world = Required(root, "world");
        using var worldJson = new MemoryStream(Encoding.UTF8.GetBytes(world.GetRawText()));
        var fields = FieldLinks.Parse(worldJson);
        if (fields.Count != 1)
        {
            throw new FormatException("world must hold exactly one field");
        }
        var (name, links) = fields.Single();
        if (!TryFileNumbers(name, out var a, out var b))
        {
            throw new FormatException("the field's name must be f_<4 digits>_<3 digits>");
        }
        var start = Required(root, "start");
        var at = Point(Required(start, "at"), "start.at");
        var pose = new FieldPose(at.X, at.Y, at.Z, Required(start, "heading").GetDouble());
        return new(map, a, b, new WalkGraph(file), links, ThingsOf(Required(root, "things")), pose);
    }

    private static (List<(float Height, bool[,] Cells)> Floors, int Width, int Depth) FloorsOf(JsonElement list)
    {
        var rowsOf = list.EnumerateArray()
            .Select(f => (Height: Required(f, "height").GetSingle(),
                Rows: Required(f, "rows").EnumerateArray().Select(r => r.GetString() ?? "").ToList()))
            .ToList();
        if (rowsOf.Count == 0)
        {
            throw new FormatException("floors is empty");
        }
        var width = rowsOf.Max(f => f.Rows.Count == 0 ? 0 : f.Rows.Max(r => r.Length));
        var depth = rowsOf.Max(f => f.Rows.Count);
        if (width is < 1 or > MaxCells || depth is < 1 or > MaxCells)
        {
            throw new FormatException($"a level is 1 to {MaxCells} cells each way");
        }
        var floors = new List<(float, bool[,])>();
        foreach (var (height, rows) in rowsOf)
        {
            var cells = new bool[width, depth];
            for (var z = 0; z < rows.Count; z++)
            {
                for (var x = 0; x < rows[z].Length; x++)
                {
                    cells[x, z] = rows[z][x] == '.';
                }
            }
            floors.Add((height, cells));
        }
        return (floors, width, depth);
    }

    private static List<DemoThing> ThingsOf(JsonElement list)
    {
        var things = new List<DemoThing>();
        foreach (var row in list.EnumerateArray())
        {
            var id = Required(row, "id").GetString() ?? throw new FormatException("a thing's id must be a string");
            var kindText = Required(row, "kind").GetString();
            if (!Enum.TryParse<FieldKind>(kindText, ignoreCase: true, out var kind) || !Enum.IsDefined(kind))
            {
                throw new FormatException($"thing {id}: unknown kind {kindText}");
            }
            var at = Point(Required(row, "at"), $"thing {id}");
            var name = row.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString() : null;
            things.Add(new(id, new FieldUnit(kind, at.X, at.Y, at.Z, name, Id: id)));
        }
        if (things.Select(t => t.Id).Distinct(StringComparer.Ordinal).Count() != things.Count)
        {
            throw new FormatException("two things share an id");
        }
        return things;
    }

    private static bool TryFileNumbers(string name, out int a, out int b)
    {
        (a, b) = (0, 0);
        return name.Length == 10 && name.StartsWith("f_", StringComparison.Ordinal) && name[6] == '_' &&
            int.TryParse(name.AsSpan(2, 4), NumberStyles.None, CultureInfo.InvariantCulture, out a) &&
            int.TryParse(name.AsSpan(7, 3), NumberStyles.None, CultureInfo.InvariantCulture, out b);
    }

    private static JsonElement Required(JsonElement row, string property) =>
        row.ValueKind == JsonValueKind.Object && row.TryGetProperty(property, out var value) &&
            value.ValueKind != JsonValueKind.Null
            ? value
            : throw new FormatException($"missing {property}");

    private static Vector3 Point(JsonElement value, string what)
    {
        if (value.ValueKind != JsonValueKind.Array || value.GetArrayLength() != 3 ||
            value.EnumerateArray().Any(v => v.ValueKind != JsonValueKind.Number))
        {
            throw new FormatException($"{what} must be three numbers");
        }
        return new(value[0].GetSingle(), value[1].GetSingle(), value[2].GetSingle());
    }
}
