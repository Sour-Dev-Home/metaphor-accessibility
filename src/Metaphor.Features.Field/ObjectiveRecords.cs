using System.Globalization;
using System.Numerics;
using Metaphor.Core.Navigation;

namespace Metaphor.Features.Field;

/// <summary>What the dev-mode record key logged (#652, #1097): the line, and the waypoint it holds, or null when the
/// objective's row, the field or the player's position was unknown.</summary>
/// <param name="Line">The log line, ending in a <c>waypoints.json</c> entry ready to paste, or <c>entry=none</c>.</param>
/// <param name="Entry">The waypoint the entry reads back as, or null.</param>
public sealed record WaypointRecord(string Line, ObjectiveWaypoint? Entry);

/// <summary>Where the player is in the objective's terms (#652), for the dev-mode trail: the map's field or null, the
/// current objective's row or null and its flag (<c>0x1166</c> or <c>?</c>), and the top dungeon flags
/// (<see cref="DungeonMissionFlags.Top"/>), which tell two spots on one row apart.</summary>
public sealed record ObjectiveSpot(string? Field, int? Row, string Flag, string DungeonFlags);

/// <summary>What dev mode logs about the objective (#652, #1097): the marker walk's record, the record key's waypoint entry
/// and the trail's spot. Split from <see cref="ObjectiveGuide"/> (#2119), which chooses the target and whose sources it
/// reads.</summary>
internal sealed class ObjectiveRecords(
    Func<int, bool?> storyFlag, Func<IReadOnlyList<MainMissionRow>?> objectives, Func<int, (int A, int B)?> fieldOf,
    MapIconPointSource points, IMapToWorld toWorld, IReadOnlyList<ObjectiveWaypoint> waypoints,
    Func<int, int, WalkGraph?>? mesh, ObjectiveMarkers markerPoints, ObjectiveFallback fallback)
{
    /// <summary>See <see cref="ObjectiveGuide.Describe"/>.</summary>
    public string Describe(string why, int? map, FieldPose? pose)
    {
        ArgumentNullException.ThrowIfNull(why);
        var (row, flag) = CurrentRow();
        var file = map is { } id ? fieldOf(id) : null;
        var field = file is { } named ? MapIconPoints.FieldName(named.A, named.B) : "?";
        var loaded = file is { } read ? points.For(read.A, read.B) : null;
        var state = file is not { } asked ? "no field" : loaded is not null ? MapIconPoints.Describe(loaded.Points) :
            points.Loading(asked.A, asked.B) ? "loading" : "unreadable";
        MapSpot? spot = map is { } mapId && file is not null ? new(mapId, field, pose?.Y, pose?.X, pose?.Z) : null;
        var conversion = spot is { } where ? toWorld.Describe(where) : "none";
        var written = waypoints.Count(waypoint => waypoint.Field == field && waypoint.Row == row);
        var player = Player(pose);
        var world = spot is { } converted && file is { } walked && row is { } current
            ? World(converted, walked, markerPoints.For(loaded, current), pose?.Y ?? 0)
            : "none";
        return string.Create(CultureInfo.InvariantCulture,
            $"objective {why} map={map?.ToString(CultureInfo.InvariantCulture) ?? "?"} field={field} player={player} row={row?.ToString(CultureInfo.InvariantCulture) ?? "?"} flag={flag} dungeonFlags={DungeonMissionFlags.Top(storyFlag)} kind5={DungeonMissionFlags.Points(loaded?.Points, storyFlag)} conversion={conversion} waypoints={written} variants={(loaded is null ? "?" : loaded.Variants.Count == 0 ? "none" : string.Join(',', loaded.Variants))} points={state} world={world}{fallback.Describe(map, file, pose, row)}");
    }

    /// <summary>See <see cref="ObjectiveGuide.Record"/>.</summary>
    public WaypointRecord Record(int? map, FieldPose? pose, string kind = "waypoint")
    {
        var (field, row, flag, dungeonFlags) = Spot(map);
        var head = string.Create(CultureInfo.InvariantCulture,
            $"{kind} map={map?.ToString(CultureInfo.InvariantCulture) ?? "?"} field={field ?? "?"} row={row?.ToString(CultureInfo.InvariantCulture) ?? "?"} flag={flag} dungeonFlags={dungeonFlags} player={Player(pose)} entry=");
        // A position waypoints.json would refuse (ObjectiveData: finite numbers only) is no entry.
        if (row is not { } current || field is null || pose is not { } at ||
            !float.IsFinite(at.X) || !float.IsFinite(at.Z))
        {
            return new(head + "none", null);
        }
        // The entry's numbers are the logged ones, so the file reads back what the line says.
        var x = at.X.ToString("0.#", CultureInfo.InvariantCulture);
        var z = at.Z.ToString("0.#", CultureInfo.InvariantCulture);
        return new(
            head + $"{{ \"field\": \"{field}\", \"row\": {current.ToString(CultureInfo.InvariantCulture)}, \"x\": {x}, \"z\": {z} }}",
            new(field, current, float.Parse(x, CultureInfo.InvariantCulture), float.Parse(z, CultureInfo.InvariantCulture)));
    }

    /// <summary>See <see cref="ObjectiveGuide.Spot"/>.</summary>
    public ObjectiveSpot Spot(int? map)
    {
        var (row, flag) = CurrentRow();
        var field = map is { } id && fieldOf(id) is { } file ? MapIconPoints.FieldName(file.A, file.B) : null;
        return new(field, row, flag, DungeonMissionFlags.Top(storyFlag));
    }

    // The current field objective's row and its flag as "0x1166", or null and "?".
    private (int? Row, string Flag) CurrentRow()
    {
        var table = objectives();
        var row = table is null ? null : MainMissionFlags.CurrentIndex(storyFlag, table);
        return (row, row is { } at && table is not null
            ? "0x" + table[at].Flag.ToString("x", CultureInfo.InvariantCulture)
            : "?");
    }

    private static string Player(FieldPose? pose) => pose is { } p
        ? string.Create(CultureInfo.InvariantCulture, $"({p.X:0.#},{p.Y:0.#},{p.Z:0.#})")
        : "?";

    // Each marker's world point and its distance to the nearest walkable cell's middle: (1045,295)->(-3,16589)r=12,
    // r=? while the walk graph loads, r=far past ObjectiveGuide.ResidualCells; "none" with no marker.
    private string World(MapSpot spot, (int A, int B) file, IEnumerable<MapIconPoint> markers, float height)
    {
        var graph = mesh?.Invoke(file.A, file.B);
        var entries = markers.Select(marker =>
        {
            var point = string.Create(CultureInfo.InvariantCulture, $"({marker.X},{marker.Y})->");
            if (toWorld.ToWorld(spot, marker.X, marker.Y) is not { } at)
            {
                return point + "none";
            }
            var residual = graph is null ? "?"
                : graph.NearestCell(new Vector3(at.X, height, at.Z), float.MaxValue, ObjectiveGuide.ResidualCells) is { } cell
                    ? Vector2.Distance(new(at.X, at.Z), new(graph.Centre(cell).X, graph.Centre(cell).Z))
                        .ToString("0", CultureInfo.InvariantCulture)
                    : "far";
            return point + string.Create(CultureInfo.InvariantCulture, $"({at.X:0.#},{at.Z:0.#})r={residual}");
        }).ToList();
        return entries.Count == 0 ? "none" : string.Join(' ', entries);
    }
}
