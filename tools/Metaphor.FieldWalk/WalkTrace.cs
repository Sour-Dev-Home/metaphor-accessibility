using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using Metaphor.Core.Navigation;

namespace Metaphor.FieldWalk;

/// <summary>One line of a walk's trace (#2401): a step of the walk, where it was and what happened. <c>Event</c> is
/// <c>walk</c> (the first line: <c>Text</c> names the walk, <c>Player</c> and <c>Reached</c> say how it ended, <c>Why</c>
/// why it failed), <c>start</c>, <c>move</c>, <c>bump</c>, <c>replan</c> (a sidestep, or asking the mod for the nearest
/// door), <c>act</c>, <c>crossing</c> (a hop the walk assumed), <c>give-up</c>, <c>reached</c> (the goal's flag is set)
/// or <c>end</c>.</summary>
public sealed record TraceStep(
    string Event, int N, long Ms, int Map, float X, float Y, float Z, string? Text = null, string? Player = null,
    bool? Reached = null, string? Why = null);

/// <summary>A place on a trace's map file: a door, exit, person or action spot of the world model, and where it leads or
/// lands.</summary>
public sealed record TraceThing(
    string Id, string Kind, float X, float Y, float Z, string? Name, float Radius, int? LeadsMap, float? ToX, float? ToZ);

/// <summary>A floor square of <see cref="WalkTrace.Square"/> units: its column and row, and its height.</summary>
public sealed record TraceSquare(int I, int J, int Y);

/// <summary>One map's file in a trace folder: its floor, as squares from the navmesh or as the hand-made ground's
/// rectangles (<c>[minX, minZ, maxX, maxZ, y]</c>), and its things.</summary>
public sealed record TraceMap(
    int Map, string Name, int Square, IReadOnlyList<TraceSquare> Floor, IReadOnlyList<float[]> Rects,
    IReadOnlyList<TraceThing> Things);

/// <summary>Writes a walk's trace to a folder (#2401), for <c>tools/Metaphor.WalkView</c>: <c>&lt;walk&gt;.jsonl</c>, one
/// <see cref="TraceStep"/> a line, and <c>map-&lt;id&gt;.json</c>, a <see cref="TraceMap"/>, for each map the walk
/// visited. It only records what <see cref="WalkSession"/> already kept; it changes nothing in how the walk moves. The
/// floor is derived from the game's navmesh, so the folder stays git-ignored (<c>out/</c>).</summary>
public sealed class WalkTrace(string folder)
{
    /// <summary>The size, in game units, of a floor square.</summary>
    public const int Square = 100;

    /// <summary>The least distance, in game units, between two <c>move</c> lines on a map.</summary>
    public const float MoveUnits = 50;

    /// <summary>The longest gap, in milliseconds, in which a second bump on a map is the same stop as the first.</summary>
    public const long BumpMilliseconds = 1000;

    private const int Level = 40;

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>The folder the trace is written to.</summary>
    public string Folder { get; } = folder;

    /// <summary>The file name's stem for the walk <paramref name="fixture"/> names, such as <c>row-5</c>.</summary>
    public static string Slug(string fixture)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        return new string([.. fixture.Select(c => char.IsAsciiLetterOrDigit(c) ? char.ToLowerInvariant(c) : '-')]);
    }

    /// <summary>Writes <paramref name="session"/>'s walk, whose result is <paramref name="summary"/>, and the map files of
    /// the maps it visited.</summary>
    public void Write(WalkSummary summary, WalkSession session)
    {
        ArgumentNullException.ThrowIfNull(summary);
        ArgumentNullException.ThrowIfNull(session);
        Directory.CreateDirectory(Folder);
        var steps = Steps(summary, session);
        File.WriteAllLines(
            Path.Combine(Folder, Slug(summary.Fixture) + ".jsonl"), steps.Select(step => JsonSerializer.Serialize(step, Json)));
        foreach (var map in steps.Select(step => step.Map).Distinct().Select(id => session.Game.World.Map(id)).OfType<WorldMap>())
        {
            File.WriteAllText(Path.Combine(Folder, $"map-{map.Id}.json"), JsonSerializer.Serialize(MapOf(map), Json));
        }
    }

    /// <summary>The steps of the walk: its poses thinned to <see cref="MoveUnits"/>, merged by time with its bumps,
    /// replans, crossings and giving up, framed by the <c>walk</c> line and the <c>end</c>.</summary>
    public static IReadOnlyList<TraceStep> Steps(WalkSummary summary, WalkSession session)
    {
        ArgumentNullException.ThrowIfNull(summary);
        ArgumentNullException.ThrowIfNull(session);
        var game = session.Game;
        var steps = new List<TraceStep>();
        void Add(string name, long ms, int map, float x, float y, float z, string? text = null) =>
            steps.Add(new(name, steps.Count, ms, map, Round(x), Round(y), Round(z), text));
        var first = session.Path.Count > 0 ? session.Path[0] : new WalkPose(0, game.Map.Id, game.X, game.Y, game.Z, 0);
        steps.Add(new("walk", 0, 0, first.Map, Round(first.X), Round(first.Y), Round(first.Z), summary.Fixture, summary.Player,
            summary.Reached, summary.Why));
        Add("start", first.Ms, first.Map, first.X, first.Y, first.Z);
        var (events, next, last) = (Events(session), 0, first);
        foreach (var pose in session.Path.Skip(1))
        {
            for (; next < events.Count && events[next].Ms <= pose.Ms; next++)
            {
                var e = events[next];
                Add(e.Kind, e.Ms, e.Map, e.X, e.Y, e.Z, e.Text);
            }
            if (pose.Map != last.Map || Vector3.Distance(new(pose.X, pose.Y, pose.Z), new(last.X, last.Y, last.Z)) >= MoveUnits)
            {
                Add("move", pose.Ms, pose.Map, pose.X, pose.Y, pose.Z);
                last = pose;
            }
        }
        foreach (var e in events.Skip(next))
        {
            Add(e.Kind, e.Ms, e.Map, e.X, e.Y, e.Z, e.Text);
        }
        if (session.Reached)
        {
            Add("reached", session.Elapsed, game.Map.Id, game.X, game.Y, game.Z, "the goal's flag is set");
        }
        Add("end", session.Elapsed, game.Map.Id, game.X, game.Y, game.Z);
        return steps;
    }

    /// <summary><paramref name="map"/> as a trace map file: its navmesh floor in squares of <see cref="Square"/>, and its
    /// ground's rectangles.</summary>
    public static TraceMap MapOf(WorldMap map)
    {
        ArgumentNullException.ThrowIfNull(map);
        var floor = map.Surface is NavSurface { Graph: { } graph } ? Squares(graph) : [];
        float[][] rects = [.. map.Ground.Select(g => new[] { g.MinX, g.MinZ, g.MaxX, g.MaxZ, g.Y })];
        return new(map.Id, map.Name, Square, floor, rects, [.. map.Things.Select(Thing)]);
    }

    // The bumps, replans, crossings and giving up of the transcript, a run of bumps close in time as one.
    private static List<(string Kind, long Ms, int Map, float X, float Y, float Z, string Text)> Events(WalkSession session)
    {
        var events = new List<(string Kind, long Ms, int Map, float X, float Y, float Z, string Text)>();
        foreach (var entry in session.Transcript)
        {
            var kind = entry switch
            {
                { Kind: EntryKind.Cue } when entry.Text.StartsWith("hold Bump", StringComparison.Ordinal) => "bump",
                { Kind: EntryKind.Act } when entry.Text.StartsWith("gives up", StringComparison.Ordinal) => "give-up",
                { Kind: EntryKind.Act } when entry.Text.StartsWith("assumed crossing", StringComparison.Ordinal) => "crossing",
                { Kind: EntryKind.Act } when entry.Text.Contains("sidesteps", StringComparison.Ordinal) ||
                    entry.Text.Contains("guide to the nearest door", StringComparison.Ordinal) => "replan",
                { Kind: EntryKind.Act } => "act",
                _ => null,
            };
            if (kind is null ||
                (kind == "bump" && events is [.., { Kind: "bump" } before] && before.Map == entry.Map && entry.Ms - before.Ms <= BumpMilliseconds))
            {
                continue;
            }
            events.Add((kind, entry.Ms, entry.Map, entry.X, entry.Y, entry.Z, kind == "bump" ? "bumped into a wall" : entry.Text));
        }
        return events;
    }

    // The squares the graph's walkable cells fall in, lowest floor first so a higher one paints over it: a square's height
    // is its highest cell, and a floor is a band of Level units.
    private static List<TraceSquare> Squares(WalkGraph graph)
    {
        var squares = new SortedDictionary<(int Band, int I, int J), int>();
        for (var t = 0; t < graph.File.Tiles.Count; t++)
        {
            var tile = graph.File.Tiles[t];
            for (var x = 0; x < tile.Width; x++)
            {
                for (var y = 0; y < tile.Height; y++)
                {
                    var cell = new NavCell(t, x, y);
                    if (!graph.IsWalkable(cell))
                    {
                        continue;
                    }
                    var centre = graph.Centre(cell);
                    var key = ((int)MathF.Floor(centre.Y / Level), (int)MathF.Floor(centre.X / Square), (int)MathF.Floor(centre.Z / Square));
                    squares[key] = squares.TryGetValue(key, out var top) ? Math.Max(top, (int)centre.Y) : (int)centre.Y;
                }
            }
        }
        return [.. squares.Select(square => new TraceSquare(square.Key.I, square.Key.J, square.Value))];
    }

    private static TraceThing Thing(PlacedThing thing)
    {
        var to = thing.Lands ?? thing.Leads;
        return new(thing.Id, thing.Kind.ToString().ToLowerInvariant(), Round(thing.X), Round(thing.Y), Round(thing.Z), thing.Name,
            thing.Radius, thing.Leads?.Map, to is null ? null : Round(to.X), to is null ? null : Round(to.Z));
    }

    private static float Round(float value) => MathF.Round(value, 1);
}
