using System.Globalization;
using System.Numerics;
using Metaphor.Core.Navigation;

namespace Metaphor.FieldGeometry;

/// <summary>A model placed in a field: its <c>.COL</c> folder and number, position, turn and scale.</summary>
public readonly record struct ColPlacement(int Folder, int Model, Vector3 At, Quaternion Turn, Vector3 Scale)
{
    /// <summary>The model's file name without its extension, such as <c>o_0004_788_00</c>.</summary>
    public string Name => string.Create(CultureInfo.InvariantCulture, $"o_{Folder:D4}_{Model:D3}_00");

    /// <summary>The archive path of the model's <c>.COL</c> file.</summary>
    public string Path => $"COMMON/model/field/collision/{Name}.COL";

    /// <summary>World units in one of a <c>.COL</c> vertex's: the meshes are in metres, the world in hundredths
    /// (116,974 of map 151's 117,217 triangles match its <c>.NAV</c> source mesh at this,
    /// docs/findings/field-col-meshes-static.md).
    /// </summary>
    public const float WorldPerMeshUnit = 100;

    /// <summary>A model-space point in the world: in world units, scaled, turned, moved.</summary>
    public Vector3 Place(Vector3 local) => Vector3.Transform(local * WorldPerMeshUnit * Scale, Turn) + At;
}

/// <summary>Walk cells counted against a field's meshes (<see cref="CollisionRun.Count"/>).</summary>
public readonly record struct CollisionCounts(long Walkable, long OnMesh, long Within, long Inside)
{
    /// <summary>The counts added.</summary>
    public static CollisionCounts operator +(CollisionCounts a, CollisionCounts b) =>
        new(a.Walkable + b.Walkable, a.OnMesh + b.OnMesh, a.Within + b.Within, a.Inside + b.Inside);

    /// <summary>The four counts, space separated.</summary>
    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"{Walkable} {OnMesh} {Within} {Inside}");
}

/// <summary>A floor point of a field to report the nearest collision at.</summary>
public readonly record struct ColSpot(string Field, Vector3 At);

/// <summary>The <c>--collision</c> stage (#2461 step 1): for every released field, the <c>.COL</c> meshes of its placed
/// models, and how much of the <c>.NAV</c>'s walkable ground they hold and crowd. It prints counts only and writes
/// nothing (docs/findings/field-col-meshes-static.md). On game build 548ddc95… (Steam build 18330018).</summary>
public static class CollisionRun
{
    /// <summary>How many of the models with the most crowded cells are printed.</summary>
    public const int TopModels = 25;

    /// <summary>The usage line.</summary>
    public const string Usage =
        "usage: field-geometry --collision <cpk> [--spot <field> <x> <y> <z>]..., from the repository root";

    /// <summary>The <c>--spot</c> arguments after the archive, or null when they don't parse.</summary>
    public static IReadOnlyList<ColSpot>? Spots(IReadOnlyList<string> args)
    {
        ArgumentNullException.ThrowIfNull(args);
        var spots = new List<ColSpot>();
        for (var i = 0; i < args.Count; i += 5)
        {
            if (i + 5 > args.Count || args[i] != "--spot" || Number(args[i + 2]) is not { } x ||
                Number(args[i + 3]) is not { } y || Number(args[i + 4]) is not { } z)
            {
                return null;
            }
            spots.Add(new(args[i + 1], new(x, y, z)));
        }
        return spots;
    }

    /// <summary>Every model field <c>f_&lt;a&gt;_&lt;b&gt;</c> places: its <c>.obj</c> records (tilted ones left out,
    /// as the order of their turns is [NEEDS VERIFICATION]) and the <c>obj</c> entries of its scene layout and the
    /// prefabs it places (a turned or scaled prefab is left out). <paramref name="skipped"/> counts those left out.
    /// </summary>
    public static IReadOnlyList<ColPlacement> Placements(int a, int b, Func<string, byte[]?> read, out int skipped)
    {
        ArgumentNullException.ThrowIfNull(read);
        var placed = new List<ColPlacement>();
        var left = 0;
        if (read(InteractablesBuilder.ObjectPath(a, b)) is { } obj && LayoutRecords.Parse(obj, "OBJ") is { } records)
        {
            foreach (var r in records)
            {
                if (MathF.Abs(r.Rotation.X % 360) > 0.5f || MathF.Abs(r.Rotation.Z % 360) > 0.5f)
                {
                    left++;
                    continue;
                }
                placed.Add(new(r.Raw & 0xffff, (r.Raw >>> 16) & 0xffff, r.Position,
                    Quaternion.CreateFromAxisAngle(Vector3.UnitY, r.Rotation.Y * (MathF.PI / 180)), r.Scale));
            }
        }
        Walk(DoorPlaces.SceneOf(a, b, read), Vector3.Zero, 0);
        skipped = left;
        return placed;

        void Walk(string path, Vector3 offset, int depth)
        {
            if (depth > DoorPlaces.MaxDepth || read(path) is not { } bytes || LayoutScene.Parse(bytes) is not { } scene)
            {
                return;
            }
            if (!scene.Placed)
            {
                left += scene.Entries.Count;
                return;
            }
            placed.AddRange(scene.Entries.Select(e =>
                new ColPlacement(e.Kind, e.Model, e.At + offset, e.Rotation, e.Scale)));
            foreach (var prefab in scene.Prefabs)
            {
                if (prefab.Name.Length == 0 || prefab.Name.Contains('/', StringComparison.Ordinal))
                {
                    continue;
                }
                if (prefab.Offset is { } shift)
                {
                    Walk(DoorPlaces.PrefabPath(prefab.Name), offset + shift, depth + 1);
                }
                else
                {
                    left++;
                }
            }
        }
    }

    /// <summary>The world triangles of <paramref name="meshes"/> placed by <paramref name="placement"/>.</summary>
    public static IEnumerable<ColTriangle> Triangles(ColPlacement placement, IReadOnlyList<ColMesh> meshes)
    {
        ArgumentNullException.ThrowIfNull(meshes);
        foreach (var mesh in meshes)
        {
            var at = mesh.Vertices.Select(placement.Place).ToArray();
            for (var i = 0; i + 2 < mesh.Indices.Count; i += 3)
            {
                yield return new(at[mesh.Indices[i]], at[mesh.Indices[i + 1]], at[mesh.Indices[i + 2]],
                    placement.Name, mesh.Group, mesh.Tag);
            }
        }
    }

    /// <summary>Prints each released field's counts and each spot's nearest steep triangle; 0 done, 1 the released
    /// list is missing.</summary>
    public static int Run(Func<string, byte[]?> read, string root, IReadOnlyList<ColSpot> spots, TextWriter output,
        TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(read);
        ArgumentNullException.ThrowIfNull(spots);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);
        var released = Path.Combine(root, "data", "fields", "released-fields.txt");
        if (!File.Exists(released))
        {
            error.WriteLine($"no data/fields/released-fields.txt under {root}");
            return 1;
        }
        var models = new Dictionary<string, IReadOnlyList<ColMesh>?>(StringComparer.Ordinal);
        var total = new CollisionCounts(0, 0, 0, 0);
        var byModel = new Dictionary<string, long>(StringComparer.Ordinal);
        var (fields, withMeshes, unreadable) = (0, 0, new HashSet<string>(StringComparer.Ordinal));
        output.WriteLine("field placed with-col triangles triangles-with-tag-bit-2 nav-source skipped walkable on-mesh within-radius within-radius-less-a-cell");
        foreach (var field in File.ReadLines(released).Select(l => l.Trim()).Where(l => l.Length == 10))
        {
            if (!int.TryParse(field.AsSpan(2, 4), CultureInfo.InvariantCulture, out var a) ||
                !int.TryParse(field.AsSpan(7, 3), CultureInfo.InvariantCulture, out var b) ||
                read(FieldGeometryBuilder.NavPath(a, b)) is not { } nav || NavMeshFile.Parse(nav) is not { } file)
            {
                continue;
            }
            var placed = Placements(a, b, read, out var skipped);
            var triangles = new List<ColTriangle>();
            var withCol = 0;
            foreach (var placement in placed)
            {
                if (!models.TryGetValue(placement.Path, out var meshes))
                {
                    var bytes = read(placement.Path);
                    models[placement.Path] = meshes = bytes is null ? null : ColFile.Parse(bytes);
                    if (bytes is not null && meshes is null)
                    {
                        unreadable.Add(placement.Name);
                    }
                }
                if (meshes is null)
                {
                    continue;
                }
                withCol++;
                triangles.AddRange(Triangles(placement, meshes));
            }
            var ground = new CollisionGround(triangles, file.WalkableRadius);
            var graph = new WalkGraph(file);
            var counts = Count(Floors(graph), ground, file.WalkableClimb, file.WalkableHeight, file.WalkableRadius,
                file.CellSize, byModel);
            total += counts;
            (fields, withMeshes) = (fields + 1, withMeshes + (withCol > 0 ? 1 : 0));
            output.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"{field} {placed.Count} {withCol} {triangles.Count} {triangles.Count(t => (t.Tag & 2) != 0)} {NavSourceMesh.Parse(nav)?.TriangleCount ?? 0} {skipped} {counts}"));
            foreach (var spot in spots.Where(s => s.Field == field))
            {
                Report(spot, graph, ground, triangles, output);
            }
        }
        output.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"{fields} fields, {withMeshes} with meshes, {unreadable.Count} unreadable .COL; walkable on-mesh within-radius within-radius-less-a-cell: {total}"));
        foreach (var (model, cells) in byModel.OrderByDescending(p => p.Value).ThenBy(p => p.Key, StringComparer.Ordinal)
            .Take(TopModels))
        {
            output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"within-less-a-cell {model} {cells}"));
        }
        output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{byModel.Count} model and tag pairs have such cells"));
        foreach (var name in unreadable.Order(StringComparer.Ordinal))
        {
            output.WriteLine($"unreadable {name}");
        }
        return 0;
    }

    /// <summary>The counts over walk cells' floor points: how many there are, how many the meshes hold the ground of
    /// (within a climb), and how many have a steep mesh in a walker's way within <paramref name="radius"/>, and within
    /// it less one cell; <paramref name="byModel"/> gets each of those last cells under its nearest triangle's model and tag.
    /// </summary>
    public static CollisionCounts Count(IEnumerable<Vector3> floors, CollisionGround ground, float climb, float height,
        float radius, float cellSize, IDictionary<string, long>? byModel = null)
    {
        ArgumentNullException.ThrowIfNull(floors);
        ArgumentNullException.ThrowIfNull(ground);
        var counts = new CollisionCounts(0, 0, 0, 0);
        foreach (var floor in floors)
        {
            var hit = ground.Nearest(floor, climb, height);
            var inside = hit is { } near && near.Distance <= radius - cellSize;
            counts += new CollisionCounts(1, ground.HoldsFloor(floor, climb) ? 1 : 0, hit is null ? 0 : 1, inside ? 1 : 0);
            if (inside && byModel is not null)
            {
                var nearest = hit!.Value.Triangle;
                var model = string.Create(CultureInfo.InvariantCulture, $"{nearest.Model} tag {nearest.Tag}");
                byModel[model] = byModel.TryGetValue(model, out var so) ? so + 1 : 1;
            }
        }
        return counts;
    }

    private static IEnumerable<Vector3> Floors(WalkGraph graph)
    {
        var file = graph.File;
        for (var tile = 0; tile < file.Tiles.Count; tile++)
        {
            for (var y = 0; y < file.Tiles[tile].Height; y++)
            {
                for (var x = 0; x < file.Tiles[tile].Width; x++)
                {
                    var cell = new NavCell(tile, x, y);
                    if (graph.IsWalkable(cell))
                    {
                        yield return graph.Centre(cell);
                    }
                }
            }
        }
    }

    private static void Report(ColSpot spot, WalkGraph graph, CollisionGround ground,
        IReadOnlyList<ColTriangle> triangles, TextWriter output)
    {
        var file = graph.File;
        var cell = graph.CellAt(spot.At, file.WalkableHeight);
        var floor = cell is { } found ? spot.At with { Y = graph.Centre(found).Y } : spot.At;
        var at = string.Create(CultureInfo.InvariantCulture,
            $"spot {spot.At.X},{spot.At.Y},{spot.At.Z}: {(cell is null ? "no walkable cell" : "walkable cell")}, floor {floor.Y}");
        // Farther than the radius too, to say how near the nearest mesh is.
        var wide = new CollisionGround(triangles, 1000);
        var text = wide.Nearest(floor, file.WalkableClimb, file.WalkableHeight) is { } hit
            ? string.Create(CultureInfo.InvariantCulture,
                $"nearest steep mesh {hit.Distance:F0} away ({hit.Triangle.Model}, group {hit.Triangle.Group}, tag {hit.Triangle.Tag}), radius {file.WalkableRadius}")
            : "no steep mesh within 1000";
        output.WriteLine($"{at}, on mesh {ground.HoldsFloor(floor, file.WalkableClimb)}, {text}");
    }

    private static float? Number(string text) =>
        float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && float.IsFinite(value)
            ? value
            : null;
}
