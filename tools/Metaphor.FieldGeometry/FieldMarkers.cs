using System.Numerics;
using Metaphor.Core.Navigation;
using Metaphor.Features.Field;

namespace Metaphor.FieldGeometry;

/// <summary>One minimap icon point of a field in world <c>x, z</c> (#1869, the guidance report): its kind and index
/// (<see cref="MapIconPoints"/>), the <c>mip</c> variant it came from, whether walkable ground lies within
/// <see cref="FieldMarkers.GroundReach"/> of it, and the listed walkable areas within <see cref="FieldMarkers.LevelReach"/>
/// and how many floor levels those are. An icon point has no height, so near more than one level it can't say which
/// floor it means (#2048). <paramref name="Floor"/> is the height of the minimap floor its variant names, where the mod
/// aims it (<see cref="FieldMarkers.FloorOf"/>), or null where it can't tell; <paramref name="FloorTop"/> the next
/// floor's height above it, or null for the top floor; <paramref name="Lowest"/> whether it is the lowest floor, which
/// reaches down without limit (<c>MarkerFloors</c>).</summary>
public readonly record struct FieldMarker(int Kind, int Index, int Variant, float X, float Z, bool Ground,
    IReadOnlyList<int> Areas, int Levels, float? Floor = null, float? FloorTop = null, bool Lowest = false);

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
        MiniMapFrame frame, Func<float, float, IReadOnlyList<(float Y, int Area, float Across)>> column) =>
        Build(points, _ => frame, column);

    /// <summary>As the build with one frame, each point placed with the frame <paramref name="frameOf"/> gives for its variant.</summary>
    public static IReadOnlyList<FieldMarker> Build(IEnumerable<(int Variant, MapIconPoint Point)> points,
        Func<int, MiniMapFrame> frameOf, Func<float, float, IReadOnlyList<(float Y, int Area, float Across)>> column)
    {
        ArgumentNullException.ThrowIfNull(points);
        ArgumentNullException.ThrowIfNull(frameOf);
        ArgumentNullException.ThrowIfNull(column);
        return [.. points.Select(p =>
        {
            var (x, z) = frameOf(p.Variant).ToWorld(p.Point.X, p.Point.Y);
            var floors = column(x, z);
            return new FieldMarker(p.Point.Kind, p.Point.Index, p.Variant, x, z, floors.Any(f => f.Across <= GroundReach),
                [.. floors.Select(f => f.Area).Distinct().Order()], Levels(floors.Select(f => f.Y)));
        })];
    }

    /// <summary>The height of the floor a marker of mip variant <paramref name="variant"/> is on, as the mod's
    /// <c>MarkerFloors</c> aims it (#2048), and the next floor's height above it (null for the top floor): the floor
    /// whose slot is the variant, on a map of two or more
    /// <paramref name="floors"/> that share one frame; null otherwise, where the mod keeps the player's height. The variant
    /// is the floor's slot on game build 548ddc95… (docs/findings/map-icon-point-variant-is-the-minimap-floor-static.md).
    /// </summary>
    public static (float Height, float? Top, bool Lowest)? FloorOf(int variant, IReadOnlyList<MiniMapFloor> floors)
    {
        ArgumentNullException.ThrowIfNull(floors);
        if (floors.Count < 2 || floors.Any(f => f.Frame.OriginX != floors[0].Frame.OriginX ||
            f.Frame.OriginZ != floors[0].Frame.OriginZ || f.Frame.Scale != floors[0].Frame.Scale) ||
            !floors.Any(f => f.Slot == variant))
        {
            return null;
        }
        var own = floors.First(f => f.Slot == variant).Height;
        return (own, floors.Where(f => f.Height > own).Select(f => (float?)f.Height).Min(), !floors.Any(f => f.Height < own));
    }

    /// <summary>The frame of the floor whose slot is <paramref name="variant"/>, on a map whose
    /// <paramref name="floors"/> don't all share one frame (maps 14, 15 and 114 on game build 548ddc95…); null otherwise,
    /// where the map's one frame places every marker. Map 114's two parts each fit the markers of their own variant
    /// (docs/findings/minimap-data-converts-map-points-to-world.md, "Floors";
    /// docs/findings/chapter3-story-steps-static.md). The mod still takes the frame nearest the player there.</summary>
    public static MiniMapFrame? FrameOf(int variant, IReadOnlyList<MiniMapFloor> floors)
    {
        ArgumentNullException.ThrowIfNull(floors);
        return floors.Any(f => f.Frame.OriginX != floors[0].Frame.OriginX || f.Frame.OriginZ != floors[0].Frame.OriginZ ||
            f.Frame.Scale != floors[0].Frame.Scale) && floors.Any(f => f.Slot == variant)
            ? floors.First(f => f.Slot == variant).Frame
            : null;
    }

    /// <summary><paramref name="markers"/>, each with its floor from <paramref name="floors"/> where
    /// <see cref="FloorOf"/> knows it.</summary>
    public static IReadOnlyList<FieldMarker> WithFloors(IEnumerable<FieldMarker> markers, IReadOnlyList<MiniMapFloor> floors)
    {
        ArgumentNullException.ThrowIfNull(markers);
        return [.. markers.Select(m => FloorOf(m.Variant, floors) is { } floor
            ? m with { Floor = floor.Height, FloorTop = floor.Top, Lowest = floor.Lowest }
            : m)];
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

    /// <summary>The probe for
    /// <see cref="Build(IEnumerable{ValueTuple{int, MapIconPoint}}, Func{int, MiniMapFrame}, Func{float, float, IReadOnlyList{ValueTuple{float, int, float}}})"/>
    /// on a real navmesh: for each listed area whose box holds the point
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
