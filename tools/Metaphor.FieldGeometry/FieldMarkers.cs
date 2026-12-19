using System.Numerics;
using Metaphor.Core.Navigation;
using Metaphor.Features.Field;

namespace Metaphor.FieldGeometry;

/// <summary>One minimap icon point of a field in world <c>x, z</c> (#1869, the guidance report): its kind and index
/// (<see cref="MapIconPoints"/>), the <c>mip</c> variant it came from, whether walkable ground lies within
/// <see cref="FieldMarkers.GroundReach"/> of it, and the listed walkable areas within <see cref="FieldMarkers.LevelReach"/>
/// and how many floor levels those are. An icon point has no height, so near more than one level it can't say which
/// floor it means (#2048).</summary>
public readonly record struct FieldMarker(int Kind, int Index, int Variant, float X, float Z, bool Ground,
    IReadOnlyList<int> Areas, int Levels);

/// <summary>The icon points a field's markers come from, read once per pass: the variants <c>exist_mipoint.dat</c>
/// lists and the minimap frames that turn a map point into world <c>x, z</c>
/// (docs/findings/minimap-data-converts-map-points-to-world.md).</summary>
public sealed record MarkerSource(IReadOnlyDictionary<(int A, int B), IReadOnlyList<int>> Variants, MiniMapFrames Frames)
{
    /// <summary>Both tables from <paramref name="read"/>, or null when either can't be read.</summary>
    public static MarkerSource? Read(Func<string, byte[]?> read)
    {
        ArgumentNullException.ThrowIfNull(read);
        return read(MapIconPoints.ExistingPath) is { } existing && MapIconPoints.ParseExisting(existing) is { } variants &&
            read(MiniMapFrames.SetDataPath) is { } setData && read(MiniMapFrames.DataPath) is { } data &&
            MiniMapFrames.Parse(setData, data) is { } frames
            ? new(variants, frames)
            : null;
    }

    /// <summary>The archive paths of field <c>f_&lt;a&gt;_&lt;b&gt;</c>'s icon point files.</summary>
    public IReadOnlyList<string> PathsOf(int a, int b) =>
        Variants.TryGetValue((a, b), out var list) ? [.. list.Select(v => MapIconPoints.ArchivePath(a, b, v))] : [];
}

/// <summary>Builds a field's <see cref="FieldMarker"/>s. On game build 548ddc95… (Steam build 18330018).</summary>
public static class FieldMarkers
{
    /// <summary>How far apart, in world units, two walkable floors under one point must be to count as two levels: four
    /// times the climb of 50 the dungeon fields' navmeshes record (<c>nav.climb</c> in data/fields/maps, e.g.
    /// f_0153_004), so a ramp or a step is one level. One value for every field, though the climb is per field; a
    /// judgement, not a game value [NEEDS VERIFICATION].</summary>
    public const float LevelGap = 200;

    /// <summary>How far across, in world units, walkable ground may lie for a marker to stand on it: the builder's 8
    /// cells of 20, as for objects.</summary>
    public const float GroundReach = 160;

    /// <summary>How far across another floor may lie for a marker to be unclear about which floor it means: 20 cells of
    /// 20. Map 159's marker #11 has the floor of the way on about 60 units off and map 169's the ground floor about 200
    /// (#2048). A judgement [NEEDS VERIFICATION].</summary>
    public const float LevelReach = 400;

    /// <summary>The markers of <paramref name="points"/>, each placed with <paramref name="frame"/> and probed with
    /// <paramref name="column"/>: the walkable floors (height, listed area, distance across) within
    /// <see cref="LevelReach"/> of a world <c>x, z</c>.</summary>
    public static IReadOnlyList<FieldMarker> Build(IEnumerable<(int Variant, MapIconPoint Point)> points,
        MiniMapFrame frame, Func<float, float, IReadOnlyList<(float Y, int Area, float Across)>> column)
    {
        ArgumentNullException.ThrowIfNull(points);
        ArgumentNullException.ThrowIfNull(column);
        return [.. points.Select(p =>
        {
            var (x, z) = frame.ToWorld(p.Point.X, p.Point.Y);
            var floors = column(x, z);
            return new FieldMarker(p.Point.Kind, p.Point.Index, p.Variant, x, z, floors.Any(f => f.Across <= GroundReach),
                [.. floors.Select(f => f.Area).Distinct().Order()], Levels(floors.Select(f => f.Y)));
        })];
    }

    /// <summary>How many levels <paramref name="heights"/> make: sorted, a new level starts more than
    /// <see cref="LevelGap"/> above the last height.</summary>
    public static int Levels(IEnumerable<float> heights)
    {
        ArgumentNullException.ThrowIfNull(heights);
        var levels = 0;
        float? last = null;
        foreach (var y in heights.Order())
        {
            if (last is not { } previous || y - previous > LevelGap)
            {
                levels++;
            }
            last = y;
        }
        return levels;
    }

    /// <summary>The probe for <see cref="Build"/> on a real navmesh: for each listed area whose box holds the point
    /// (widened by <see cref="LevelReach"/>), its nearest walkable cell within that reach across and the area's own
    /// height range.</summary>
    public static Func<float, float, IReadOnlyList<(float Y, int Area, float Across)>> Column(WalkGraph graph, AreaGraph areas)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(areas);
        const float reach = LevelReach;
        var radiusCells = (int)MathF.Ceiling(reach / graph.File.CellSize);
        return (x, z) =>
        {
            var found = new List<(float, int, float)>();
            foreach (var area in areas.Areas.Where(a => x >= a.Min.X - reach && x <= a.Max.X + reach &&
                z >= a.Min.Z - reach && z <= a.Max.Z + reach))
            {
                var middle = (area.Min.Y + area.Max.Y) / 2;
                var cell = graph.CellsNear(new Vector3(x, middle, z), ((area.Max.Y - area.Min.Y) / 2) + 1, radiusCells)
                    .Where(c => areas.AreaOf(c) == area.Id).Cast<NavCell?>().FirstOrDefault();
                if (cell is { } c && graph.Centre(c) is var at &&
                    MathF.Sqrt(((at.X - x) * (at.X - x)) + ((at.Z - z) * (at.Z - z))) is var across && across <= reach)
                {
                    found.Add((at.Y, area.Id, across));
                }
            }
            return found;
        };
    }
}
