using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Numerics;
using Metaphor.Core;
using Metaphor.Core.Logging;
using Metaphor.Core.Navigation;

namespace Metaphor.Features.Field;

/// <summary>What the story guess picked (#652): a trigger's place on the player's field, or the fields holding the next
/// triggers elsewhere, to head for by the exit that leads on.</summary>
/// <param name="Trigger">The trigger picked, or null when it is elsewhere.</param>
/// <param name="Place">Its volume's centre, with <paramref name="Trigger"/>.</param>
/// <param name="Toward">The fields to head for, when no next trigger is on this field.</param>
/// <param name="Exit">Whether <paramref name="Trigger"/> is a door that loads another map: the way on is through it.
/// </param>
/// <param name="Setting">Those of <paramref name="Toward"/> where a next trigger sets a flag. One that sets none, such as
/// f_0001_001's Col_Action04 at 0x117e, may be a side event (#2023) [NEEDS VERIFICATION].</param>
public sealed record StoryPick(
    StoryTrigger? Trigger, Vector3 Place, IReadOnlySet<string> Toward, bool Exit = false, IReadOnlySet<string>? Setting = null);

/// <summary>The objective key's guess from the live story flags (#652, #1593), only while its setting is on: among the
/// next triggers (<see cref="StoryTriggers.Next"/>), a collision trigger or a placed door (#1619) on the player's field,
/// one that sets its own step flag first, then closest by route, else the fields of the next triggers when none is on this field (a field entry trigger here doesn't
/// count: the player is already in it). A next trigger on this field that can't be placed (a door the data has no
/// position for, or a volume still loading) leaves the guess to the current behaviour, as no open trigger does.</summary>
public sealed class StoryTriggerGuess
{
    private readonly StoryTriggers table;
    private readonly Func<int, int, IReadOnlyDictionary<string, IReadOnlyList<Vector3>>?> volumes;
    private readonly Func<bool> isOn;
    private readonly IRoutePlanner? routes;
    private readonly Func<int, int, IReadOnlyList<FieldDoor>?> doors;

    /// <summary>A guess over <paramref name="table"/> that places collision triggers through <paramref name="volumes"/>
    /// (field <c>f_&lt;a&gt;_&lt;b&gt;</c>'s volume centres by function, null while loading) and door triggers at the
    /// door of their function's name in <paramref name="doors"/> (by default the shipped chapter 1 data,
    /// <see cref="FieldLinks.Doors"/>), on while <paramref name="isOn"/> says so, ranking ties on the field by
    /// <paramref name="routes"/>' walking distance (the straight line without it).</summary>
    public StoryTriggerGuess(
        StoryTriggers table, Func<int, int, IReadOnlyDictionary<string, IReadOnlyList<Vector3>>?> volumes, Func<bool> isOn,
        IRoutePlanner? routes = null, Func<int, int, IReadOnlyList<FieldDoor>?>? doors = null)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(volumes);
        ArgumentNullException.ThrowIfNull(isOn);
        this.table = table;
        this.volumes = volumes;
        this.isOn = isOn;
        this.routes = routes;
        this.doors = doors ?? ((a, b) => FieldLinks.For(a, b)?.Doors);
    }

    /// <summary>Whether the guess's setting is on.</summary>
    public bool IsOn() => isOn();

    /// <summary>Starts reading field <c>f_&lt;a&gt;_&lt;b&gt;</c>'s volumes ahead of a press, with the setting on.</summary>
    public void Poll(int a, int b)
    {
        if (isOn())
        {
            _ = volumes(a, b);
        }
    }

    /// <summary>The pick for a player at <paramref name="start"/> on map <paramref name="map"/>, field
    /// <paramref name="file"/>, by the flags <paramref name="flag"/> reads; null with the setting off, no open trigger, or
    /// a next trigger here that can't be placed. Routes are planned only with <paramref name="route"/>.</summary>
    public StoryPick? Pick(int map, (int A, int B) file, Vector3 start, Func<int, bool?> flag, bool route = true) =>
        Places(map, file, flag) is { } places ? Nearest(map, start, places, route) : null;

    /// <summary>Whether choosing between <paramref name="places"/> plans a route to each: off the game's thread (#2040),
    /// where the mesh and the field's links are safe to read and no game memory is read.</summary>
    public bool PlansRoutes(IReadOnlyList<StoryPick> places)
    {
        ArgumentNullException.ThrowIfNull(places);
        return routes is not null && places.Count > 1;
    }

    /// <summary>What <see cref="Pick"/> chooses between, by the flags <paramref name="flag"/> reads: the next triggers'
    /// places here, or the one pick for the fields to head for; null as <see cref="Pick"/>, never empty. Plans no
    /// route.</summary>
    public IReadOnlyList<StoryPick>? Places(int map, (int A, int B) file, Func<int, bool?> flag)
    {
        ArgumentNullException.ThrowIfNull(flag);
        if (!isOn() || table.Next(flag) is not { Count: > 0 } next)
        {
            return null;
        }
        var field = MapIconPoints.FieldName(file.A, file.B);
        // A field entry trigger here has nothing to walk to: the player is already in its field.
        var here = next.Where(trigger => trigger.Field == field && trigger.Kind != StoryTriggerKind.Entry).ToList();
        if (here.Count == 0)
        {
            var away = next.Where(trigger => trigger.Field != field).Select(trigger => trigger.Field)
                .ToHashSet(StringComparer.Ordinal);
            return away.Count == 0 ? null : [new(null, default, away, Setting: next
                .Where(trigger => trigger.Field != field && trigger.Sets.Count > 0).Select(trigger => trigger.Field)
                .ToHashSet(StringComparer.Ordinal))];
        }
        var placed = volumes(file.A, file.B);
        if (placed is null && here.Any(trigger => trigger.Kind == StoryTriggerKind.Collision))
        {
            // Still loading: a door alone could beat a nearer volume not read yet.
            return null;
        }
        var standing = doors(file.A, file.B) ?? [];
        // Another map of this same field isn't somewhere else.
        var own = FieldLinks.For(file.A, file.B)?.Maps ?? [];
        var nowhere = new HashSet<string>(StringComparer.Ordinal);
        var places = here.SelectMany(trigger => trigger.Kind switch
            {
                StoryTriggerKind.Collision => placed?.GetValueOrDefault(trigger.Function) is { } at
                    ? at.Select(place => new StoryPick(trigger, place, nowhere)) : [],
                StoryTriggerKind.Door => standing.Where(door => door.Name == trigger.Function)
                    .Select(door => new StoryPick(trigger, door.At, nowhere,
                        door.ToMap is { } to && to != map && !own.Contains(to))),
                _ => [],
            })
            .ToList();
        return places.Count == 0 ? null : places;
    }

    /// <summary>The one of <paramref name="places"/> (<see cref="Places"/>) to head for from <paramref name="start"/>.
    /// With <paramref name="route"/> it plans a route to each, off the game's thread (#2040), until
    /// <paramref name="wanted"/> says nobody waits for the answer.</summary>
    public StoryPick Nearest(
        int map, Vector3 start, IReadOnlyList<StoryPick> places, bool route, Func<bool>? wanted = null)
    {
        ArgumentNullException.ThrowIfNull(places);
        // A place a route reaches first; then one that sets its own step flag, which advances the objective, over a
        // nearer one that doesn't (a side event by its flags, [NEEDS VERIFICATION] in play; #652); then the nearest.
        return places.Count == 1 ? places[0] : places.MinBy(pick =>
        {
            var (unrouted, length) = Distance(map, start, pick.Place, route && wanted?.Invoke() != false);
            return (unrouted, pick.Trigger is { } trigger && Advances(trigger) ? 0 : 1, length);
        })!;
    }

    /// <summary>The log's word for the guess: <c>off</c>, <c>none</c>, the trigger and its place, or the fields
    /// it heads for.</summary>
    public string Describe(int? map, (int A, int B)? file, Vector3? start, Func<int, bool?> flag)
    {
        if (!isOn())
        {
            return "off";
        }
        if (map is not { } id || file is not { } at || start is not { } from || Pick(id, at, from, flag, route: false) is not { } pick)
        {
            return "none";
        }
        return pick.Trigger is { } trigger
            ? string.Create(CultureInfo.InvariantCulture, $"{trigger.Id}@({pick.Place.X:0},{pick.Place.Z:0})")
            : "toward " + string.Join(',', pick.Toward.Order(StringComparer.Ordinal));
    }

    // Whether firing the trigger sets the step flag it leads to: the step the objective row is waiting on.
    private static bool Advances(StoryTrigger trigger) => trigger.Step is { } step && trigger.Sets.Contains(step);

    // A found route first, by its length across the ground, then the rest by the straight line across the ground, so a
    // place no route reaches never beats one a route does.
    private (int Unrouted, double Length) Distance(int map, Vector3 start, Vector3 place, bool route)
    {
        if (route && routes?.Plan(map, start, place) is { Outcome: RouteOutcome.Found, Corners.Count: > 0 } plan)
        {
            var length = 0.0;
            var from = start;
            foreach (var corner in plan.Corners)
            {
                length += Vector2.Distance(new(from.X, from.Z), new(corner.X, corner.Z));
                from = corner;
            }
            // One over an action crossing (#2054) comes after every plain route, as when it had none.
            return (plan.Crossings.Count == 0 ? 0 : 1, length);
        }
        return (route && routes is not null ? 2 : 0, Vector2.Distance(new(start.X, start.Z), new(place.X, place.Z)));
    }
}

/// <summary>Each field's script volumes by function (#652): the <c>.hit</c> volumes' centres joined to their
/// <c>.hittbl</c> rows' function names, read from the archive on the thread pool the first time a field is asked for, and
/// kept, as <see cref="FieldExitSource"/> does. A field without both files has none. Thread-safe.</summary>
public sealed class TriggerVolumeSource
{
    private readonly Func<string, int, byte[]?> read;
    private readonly Action<string> log;
    private readonly Func<Func<IReadOnlyDictionary<string, IReadOnlyList<Vector3>>?>, Task<IReadOnlyDictionary<string, IReadOnlyList<Vector3>>?>> run;
    private readonly ConcurrentDictionary<(int A, int B), Task<IReadOnlyDictionary<string, IReadOnlyList<Vector3>>?>> fields = new();

    /// <summary>A source that reads each file through <paramref name="read"/> (the archive path and the largest size to
    /// its bytes, or null when it has none), writes a line per field read to <paramref name="log"/>, and runs each read
    /// with <paramref name="run"/> (on the thread pool unless given).</summary>
    public TriggerVolumeSource(
        Func<string, int, byte[]?> read, Action<string> log,
        Func<Func<IReadOnlyDictionary<string, IReadOnlyList<Vector3>>?>, Task<IReadOnlyDictionary<string, IReadOnlyList<Vector3>>?>>? run = null)
    {
        ArgumentNullException.ThrowIfNull(read);
        ArgumentNullException.ThrowIfNull(log);
        this.read = read;
        this.log = log;
        this.run = run ?? Task.Run;
    }

    /// <summary>A source over the archive <paramref name="open"/> opens read-only, once per file, each read on
    /// <paramref name="background"/> (the thread pool unless given, #1871).</summary>
    public static TriggerVolumeSource FromArchive(Func<Stream> open, Action<string> log, TaskScheduler? background = null)
    {
        ArgumentNullException.ThrowIfNull(open);
        return new((path, max) =>
        {
            using var archive = open();
            return CpkArchive.ReadFile(archive, path, max);
        }, log, BackgroundRun.On<IReadOnlyDictionary<string, IReadOnlyList<Vector3>>?>(background ?? TaskScheduler.Default));
    }

    /// <summary>The volumes of <paramref name="hits"/> by their row's function in <paramref name="rows"/>.</summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<Vector3>> Join(
        IEnumerable<(string Name, float X, float Y, float Z)> hits, IReadOnlyDictionary<string, HitRow> rows)
    {
        ArgumentNullException.ThrowIfNull(hits);
        ArgumentNullException.ThrowIfNull(rows);
        return hits.Where(hit => rows.ContainsKey(hit.Name))
            .GroupBy(hit => rows[hit.Name].Function, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => (IReadOnlyList<Vector3>)[.. group.Select(hit => new Vector3(hit.X, hit.Y, hit.Z))],
                StringComparer.Ordinal);
    }

    /// <summary>Field <c>f_&lt;a&gt;_&lt;b&gt;</c>'s volumes once read, starting the read on the first ask; null while it
    /// runs, and when it failed (said once in the log).</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<Vector3>>? For(int a, int b)
    {
        var task = fields.GetOrAdd((a, b), field => run(() => Load(field.A, field.B)));
        return task.IsCompletedSuccessfully ? task.Result : null;
    }

    [SuppressMessage("Design", "CA1031", Justification = "A failed read leaves the field without volumes; it must not reach the game.")]
    private IReadOnlyDictionary<string, IReadOnlyList<Vector3>>? Load(int a, int b)
    {
        var name = MapIconPoints.FieldName(a, b);
        var started = StepTimer.Start();
        try
        {
            var hitBytes = read(FieldExits.HitPath(a, b), FieldExits.MaxLayoutSize);
            var tableBytes = read(FieldExits.TablePath(a, b), FieldExits.MaxLayoutSize);
            if (hitBytes is null || tableBytes is null)
            {
                log($"objective: {name}: 0 story volumes (no file)");
                return new Dictionary<string, IReadOnlyList<Vector3>>();
            }
            if (FieldExits.ParseHits(hitBytes) is not { } hits || FieldExits.ParseTable(tableBytes) is not { } table)
            {
                log($"objective: {name}: story volumes unreadable");
                return null;
            }
            var volumes = Join(hits, table);
            log(string.Create(CultureInfo.InvariantCulture,
                $"objective: {name}: {volumes.Count} story volume functions {StepTimer.Took(started)}"));
            return volumes;
        }
        catch (Exception e)
        {
            log($"objective: {name}: can't read the story volumes: {e.GetType().Name}");
            return null;
        }
    }
}
