using System.Globalization;
using System.Numerics;
using Metaphor.Core.Navigation;
using Metaphor.Features.Field;

namespace Metaphor.FieldGeometry;

/// <summary>Where a volume or door leads: the map id, the arrival point's index in that map's <c>.pos</c> file, the
/// map's field, and the arrival point's position there when the field's <c>.pos</c> file has it.</summary>
public readonly record struct Destination(int Map, int Position, string? Field, Vector3? At);

/// <summary>A <c>.hit</c> volume with its <c>.hittbl</c> row: the script function, the row's kind (2 prompts, 1 walk-in,
/// [NEEDS VERIFICATION]), the story flags that open and shut it, its centre, size (the record's times its scale: width,
/// ground depth, height) and turn, the walkable area at its
/// centre, where its script leads, if it loads a map, and the arrival point of the field's own map it moves the player
/// to without loading one (<see cref="FieldGeometryBuilder.PlayerMoves"/>, #2229), if it does.</summary>
public readonly record struct Volume(string Name, string? Function, int? Kind, int? Requires, int? Done, Vector3 At,
    Vector3 Size, float Turn, int? Area, Destination? To, int? Moves = null);

/// <summary>An arrival point from the field's <c>.pos</c> file, with the walkable area it stands in.</summary>
public readonly record struct Arrival(int Index, Vector3 At, int? Area);

/// <summary>A door: its <c>.doortbl</c> row, where it stands (<see cref="DoorPlaces"/>; null when no single scene entry
/// holds its id), and where the door script's function of the same name leads, if it loads a map.</summary>
public readonly record struct Door(int Id, string Name, string? Label, Vector3? At, Destination? To);

/// <summary>One field's geometry: its map ids, navmesh numbers, areas, gaps, volumes, arrival points and doors, and its
/// placed objects (#1869; null where a caller built none), its action spots' crossings (#2054; null for none), and its
/// ladders (#2345; null for none).</summary>
public sealed record FieldGeometryData(
    string Field,
    IReadOnlyList<int> Maps,
    int Tiles,
    int Cells,
    float CellSize,
    float Climb,
    float Radius,
    float? Slope,
    int SourceTriangles,
    (int A, int B)? SourceTail,
    IReadOnlyList<WalkArea> Areas,
    int SmallAreas,
    int SmallCells,
    IReadOnlyList<AreaGap> Gaps,
    IReadOnlyList<Volume> Volumes,
    IReadOnlyList<Arrival> Arrivals,
    IReadOnlyList<Door> Doors,
    IReadOnlyList<PlacedObject>? Objects = null,
    IReadOnlyList<Crossing>? Crossings = null,
    IReadOnlyList<FieldMarker>? Markers = null,
    IReadOnlyList<Ladder>? Ladders = null);

/// <summary>Builds <see cref="FieldGeometryData"/> from a field's files, read through a lookup by archive path (#1619
/// item 1). Pure: the archive is the caller's (docs/findings/field-geometry-chapter1-static.md).</summary>
public static class FieldGeometryBuilder
{
    /// <summary>How far, in cells across, a point's nearest walkable cell may be for it to count as in an area.</summary>
    public const int AreaRadiusCells = 8;

    /// <summary>How far up or down, in world units, a point's nearest cell may be.</summary>
    public const float AreaVertical = 300;

    private const string Layout = "COMMON/field/source/layout/";

    /// <summary>The files a field <c>f_&lt;a&gt;_&lt;b&gt;</c> is built from, as archive paths.</summary>
    public static IReadOnlyList<string> PathsOf(int a, int b) =>
    [
        NavPath(a, b), FieldExits.HitPath(a, b), FieldExits.TablePath(a, b), FieldExits.ScriptPath(a, b),
        PosPath(a, b), DoorPath(a, b), DoorScriptPath(a, b), DoorPlaces.ScenePath(a, b),
        ActionTable.SpotsPath(a, b), ActionTable.Path, LadderTable.Path,
    ];

    /// <summary>The field's navmesh file.</summary>
    public static string NavPath(int a, int b) => $"COMMON/model/field/navi/{MapIconPoints.FieldName(a, b)}.NAV";

    /// <summary>The field's arrival points.</summary>
    public static string PosPath(int a, int b) => $"{Layout}pos/{MapIconPoints.FieldName(a, b)}.pos";

    /// <summary>The field's door link table.</summary>
    public static string DoorPath(int a, int b) => $"{Layout}door/{MapIconPoints.FieldName(a, b)}.doortbl";

    /// <summary>The field's door script.</summary>
    public static string DoorScriptPath(int a, int b) => string.Create(CultureInfo.InvariantCulture,
        $"COMMON/field/source/script/door/door_{a:0000}_{b:000}.cnut");

    /// <summary>Field <c>f_&lt;a&gt;_&lt;b&gt;</c> from <paramref name="read"/> (null for a file the archive hasn't),
    /// with <paramref name="maps"/> naming each map id's field and <paramref name="pointLabels"/> the examine prompts'
    /// label hashes (<see cref="PlacedObjects.Build"/>) and <paramref name="markers"/> where its icon points are.</summary>
    public static FieldGeometryData Build(int a, int b, Func<string, byte[]?> read, NavMapFiles? maps,
        IReadOnlySet<string>? pointLabels = null, MarkerSource? markers = null)
    {
        ArgumentNullException.ThrowIfNull(read);
        var field = MapIconPoints.FieldName(a, b);
        var nav = read(NavPath(a, b)) is { } navBytes ? (File: NavMeshFile.Parse(navBytes), Source: NavSourceMesh.Parse(navBytes)) : default;
        var graph = nav.File is { } file ? new WalkGraph(file) : null;
        var areas = graph is null ? null : AreaGraph.Build(graph);
        int? AreaAt(Vector3 at) => areas?.AreaAt(at, AreaVertical, AreaRadiusCells);

        var arrivalsCache = new Dictionary<(int, int), IReadOnlyList<LayoutRecord>?>();
        IReadOnlyList<LayoutRecord>? ArrivalsOf(int fa, int fb)
        {
            if (!arrivalsCache.TryGetValue((fa, fb), out var list))
            {
                arrivalsCache[(fa, fb)] = list = read(PosPath(fa, fb)) is { } bytes ? LayoutRecords.Parse(bytes, "POS") : null;
            }
            return list;
        }
        Destination Lead(MapCall call)
        {
            var target = maps?.FileOf(call.Map);
            var at = target is { } t && ArrivalsOf(t.A, t.B) is { } points && call.Position >= 0 &&
                call.Position < points.Count ? points[call.Position].Position : (Vector3?)null;
            return new(call.Map, call.Position, target is { } f ? MapIconPoints.FieldName(f.A, f.B) : null, at);
        }

        var hits = read(FieldExits.HitPath(a, b)) is { } hitBytes ? LayoutRecords.Parse(hitBytes, "COL") : null;
        var rows = read(FieldExits.TablePath(a, b)) is { } tableBytes ? FieldExits.ParseTable(tableBytes) : null;
        var script = read(FieldExits.ScriptPath(a, b));
        // A volume's function may load the map through a helper of its script (#1869).
        var calls = script is { } scriptBytes ? HelperMapCalls.Parse(scriptBytes) : null;
        // Or move the player to an arrival of the field's own map (#2229).
        var moves = script is { } moveBytes && SquirrelScript.Read(moveBytes) is { } functions
            ? PlayerMoves(functions)
            : null;
        var volumes = (hits ?? []).Select(hit =>
        {
            HitRow? row = rows is not null && rows.TryGetValue(hit.Name, out var r) ? r : null;
            Destination? to = row is { } known && calls is not null && calls.TryGetValue(known.Function, out var call)
                ? Lead(call)
                : null;
            int? moved = to is null && row is { } moving && moves is not null && moves.TryGetValue(moving.Function, out var position)
                ? position
                : null;
            // The record's size times its scale: the game sets a scaled volume's flag at the scaled edge (#1871,
            // docs/findings/field-hit-volume-scale.md).
            return new Volume(hit.Name, row?.Function, row?.Kind, row?.Requires, row?.Done, hit.Position,
                hit.Extra * hit.Scale, hit.Rotation.Y, AreaAt(hit.Position), to, moved);
        }).ToList();
        var arrivals = (ArrivalsOf(a, b) ?? []).Select((p, i) => new Arrival(i, p.Position, AreaAt(p.Position))).ToList();
        var doorRows = read(DoorPath(a, b)) is { } doorBytes ? DoorTable.Parse(doorBytes) ?? [] : [];
        var doorCalls = doorRows.Count > 0 && read(DoorScriptPath(a, b)) is { } doorScript
            ? SquirrelMapCalls.ParseThroughWrappers(doorScript)
            : null;
        var ladderTable = read(LadderTable.Path) is { } ladderBytes ? LadderTable.Parse(ladderBytes) ?? [] : [];
        var entries = DoorPlaces.Entries(a, b, read);
        var places = entries.ToDictionary(p => p.Key, p => p.Value.At);
        var doors = doorRows.Select(d => new Door(d.Id, d.Name, d.Label,
            places.TryGetValue(d.Id, out var at) ? at : null,
            doorCalls is not null && doorCalls.TryGetValue(d.Name, out var call) ? Lead(call) : null)).ToList();
        var crossings = read(ActionTable.SpotsPath(a, b)) is { } spotBytes && LayoutRecords.Parse(spotBytes, "ACT") is { Count: > 0 } spots &&
            read(ActionTable.Path) is { } actionBytes && ActionTable.Parse(actionBytes) is { } actions
            ? ActionTable.Crossings(a, b, spots, actions, AreaAt)
            : null;
        var mapIds = maps is null ? [] : Enumerable.Range(0, maps.Count).Where(m => maps.FileOf(m) == (a, b)).ToList();
        var floors = markers is null ? [] : mapIds.Select(markers.Frames.Floors).FirstOrDefault(f => f.Count > 0) ?? (IReadOnlyList<MiniMapFloor>)[];
        var markerList = markers is not null && markers.Variants.TryGetValue((a, b), out var variants) &&
            mapIds.Select(m => markers.Frames.FrameFor(m, null)).FirstOrDefault(f => f is not null) is { } frame
            ? FieldMarkers.WithFloors(FieldMarkers.Build(
                variants.SelectMany(v => read(MapIconPoints.ArchivePath(a, b, v)) is { } bytes &&
                    MapIconPoints.Parse(bytes) is { } points ? points.Select(p => (v, p)) : []),
                v => FieldMarkers.FrameOf(v, floors) ?? frame, graph is not null && areas is not null
                    ? FieldMarkers.Column(graph, areas)
                    : (_, _) => []), floors)
            : null;
        return new(field, mapIds, nav.File?.Tiles.Count ?? 0, areas is null ? 0 : areas.Areas.Sum(x => x.Cells) + areas.SmallCells,
            nav.File?.CellSize ?? 0, graph?.Climb ?? 0, nav.File?.WalkableRadius ?? 0, nav.Source?.MaxSlope,
            nav.Source?.TriangleCount ?? 0, nav.Source is { } s ? (s.TailA, s.TailB) : null, areas?.Areas ?? [],
            areas?.SmallAreas ?? 0, areas?.SmallCells ?? 0, areas?.Gaps(nav.Source) ?? [], volumes, arrivals, doors,
            PlacedObjects.Build(a, b, read, volumes, pointLabels, AreaAt), crossings, markerList,
            Ladders(a, b, read, ladderTable, entries, doorRows, volumes, AreaAt));
    }

    // The field's ladders (LadderTable.Ladders), null when it has neither a ladder row nor a ladder model, so its file is
    // unchanged. A door's entry is never read as a ladder model, and each model file is read once.
    private static IReadOnlyList<Ladder>? Ladders(int a, int b, Func<string, byte[]?> read, IReadOnlyList<LadderRow> table,
        IReadOnlyDictionary<int, SceneEntry> entries, IReadOnlyList<DoorRow> doorRows, IReadOnlyList<Volume> volumes,
        Func<Vector3, int?> areaAt)
    {
        var doorIds = doorRows.Select(d => d.Id).ToHashSet();
        var models = new Dictionary<string, (Vector3 Bottom, Vector3 Top)?>(StringComparer.Ordinal);
        (Vector3 Bottom, Vector3 Top)? Ends(SceneEntry entry)
        {
            if (doorIds.Contains(entry.Instance))
            {
                return null;
            }
            var path = LadderModel.Path(entry.Kind, entry.Model);
            if (!models.TryGetValue(path, out var ends))
            {
                models[path] = ends = read(path) is { } model ? LadderModel.Ends(model) : null;
            }
            return ends;
        }
        var ladders = LadderTable.Ladders(a, b, table, entries, volumes, areaAt, Ends);
        return ladders.Count > 0 || table.Any(r => (r.A, r.B) == (a, b)) ? ladders : null;
    }

    /// <summary>Each named function that moves the player within the map with <c>FldPlayerSetPos(position)</c>, a
    /// constant arrival index, and calls it once: map 114's <c>Col_CorridorToEngine</c> (6) and
    /// <c>Col_EngineToCorridor</c> (4), map 20's <c>Col_BarToCorridor</c> (5), on game build 548ddc95… (Steam build
    /// 18330018; docs/findings/chapter3-story-steps-static.md). Or, with none, that calls once a helper of the script whose
    /// one move (<c>FldPlayerSetPos</c> or <c>FldSetPlayerPos</c>) takes a parameter unchanged, with a constant in its
    /// place (#2438): the side dungeons' stairs call <c>stair_QuestDungeon(position, way)</c> and map 333's warps a warp
    /// helper of their own (docs/findings/optional-side-dungeons-static.md). The first function of a name counts: a
    /// shared library's copy after it is never read.</summary>
    public static IReadOnlyDictionary<string, int> PlayerMoves(IReadOnlyList<SquirrelFunction> functions)
    {
        ArgumentNullException.ThrowIfNull(functions);
        var moves = new Dictionary<string, int>(StringComparer.Ordinal);
        var helpers = new Dictionary<string, int>(StringComparer.Ordinal);
        var named = new List<(string Name, SquirrelFunction Function)>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var function in functions)
        {
            if (function.Name is not { } name || !seen.Add(name))
            {
                continue;
            }
            named.Add((name, function));
            var sets = ScriptCallArgs.Read(function).Where(c => c.Name == "FldPlayerSetPos").ToList();
            if (sets is [var only] && Arrival(only.Number(0)) is { } position)
            {
                moves[name] = position;
            }
            if (ScriptCallArgs.PassedOn(function).Where(c => MoveCalls.Contains(c.Name)).ToList() is [var passed] &&
                passed.Parameters is [{ } parameter, ..])
            {
                helpers[name] = parameter;
            }
        }
        foreach (var (name, function) in named.Where(f => !moves.ContainsKey(f.Name)))
        {
            if (ScriptCallArgs.Read(function).Where(c => helpers.ContainsKey(c.Name)).ToList() is [var call] &&
                Arrival(call.Number(helpers[call.Name])) is { } position)
            {
                moves[name] = position;
            }
        }
        return moves;
    }

    // The calls that set the player down at one of the map's arrivals.
    private static readonly HashSet<string> MoveCalls = new(StringComparer.Ordinal) { "FldPlayerSetPos", "FldSetPlayerPos" };

    private static int? Arrival(long? position) => position is { } n and >= 0 and <= int.MaxValue ? (int)n : null;
}
