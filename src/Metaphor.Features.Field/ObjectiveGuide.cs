using System.Globalization;
using System.Numerics;
using Metaphor.Core.Navigation;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>What the objective key found (#652): a target for the beacon, or what to say instead.</summary>
/// <param name="Target">Where to guide, or null.</param>
/// <param name="Text">What to say when there is no target.</param>
public sealed record ObjectiveAnswer(BeaconTarget? Target, string? Text);

/// <summary>Where the objective key guides when the field has no marker for the objective (#1215): the exit that leads
/// on, from the field's script-hit exits, while <paramref name="IsOn"/> (the testing setting) says so.</summary>
/// <param name="Exits">Each field's script-hit exits.</param>
/// <param name="IsOn">Whether the fallback is on, read on each press.</param>
public sealed record ExitFallback(FieldExitSource Exits, Func<bool> IsOn);

/// <summary>What the Debug record key logged (#652, #1097): the line, and the waypoint it holds, or null when the
/// objective's row, the field or the player's position was unknown.</summary>
/// <param name="Line">The log line, ending in a <c>waypoints.json</c> entry ready to paste, or <c>entry=none</c>.</param>
/// <param name="Entry">The waypoint the entry reads back as, or null.</param>
public sealed record WaypointRecord(string Line, ObjectiveWaypoint? Entry);

/// <summary>Where the player is in the objective's terms (#652), for the Debug trail: the map's field or null, the
/// current objective's row or null and its flag (<c>0x1166</c> or <c>?</c>), and the top dungeon flags
/// (<see cref="DungeonMissionFlags.Top"/>), which tell two spots on one row apart.</summary>
public sealed record ObjectiveSpot(string? Field, int? Row, string Flag, string DungeonFlags);

/// <summary>Finds where the beacon guides for "guide me to the objective" (#652): the current field objective's row
/// (<see cref="MainMissionFlags.CurrentIndex"/>), the current map's field (<c>MapData.bin</c>'s file numbers), that
/// field's markers for the row (<see cref="MapIconPoints"/>), plus its kind-5 points for the current dungeon row
/// (<see cref="DungeonMissionFlags.CurrentRow"/>, #1097), converted to world <c>x, z</c> by
/// <see cref="IMapToWorld"/>, and the hand-written waypoints for the row (our own data, ADR 0016); the nearest of
/// them. Its key is in <see cref="FieldControls"/>. On game build 548ddc95… (Steam build 18330018)
/// (docs/findings/objective-map-icon-points-static.md, docs/findings/minimap-data-converts-map-points-to-world.md); a
/// map with no minimap record and no override says <see cref="NotReadyText"/>. The row join is
/// [NEEDS VERIFICATION] until a marker stop confirms it. In a Debug build each press of the key and of "where am I"
/// logs what the check needs (<see cref="Describe"/>). Safe to call from several threads.</summary>
[FeatureSetting<FieldFeature>(FieldFeature.ObjectiveGuidance, FieldFeature.ObjectiveExits, FieldFeature.ObjectiveStoryTriggers)]
public sealed class ObjectiveGuide
{
    /// <summary>What is said when the field has markers but no fitted conversion, or the map isn't known.</summary>
    public const string NotReadyText = "Objective guidance isn't ready for this area";

    /// <summary>What is said while the field's markers are read from the archive.</summary>
    public const string LoadingText = "Objective markers still loading, try again in a moment";

    /// <summary>What is said when no current objective is known.</summary>
    public const string NoObjectiveText = "No current objective known";

    /// <summary>What is said when the field has no marker and no waypoint for the objective.</summary>
    public const string NoMarkerText = "No objective marker in this area";

    /// <summary>Said when the field has no icon points at all, such as the opening area, where walking on starts the
    /// next scene (#1097).</summary>
    public const string NoPointsText = "No marker here; explore to continue";

    /// <summary>What is said when the player already stands at the nearest one.</summary>
    public const string ArrivedText = "Already at the objective";

    /// <summary>Said in a Debug build when the record key logged a waypoint entry (#652, #1097).</summary>
    public const string RecordedText = "Waypoint logged";

    /// <summary>Said in a Debug build when the record key had no row, field or position to log.</summary>
    public const string NotRecordedText = "No waypoint logged: objective, field or position unknown";

    /// <summary>What the beacon calls the target: "Guiding to the objective".</summary>
    public const string TargetName = "the objective";

    /// <summary>How often <see cref="Poll"/> starts the current field's read, at most.</summary>
    public const long PollMilliseconds = 1000;

    /// <summary>How far a converted marker may be from a walkable cell for the log to measure it: 32 cells, the walk
    /// graph's widest search.</summary>
    public const int ResidualCells = 32;

    private readonly Func<int, bool?> storyFlag;
    private readonly Func<IReadOnlyList<MainMissionRow>?> objectives;
    private readonly Func<int, (int A, int B)?> fieldOf;
    private readonly MapIconPointSource points;
    private readonly IMapToWorld toWorld;
    private readonly IReadOnlyList<ObjectiveWaypoint> waypoints;
    private readonly Func<int, int, WalkGraph?>? mesh;
    private readonly ExitFallback? exits;
    private readonly IReadOnlyList<MarkerGate> markerGates;
    private readonly ObjectiveFieldIndex? ahead;
    private readonly StoryTriggerGuess? story;
    private readonly Lock gate = new();
    private readonly WaypointRoute progress = new();
    private long? polledAt;

    /// <summary>A guide that reads the story flags through <paramref name="storyFlag"/>, the field objective table
    /// through <paramref name="objectives"/> (null while it loads), each map's field file numbers through
    /// <paramref name="fieldOf"/>, the field's markers from <paramref name="points"/>, converts them with
    /// <paramref name="toWorld"/>, and adds <paramref name="waypoints"/>. The Debug log measures each converted marker
    /// against field <c>f_&lt;a&gt;_&lt;b&gt;</c>'s walk graph from <paramref name="mesh"/> (null while it loads). With
    /// <paramref name="exits"/>, a field with no marker for the objective guides to its exit that leads on (#1215), and
    /// with <paramref name="ahead"/> prefers the exit into a later row's field by the look-ahead rule (#1593). With
    /// <paramref name="story"/> on, a field with no waypoint or marker for the objective first guides by the story
    /// guess: the next story trigger here, or the exit toward the field holding it (#652).</summary>
    public ObjectiveGuide(
        Func<int, bool?> storyFlag, Func<IReadOnlyList<MainMissionRow>?> objectives, Func<int, (int A, int B)?> fieldOf,
        MapIconPointSource points, IMapToWorld toWorld, IReadOnlyList<ObjectiveWaypoint> waypoints,
        Func<int, int, WalkGraph?>? mesh = null, ExitFallback? exits = null, IReadOnlyList<MarkerGate>? markerGates = null,
        ObjectiveFieldIndex? ahead = null, StoryTriggerGuess? story = null)
    {
        this.mesh = mesh;
        this.ahead = ahead;
        this.story = story;
        this.exits = exits;
        this.markerGates = markerGates ?? [];
        ArgumentNullException.ThrowIfNull(storyFlag);
        ArgumentNullException.ThrowIfNull(objectives);
        ArgumentNullException.ThrowIfNull(fieldOf);
        ArgumentNullException.ThrowIfNull(points);
        ArgumentNullException.ThrowIfNull(toWorld);
        ArgumentNullException.ThrowIfNull(waypoints);
        this.storyFlag = storyFlag;
        this.objectives = objectives;
        this.fieldOf = fieldOf;
        this.points = points;
        this.toWorld = toWorld;
        this.waypoints = waypoints;
    }

    /// <summary>Starts reading the markers of the map <paramref name="map"/> reads ahead of a press, at most once every
    /// <see cref="PollMilliseconds"/> by <paramref name="now"/>, so the key seldom has to wait. The map is read only
    /// when a poll is due.</summary>
    public void Poll(Func<int?> map, long now)
    {
        ArgumentNullException.ThrowIfNull(map);
        lock (gate)
        {
            if (polledAt is { } last && now - last < PollMilliseconds)
            {
                return;
            }
            polledAt = now;
        }
        _ = toWorld.Loading;
        if (map() is { } id && fieldOf(id) is { } file)
        {
            _ = points.For(file.A, file.B);
            story?.Poll(file.A, file.B);
            if (exits is { } fallback && (fallback.IsOn() || story?.IsOn() == true))
            {
                _ = fallback.Exits.For(file.A, file.B);
            }
        }
    }

    /// <summary>The nearest marker or route waypoint for the current objective on map <paramref name="map"/>, from the player
    /// at <paramref name="pose"/>, or what to say when there is none.</summary>
    public ObjectiveAnswer Find(int? map, FieldPose pose) => Find(map, pose, route: true);

    // As Find; the story guess plans routes only with route, so the sonar's ask stays cheap.
    private ObjectiveAnswer Find(int? map, FieldPose pose, bool route)
    {
        if (objectives() is not { } table || MainMissionFlags.CurrentIndex(storyFlag, table) is not { } row)
        {
            return new(null, NoObjectiveText);
        }
        if (map is not { } id || fieldOf(id) is not { } file)
        {
            return new(null, NotReadyText);
        }
        var (a, b) = file;
        var field = MapIconPoints.FieldName(a, b);
        // The targets valid for the story's step (#1582): the open waypoints' route's next point (WaypointRoute; a height
        // is the floor routes aim for), and the row's markers here while no gate on them is shut.
        var open = waypoints.Where(waypoint => waypoint.Field == field && waypoint.Row == row &&
                (waypoint.Gate is not { } waits || waits.IsOpen(storyFlag))).ToList();
        var places = new List<(float X, float? Y, float Z)>();
        if (progress.Next(open, pose) is { } next)
        {
            places.Add((next.X, next.Y, next.Z));
        }
        var loaded = points.For(a, b);
        if (loaded is null && points.Loading(a, b) && places.Count == 0)
        {
            return new(null, LoadingText);
        }
        var markers = MarkersOpen(field, row) ? Markers(loaded, row).ToList() : [];
        var spot = new MapSpot(id, field, pose.Y);
        foreach (var marker in markers)
        {
            if (toWorld.ToWorld(spot, marker.X, marker.Y) is { } world)
            {
                places.Add((world.X, null, world.Z));
            }
        }
        if (places.Count == 0 && loaded is not null && markers.Count == 0 &&
            (StoryAnswer(id, file, pose, route) ?? ExitAnswer(id, file, pose, row)) is { } exit)
        {
            return exit;
        }
        if (places.Count == 0)
        {
            return new(null, markers.Count > 0 ? toWorld.Loading ? LoadingText : NotReadyText
                : loaded is { Points.Count: 0 } ? NoPointsText : NoMarkerText);
        }
        var (x, y, z) = places.MinBy(place => Ground(pose, place.X, place.Z));
        if (WaypointRoute.SameFloor(pose, y) && Beacon.Arrived(Math.Sqrt(Ground(pose, x, z)), inReach: false))
        {
            return new(null, ArrivedText);
        }
        return new(new BeaconTarget(new FieldUnit(FieldKind.Person, x, y ?? pose.Y, z, TargetName), null), null);
    }

    // With the fallback on (#1215): the exit that leads on, "loading" while the field's exits are read, or null to say
    // what is said without it.
    private ObjectiveAnswer? ExitAnswer(int map, (int A, int B) file, FieldPose pose, int row)
    {
        if (exits is not { } fallback || !fallback.IsOn())
        {
            return null;
        }
        if (fallback.Exits.For(file.A, file.B) is not { } found)
        {
            return fallback.Exits.Loading(file.A, file.B) ? new(null, LoadingText) : null;
        }
        if (LeadingOn(found, map, pose, row) is not { } exit)
        {
            return null;
        }
        return Beacon.Arrived(Math.Sqrt(Ground(pose, exit.X, exit.Z)), inReach: false)
            ? new(null, ArrivedText)
            : new(new BeaconTarget(new FieldUnit(FieldKind.Person, exit.X, exit.Y, exit.Z, FieldExits.TargetName), null), null);
    }

    // With the story guess on (#652): its trigger here (a door into another map named as the exit), else the open exit
    // into a field holding the next triggers; null to fall back to the current behaviour.
    private ObjectiveAnswer? StoryAnswer(int map, (int A, int B) file, FieldPose pose, bool route)
    {
        if (story?.Pick(map, file, new(pose.X, pose.Y, pose.Z), storyFlag, route) is not { } pick)
        {
            return null;
        }
        if (pick.Trigger is not null)
        {
            var name = pick.Exit ? FieldExits.TargetName : TargetName;
            return Beacon.Arrived(Math.Sqrt(Ground(pose, pick.Place.X, pick.Place.Z)), inReach: false) ? new(null, ArrivedText)
                : new(new BeaconTarget(new FieldUnit(FieldKind.Person, pick.Place.X, pick.Place.Y, pick.Place.Z, name), null), null);
        }
        bool Toward(int to) => fieldOf(to) is { } next && pick.Toward.Contains(MapIconPoints.FieldName(next.A, next.B));
        if (exits?.Exits.For(file.A, file.B) is not { } found || !found.Any(exit => FieldExits.IsOpen(exit, storyFlag) && Toward(exit.To.Map)) ||
            FieldExits.LeadingOn(found, map, pose.X, pose.Z, storyFlag, Toward) is not { } leads)
        {
            return null;
        }
        return Beacon.Arrived(Math.Sqrt(Ground(pose, leads.X, leads.Z)), inReach: false) ? new(null, ArrivedText)
            : new(new BeaconTarget(new FieldUnit(FieldKind.Person, leads.X, leads.Y, leads.Z, FieldExits.TargetName), null), null);
    }

    // The open exit that leads on (FieldExits.LeadingOn), preferring one into a field with a marker for the row, else by
    // the look-ahead rule (#1593) a later row's target; markers are read on the first ask, so it holds from the next.
    private FieldExit? LeadingOn(IReadOnlyList<FieldExit> found, int map, FieldPose pose, int row)
    {
        bool Marked(int to) => fieldOf(to) is { } next && Markers(points.For(next.A, next.B), row).Any();
        var later = ahead is null || found.Any(exit => Marked(exit.To.Map)) ? null : ahead.Later(row, objectives());
        return FieldExits.LeadingOn(found, map, pose.X, pose.Z, storyFlag, later is null ? Marked
            : to => fieldOf(to) is { } next && later.Contains(MapIconPoints.FieldName(next.A, next.B)));
    }

    /// <summary>The exit that leads on, as a nearby exit for the sonar's exit voice to prefer over the nearest door
    /// (#1215): only with the fallback's setting on and while the objective key would guide to it, else null.</summary>
    public FieldUnit? ExitLeadingOn(int? map, FieldPose pose)
    {
        if (exits is not { } fallback || !fallback.IsOn() || Find(map, pose, route: false).Target?.Unit is not { Name: FieldExits.TargetName } exit)
        {
            return null;
        }
        return new FieldUnit(FieldKind.Door, exit.X, exit.Y, exit.Z, FieldExits.TargetName, Id: "exit-leads-on",
            Called: NearbyKind.Exit);
    }

    /// <summary>The Debug log record for a marker walk (#652): what asked (<paramref name="why"/>), the map and its
    /// field, the player's world position, the objective's row and flag, the dungeon mission flags and each kind-5
    /// point's row flag (<see cref="DungeonMissionFlags"/>, #1097), whether the field has a conversion, its
    /// waypoints for the row, and every icon point of the field, raw. Numbers only.</summary>
    public string Describe(string why, int? map, FieldPose? pose)
    {
        ArgumentNullException.ThrowIfNull(why);
        var (row, flag) = CurrentRow();
        var file = map is { } id ? fieldOf(id) : null;
        var field = file is { } named ? MapIconPoints.FieldName(named.A, named.B) : "?";
        var loaded = file is { } read ? points.For(read.A, read.B) : null;
        var state = file is not { } asked ? "no field" : loaded is not null ? MapIconPoints.Describe(loaded.Points) :
            points.Loading(asked.A, asked.B) ? "loading" : "unreadable";
        MapSpot? spot = map is { } mapId && file is not null ? new(mapId, field, pose?.Y) : null;
        var conversion = spot is { } where ? toWorld.Describe(where) : "none";
        var written = waypoints.Count(waypoint => waypoint.Field == field && waypoint.Row == row);
        var player = Player(pose);
        var world = spot is { } converted && file is { } walked && row is { } current
            ? World(converted, walked, Markers(loaded, current), pose?.Y ?? 0)
            : "none";
        return string.Create(CultureInfo.InvariantCulture,
            $"objective {why} map={map?.ToString(CultureInfo.InvariantCulture) ?? "?"} field={field} player={player} row={row?.ToString(CultureInfo.InvariantCulture) ?? "?"} flag={flag} dungeonFlags={DungeonMissionFlags.Top(storyFlag)} kind5={DungeonMissionFlags.Points(loaded?.Points, storyFlag)} conversion={conversion} waypoints={written} variant1={loaded?.HasVariant == true} points={state} world={world}{Exits(file, map, pose, row)}{(story is null ? "" : " story=" + story.Describe(map, file, pose is { } p ? new(p.X, p.Y, p.Z) : null, storyFlag))}");
    }

    /// <summary>The Debug record key's line (#652, #1097): the map, its field, the objective's row and flag and the
    /// player's position, as <see cref="Describe"/> reads them, and the dungeon flags, then a <c>waypoints.json</c> entry
    /// for the row at the player's <c>x, z</c>, to paste into the file after a by-ear session. The line starts with
    /// <paramref name="kind"/>: the scene-start candidate's is its own (#652). No other read.</summary>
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

    /// <summary>The <paramref name="map"/>'s field and the objective's row, flag and dungeon flags, as
    /// <see cref="Record"/> logs them, for the Debug trail (#652).</summary>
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

    // " exits=collision_002->151/0@(9409,2300,-19199)[done 0x292e=0 open]" with the fallback (#1215): "off" with its
    // setting off, "loading" or "unreadable"; then " leadsOn=<volume>" or "none" with a pose and a row; nothing without it.
    private string Exits((int A, int B)? file, int? map, FieldPose? pose, int? row)
    {
        if (exits is not { } fallback)
        {
            return "";
        }
        var found = fallback.IsOn() && file is { } asked ? fallback.Exits.For(asked.A, asked.B) : null;
        var state = !fallback.IsOn() ? "off" : file is not { } at ? "no field"
            : found is not null ? FieldExits.Describe(found, storyFlag)
            : fallback.Exits.Loading(at.A, at.B) ? "loading" : "unreadable";
        var leads = found is not null && map is { } id && pose is { } where && row is { } current
            ? " leadsOn=" + (LeadingOn(found, id, where, current)?.Volume ?? "none")
            : "";
        return " exits=" + state + leads;
    }

    // Each marker's world point and its distance to the nearest walkable cell's middle: (1045,295)->(-3,16589)r=12,
    // r=? while the walk graph loads, r=far past ResidualCells; "none" with no marker.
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
                : graph.NearestCell(new Vector3(at.X, height, at.Z), float.MaxValue, ResidualCells) is { } cell
                    ? Vector2.Distance(new(at.X, at.Z), new(graph.Centre(cell).X, graph.Centre(cell).Z))
                        .ToString("0", CultureInfo.InvariantCulture)
                    : "far";
            return point + string.Create(CultureInfo.InvariantCulture, $"({at.X:0.#},{at.Z:0.#})r={residual}");
        }).ToList();
        return entries.Count == 0 ? "none" : string.Join(' ', entries);
    }

    /// <summary>Every icon point of map <paramref name="map"/>'s field that converts to world from a player at height
    /// <paramref name="height"/>, for the map cursor (#877): its ground position and whether it is a marker of the
    /// current objective. Empty while the field's points or its conversion load, or for an unknown map. Kind 4's meaning
    /// is known and kind 5's fits one capture (docs/findings/objective-map-icon-points-static.md); the other kinds are
    /// <c>[NEEDS VERIFICATION]</c>.</summary>
    public IReadOnlyList<(float X, float Z, bool Objective)> Marks(int? map, float height)
    {
        if (map is not { } id || fieldOf(id) is not { } file || points.For(file.A, file.B) is not { } loaded)
        {
            return [];
        }
        var row = objectives() is { } table ? MainMissionFlags.CurrentIndex(storyFlag, table) : null;
        var dungeon = DungeonMissionFlags.CurrentRow(storyFlag);
        var spot = new MapSpot(id, MapIconPoints.FieldName(file.A, file.B), height);
        var open = row is not { } current || MarkersOpen(spot.Field, current);
        var marks = new List<(float X, float Z, bool Objective)>();
        foreach (var point in loaded.Points)
        {
            if (toWorld.ToWorld(spot, point.X, point.Y) is { } world)
            {
                marks.Add((world.X, world.Z, open && Marks(point, row, dungeon)));
            }
        }
        return marks;
    }

    // Whether no marker gate on field's markers for row is shut (#1582).
    private bool MarkersOpen(string field, int row) => markerGates.All(
        marker => marker.Field != field || marker.Row != row || marker.Gate.IsOpen(storyFlag));

    private IEnumerable<MapIconPoint> Markers(FieldIconPoints? loaded, int row)
    {
        if (loaded is null)
        {
            return [];
        }
        var dungeon = DungeonMissionFlags.CurrentRow(storyFlag);
        return loaded.Points.Where(point => Marks(point, row, dungeon));
    }

    // A kind-4 point of the field mission row, or a kind-5 point of the dungeon mission row (#1097).
    private static bool Marks(MapIconPoint point, int? row, int? dungeon) =>
        (point.Kind == MapIconPoints.MissionKind && point.Index == row) ||
        (point.Kind == DungeonMissionFlags.Kind && point.Index == dungeon);

    private static double Ground(FieldPose pose, float x, float z)
    {
        var dx = x - pose.X;
        var dz = z - pose.Z;
        return (dx * dx) + (dz * dz);
    }
}
