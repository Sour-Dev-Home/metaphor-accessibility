using System.Text.Json;
using System.Text.Json.Serialization;

namespace Metaphor.FieldWalk;

/// <summary>A ground rectangle as exported: level at <paramref name="Y"/>, or a ramp rising to
/// <paramref name="YAtMaxZ"/> at <paramref name="MaxZ"/>.</summary>
public sealed record ExportedGround(float MinX, float MinZ, float MaxX, float MaxZ, float Y, float? YAtMaxZ, bool Ramp);

/// <summary>A wall: an edge of the ground with no ground beyond it, from (<paramref name="X1"/>, <paramref name="Z1"/>)
/// to (<paramref name="X2"/>, <paramref name="Z2"/>).</summary>
public sealed record Wall(float X1, float Z1, float X2, float Z2);

/// <summary>A placed thing as exported: <paramref name="Kind"/> is <c>door</c>, <c>exit</c>, <c>examine</c> or
/// <c>trigger</c>.</summary>
public sealed record ExportedThing(string Id, string Kind, float X, float Y, float Z, string? Name, Arrival? Leads, float Radius);

/// <summary>One test map's layout.</summary>
public sealed record ExportedMap(
    int Id, string Name, IReadOnlyList<ExportedGround> Ground, IReadOnlyList<Wall> Walls, IReadOnlyList<ExportedThing> Things);

/// <summary>A point of the mod's route for the objective row.</summary>
public sealed record RoutePoint(int Map, float X, float Z);

/// <summary>The row's target the walk is judged on, with the row's made-up text.</summary>
public sealed record ObjectiveTarget(string? Text, int Map, float X, float Z, float? Y, bool Confirm);

/// <summary>A test map's layout: where the walk starts, the maps, the mod's route and the target.</summary>
public sealed record WalkLayout(Arrival Start, IReadOnlyList<ExportedMap> Maps, IReadOnlyList<RoutePoint> Route, ObjectiveTarget? Objective);

/// <summary>One walk as a single file (#1871): the hand-made test map's layout, the summary, the transcript and the
/// player's path, for replaying the walk outside the tool. Units are the game's; heading in radians, 0 facing +Z and
/// π/2 facing +X, the player's left.</summary>
public sealed record WalkExport(int Format, string Fixture, WalkLayout Layout, WalkSummary Summary,
    IReadOnlyList<TranscriptEntry> Transcript, IReadOnlyList<WalkPose> Path)
{
    /// <summary>The file format's version.</summary>
    public const int FormatVersion = 1;

    /// <summary>The least time between two exported poses; the replay interpolates between them.</summary>
    public const long PoseMilliseconds = 100;

    // A move between two frames longer than this is a jump (a door), not a step: a frame walks a few units.
    private const float JumpUnits = 50;

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>Whether <paramref name="name"/> is one of the hand-made test maps: the only maps an export takes, so
    /// no game map, text or data ever leaves in one. A real map (<see cref="FieldFilesWorld"/>, or ground read from a
    /// walk surface) is never one.</summary>
    public static bool IsHandMade(string name) => TestMaps.All.TryGetValue(name, out var fixture) && IsHandMade(fixture);

    /// <summary>Whether <paramref name="fixture"/> is held in memory with only hand-placed ground.</summary>
    public static bool IsHandMade(FieldFixture fixture) =>
        fixture is { World: InMemoryWorldModel world } && world.Maps.All(map => map.Surface is null);

    /// <summary>Walks hand-made test map <paramref name="name"/> with <paramref name="player"/> and exports it; any
    /// other map is refused.</summary>
    public static WalkExport Of(string name, IWalkPlayer player, long budgetMilliseconds = FieldWalks.DefaultBudgetMilliseconds)
    {
        if (!IsHandMade(name))
        {
            throw new ArgumentException($"{name} is not a hand-made test map; export takes no other", nameof(name));
        }
        var fixture = TestMaps.All[name];
        var report = FieldWalks.Run(name, player, budgetMilliseconds);
        return new(FormatVersion, name, LayoutOf(fixture), report.Summary, report.Transcript, Thin(report.Path ?? []));
    }

    /// <summary>The export as compact JSON.</summary>
    public string ToJson() => JsonSerializer.Serialize(this, Json);

    /// <summary>The walls of <paramref name="ground"/>: each rectangle's edges, less the stretches where other ground
    /// carries on beyond them. Heights are ignored; the test maps join their floors only by ramps.</summary>
    public static IReadOnlyList<Wall> Walls(IReadOnlyList<Ground> ground)
    {
        ArgumentNullException.ThrowIfNull(ground);
        var walls = new List<Wall>();
        foreach (var g in ground)
        {
            Edge(walls, ground, alongZ: true, g.MinX, outward: false, g.MinZ, g.MaxZ);
            Edge(walls, ground, alongZ: true, g.MaxX, outward: true, g.MinZ, g.MaxZ);
            Edge(walls, ground, alongZ: false, g.MinZ, outward: false, g.MinX, g.MaxX);
            Edge(walls, ground, alongZ: false, g.MaxZ, outward: true, g.MinX, g.MaxX);
        }
        return walls;
    }

    private static WalkLayout LayoutOf(FieldFixture fixture) => new(
        fixture.Start,
        [.. fixture.World.Maps.Select(map => new ExportedMap(
            map.Id, map.Name,
            [.. map.Ground.Select(g => new ExportedGround(g.MinX, g.MinZ, g.MaxX, g.MaxZ, g.Y, g.YAtMaxZ, g.YAtMaxZ is not null))],
            Walls(map.Ground),
            [.. map.Things.Select(thing => new ExportedThing(
                thing.Id, thing.Kind.ToString().ToLowerInvariant(), thing.X, thing.Y, thing.Z, thing.Name, thing.Leads, thing.Radius))]))],
        [.. (fixture.Waypoints ?? []).Select(point => new RoutePoint(point.Map, point.X, point.Z))],
        fixture.Goal is { } goal
            ? new(fixture.Objectives is [var first, ..] ? first.Text : null, goal.Map, goal.X, goal.Z, goal.Y, goal.Confirm)
            : null);

    // One edge at `at` (an X when it runs along Z, else a Z) from `from` to `to`, less where other ground goes on.
    private static void Edge(List<Wall> walls, IReadOnlyList<Ground> ground, bool alongZ, float at, bool outward, float from, float to)
    {
        var open = new List<(float From, float To)>();
        foreach (var other in ground)
        {
            var (low, high, spanFrom, spanTo) = alongZ
                ? (other.MinX, other.MaxX, other.MinZ, other.MaxZ)
                : (other.MinZ, other.MaxZ, other.MinX, other.MaxX);
            if (outward ? low <= at && at < high : low < at && at <= high)
            {
                open.Add((Math.Max(from, spanFrom), Math.Min(to, spanTo)));
            }
        }
        var cursor = from;
        foreach (var (start, end) in open.Where(span => span.To > span.From).OrderBy(span => span.From))
        {
            if (start > cursor)
            {
                walls.Add(Segment(alongZ, at, cursor, start));
            }
            cursor = Math.Max(cursor, end);
        }
        if (cursor < to)
        {
            walls.Add(Segment(alongZ, at, cursor, to));
        }
    }

    private static Wall Segment(bool alongZ, float at, float from, float to) =>
        alongZ ? new(at, from, at, to) : new(from, at, to, at);

    /// <summary>The poses of <paramref name="path"/> at least <see cref="PoseMilliseconds"/> apart, keeping the last,
    /// and on each side of a jump (a map change, or a door into the same map) both poses, so a replay never slides
    /// through a wall.</summary>
    public static IReadOnlyList<WalkPose> Thin(IReadOnlyList<WalkPose> path)
    {
        ArgumentNullException.ThrowIfNull(path);
        var kept = new List<WalkPose>();
        for (var i = 0; i < path.Count; i++)
        {
            var pose = path[i];
            if (i > 0 && Jumps(path[i - 1], pose) && kept[^1] != path[i - 1])
            {
                kept.Add(path[i - 1]);
            }
            if (kept.Count == 0 || Jumps(kept[^1], pose) || pose.Ms - kept[^1].Ms >= PoseMilliseconds)
            {
                kept.Add(pose);
            }
        }
        if (path.Count > 0 && kept[^1] != path[^1])
        {
            kept.Add(path[^1]);
        }
        return kept;
    }

    // Farther than a frame's walk: a door, not a step.
    private static bool Jumps(WalkPose from, WalkPose to) =>
        from.Map != to.Map || MathF.Abs(to.X - from.X) + MathF.Abs(to.Z - from.Z) > JumpUnits;
}
