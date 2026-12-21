using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Numerics;
using Metaphor.Core.Input;
using Metaphor.Core.Navigation;
using Metaphor.Core.Settings;

namespace Metaphor.Features.Field;

/// <summary>Where the player pushed and didn't move while the beacon guides (#2462, a backstop for what the walking map
/// misses): each <see cref="BlockedBump"/> the bump detection hands on (its thud and rumble unchanged, and nothing said,
/// since they already say it) marks the spot just ahead of the player, one agent radius and a cell along their facing,
/// as blocked by <see cref="SpotGraphs"/> for this area visit, writes it to <c>log</c> (dev mode) with the map, field
/// file and position, so the map data can be fixed later, and plans the beacon's route again around it through
/// <c>replan</c>. Left out: a bump whose spot ahead is no walkable cell of the graph <c>graphs</c> last made of the map
/// (the one routes use, made off the game's thread, <see cref="StraightWalks.Graph"/>): a known wall or prop; one
/// within the agent radius of a spot already marked; and one with a person or a door within
/// <see cref="UnitReach"/> of the spot, since they move or open (the blocked bump fires against people too); and one
/// near a spot forgotten this visit for cutting the route (<see cref="Forget"/>). Only while
/// <c>on</c> and <c>guiding</c> say so; the spots go when the map changes, read on each keyboard read. The radius is the
/// file's own; the cell more and the reach are ours, to tune by ear [NEEDS VERIFICATION by ear].</summary>
[FeatureSetting<WalkFeature>(WalkFeature.RouteAroundStuck)]
public sealed class StuckSpots(
    IFieldReads field, Func<bool> on, Func<bool> guiding, Func<int, (int A, int B)?> fileOf,
    Func<int, int, WalkGraph?> graphs, Action<Vector3> replan, Action<string>? log) : IInputControls
{
    /// <summary>How near the spot a person or a door leaves a bump out: <see cref="BumpRecorder.DoorReach"/>.</summary>
    public const float UnitReach = BumpRecorder.DoorReach;

    private readonly Lock gate = new();
    private int? visit;
    private (int A, int B)? visitFile;
    private Vector3[] spots = [];
    // The spots forgotten this visit for cutting the route: never marked again, so a narrow way isn't cut each bump.
    private List<Vector3> dropped = [];

    /// <summary>The spots marked on field file <c>f_&lt;a&gt;_&lt;b&gt;</c> this visit, as <see cref="SpotGraphs"/> asks
    /// for them: a new list on each change, and none while off. Safe from any thread.</summary>
    public IReadOnlyList<Vector3> For(int a, int b)
    {
        if (!on())
        {
            return [];
        }
        lock (gate)
        {
            return visitFile == (a, b) ? spots : [];
        }
    }

    /// <summary>A blocked bump of <paramref name="pose"/> on map <paramref name="map"/>: marks the spot ahead and plans
    /// again when it is news. A failed read marks nothing.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "A failed read must never reach the game; it marks nothing.")]
    public void Bumped(int? map, FieldPose pose)
    {
        try
        {
            if (!on() || !guiding() || map is not { } id || fileOf(id) is not { } file || graphs(file.A, file.B) is not { } graph)
            {
                return;
            }
            Visit(id, file);
            var radius = graph.File.WalkableRadius > 0 ? graph.File.WalkableRadius : NavRoutePlanner.AvoidRadius;
            var ahead = radius + graph.File.CellSize;
            var spot = new Vector3(
                pose.X + (float)(Math.Sin(pose.Heading) * ahead), pose.Y, pose.Z + (float)(Math.Cos(pose.Heading) * ahead));
            if (graph.CellAt(spot, PropFootprints.FloorReach) is null || NearUnit(spot))
            {
                return;
            }
            lock (gate)
            {
                if (spots.Concat(dropped).Any(marked => Vector2.Distance(new(marked.X, marked.Z), new(spot.X, spot.Z)) <= radius))
                {
                    return;
                }
                spots = spots.Append(spot).ToArray();
            }
            log?.Invoke(string.Create(CultureInfo.InvariantCulture,
                $"beacon stuck map={id} file={BumpLogFile.FieldName(file.A, file.B)} at=({pose.X:0.#},{pose.Y:0.#},{pose.Z:0.#}) blocked=({spot.X:0.#},{spot.Z:0.#})"));
            replan(spot);
        }
        catch (Exception)
        {
            // A failed read must never reach the game; it marks nothing.
        }
    }

    /// <inheritdoc/>
    public int Pad(int pad, int buttons, bool made) => buttons;

    /// <summary>Forgets the spots once the map has changed.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "A failed read must never reach the game; it keeps the spots.")]
    public IReadOnlyList<int> Keys(IReadOnlyList<int> keys)
    {
        try
        {
            if (on() && field.MapId() is { } map)
            {
                Visit(map, null);
            }
        }
        catch (Exception)
        {
            // A failed read must never reach the game; the spots stay until a read succeeds.
        }
        return keys;
    }

    /// <summary>Takes this visit's spots on map <paramref name="mapId"/> away and gives them, none while off: a route the
    /// spots cut off is planned again without them (<see cref="StuckRoutePlanner"/>), then <see cref="Settle"/>d. Safe
    /// from any thread.</summary>
    public IReadOnlyList<Vector3> Forget(int? mapId)
    {
        if (!on())
        {
            return [];
        }
        IReadOnlyList<Vector3> forgotten;
        lock (gate)
        {
            if (mapId is null || visit != mapId || spots.Length == 0)
            {
                return [];
            }
            (forgotten, spots) = (spots, []);
        }
        return forgotten;
    }

    /// <summary>After <see cref="Forget"/>: keeps <paramref name="forgotten"/> forgotten, never to be marked again this
    /// visit, when the route without them was found; else marks them again.</summary>
    public void Settle(int? mapId, IReadOnlyList<Vector3> forgotten, bool found)
    {
        ArgumentNullException.ThrowIfNull(forgotten);
        lock (gate)
        {
            if (visit != mapId)
            {
                return;
            }
            if (found)
            {
                dropped.AddRange(forgotten);
            }
            else
            {
                spots = spots.Concat(forgotten).ToArray();
            }
        }
        if (found)
        {
            log?.Invoke(string.Create(CultureInfo.InvariantCulture,
                $"beacon stuck spots forgotten map={mapId} count={forgotten.Count}: they cut the route"));
        }
    }

    // Whether a person or a door stands within UnitReach of spot; an unread view counts as one, marking nothing.
    private bool NearUnit(Vector3 spot) =>
        field.Read() is not { } view || view.Units.Any(unit => unit.Kind is FieldKind.Person or FieldKind.Door &&
            MathF.Abs(unit.Y - spot.Y) <= PropFootprints.FloorReach &&
            Vector2.Distance(new(unit.X, unit.Z), new(spot.X, spot.Z)) <= UnitReach);

    // Starts a new visit, with no spots, when map is another than the visit's; a bump names the visit's file.
    private void Visit(int map, (int A, int B)? file)
    {
        lock (gate)
        {
            if (visit != map)
            {
                (visit, visitFile, spots, dropped) = (map, null, [], []);
            }
            visitFile = file ?? visitFile;
        }
    }
}

/// <summary><c>routes</c>, planning again without <c>stuck</c>'s spots when they leave no route (#2462), and keeping
/// that plan when it finds one: a spot marked in a narrow way, or against something that has since moved, must never
/// cost the way on.</summary>
public sealed class StuckRoutePlanner(IRoutePlanner routes, StuckSpots stuck) : IRoutePlanner
{
    /// <inheritdoc/>
    public RoutePlan Plan(int? mapId, Vector3 start, Vector3 target) =>
        Plan(mapId, start, target, null, floorKnown: false, floor: null);

    /// <inheritdoc/>
    public RoutePlan Plan(int? mapId, Vector3 start, Vector3 target, Vector3? avoid) =>
        Plan(mapId, start, target, avoid, floorKnown: false, floor: null);

    /// <inheritdoc/>
    public RoutePlan Plan(int? mapId, Vector3 start, Vector3 target, Vector3? avoid, bool floorKnown) =>
        Plan(mapId, start, target, avoid, floorKnown, floor: null);

    /// <inheritdoc/>
    public RoutePlan Plan(int? mapId, Vector3 start, Vector3 target, Vector3? avoid, bool floorKnown, FloorSpan? floor)
    {
        var plan = routes.Plan(mapId, start, target, avoid, floorKnown, floor);
        if (plan.Outcome is not (RouteOutcome.NoPath or RouteOutcome.OffMesh) || stuck.Forget(mapId) is not { Count: > 0 } forgotten)
        {
            return plan;
        }
        // Kept only when it finds what the spots cut off: a lead part of the way (#2021) is no better without them.
        var without = routes.Plan(mapId, start, target, avoid, floorKnown, floor);
        var found = without.Outcome == RouteOutcome.Found;
        stuck.Settle(mapId, forgotten, found);
        return found ? without : plan;
    }

    /// <inheritdoc/>
    public bool Straight(int? mapId, Vector3 start, Vector3 goal) => routes.Straight(mapId, start, goal);

    /// <inheritdoc/>
    public bool StraightAim => routes.StraightAim;
}
