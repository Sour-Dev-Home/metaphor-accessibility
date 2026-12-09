using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Numerics;
using Metaphor.Core.Navigation;

namespace Metaphor.Features.Field;

/// <summary>Dev mode only (#1869 item 5): on entering a map, once it has settled, reads the units around the player
/// and logs each one the world model has no object for, plus a count line, so new maps validate as they're played. It
/// sees only the units the game has loaded around the player, not the whole map. Made only with the message log, which
/// dev mode alone has (<see cref="For"/>); it reads what the nearby list reads, through the game's field reads, with
/// both opt-in lists whatever their settings, and speaks nothing. A unit agrees with a model object of a matching kind
/// standing within <see cref="Reach"/> across the ground; people who stroll and enemies that patrol may stand farther
/// from their layout spot [NEEDS VERIFICATION].</summary>
public sealed class WorldModelCompare
{
    /// <summary>The least time between two reads.</summary>
    public const long PollMilliseconds = 1000;

    /// <summary>How long after a map change the read waits, for the load to finish.</summary>
    public const long SettleMilliseconds = 2000;

    /// <summary>The most reads the comparison waits for the unit count to hold still.</summary>
    public const int SettleTries = 5;

    /// <summary>How near across the ground a model object must stand to a unit, in field units.</summary>
    public const float Reach = 300;

    /// <summary>The most unmatched units a map logs one by one; the rest are only counted.</summary>
    public const int LineLimit = 32;

    private readonly IFieldReads field;
    private readonly Func<int, WorldObjects?> model;
    private readonly Action<string> log;
    private readonly Func<long> milliseconds;
    private readonly Lock gate = new();
    private long lastPoll = long.MinValue;
    private int? seenMap;
    private long? enteredAt;
    private int lastCount = -1;
    private int tries;

    private WorldModelCompare(IFieldReads field, Func<int, WorldObjects?> model, Action<string> log,
        Func<long> milliseconds)
    {
        this.field = field;
        this.model = model;
        this.log = log;
        this.milliseconds = milliseconds;
    }

    /// <summary>The comparison, or null without <paramref name="log"/>: a player's run, which has no message log, makes
    /// none and reads nothing for it.</summary>
    public static WorldModelCompare? For(Action<string>? log, IFieldReads field, Func<int, WorldObjects?> model,
        Func<long> milliseconds)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(milliseconds);
        return log is null ? null : new WorldModelCompare(field, model, log, milliseconds);
    }

    /// <summary>Reads, when due, whether the map changed, and once it has settled compares and logs it.</summary>
    [SuppressMessage("Design", "CA1031", Justification = "A dev-mode check must never reach the game.")]
    public void Poll()
    {
        lock (gate)
        {
            try
            {
                var now = milliseconds();
                if (lastPoll != long.MinValue && now - lastPoll < PollMilliseconds)
                {
                    return;
                }
                lastPoll = now;
                if (field.MapId() is not { } map)
                {
                    return;
                }
                if (map != seenMap)
                {
                    (seenMap, enteredAt, lastCount, tries) = (map, now, -1, 0);
                    return;
                }
                if (enteredAt is not { } entered || now - entered < SettleMilliseconds || !field.InFreeRoam() ||
                    field.Read() is not { } view)
                {
                    return;
                }
                IReadOnlyList<FieldUnit> units =
                    [.. view.Units, .. field.ReadOptIn(view, OptInLists.Pickups | OptInLists.Objects)];
                if (units.Count != lastCount && ++tries < SettleTries)
                {
                    lastCount = units.Count;
                    return;
                }
                enteredAt = null;
                foreach (var line in Compare(map, model(map), units))
                {
                    log(line);
                }
            }
            catch (Exception e)
            {
                // Said once, and this map isn't tried again, so a broken check shows in the log instead of going quiet.
                if (enteredAt is not null)
                {
                    enteredAt = null;
                    log(string.Create(CultureInfo.InvariantCulture,
                        $"world model: map {seenMap} not checked: {e.GetType().Name}"));
                }
            }
        }
    }

    /// <summary>The lines for map <paramref name="map"/>: each unit the model has no object for (at most
    /// <see cref="LineLimit"/>), then a count line. Doors aren't compared: the model's doors are in
    /// <see cref="FieldLinks"/>, which the door features already check.</summary>
    public static IReadOnlyList<string> Compare(int map, WorldObjects? model, IReadOnlyList<FieldUnit> units)
    {
        ArgumentNullException.ThrowIfNull(units);
        var at = string.Create(CultureInfo.InvariantCulture, $"world model: map {map}");
        if (model is null)
        {
            return [at + " has no released field in the model"];
        }
        var compared = units.Where(u => KindsOf(u.Kind).Count > 0).ToList();
        var unmatched = compared.Where(u => Nearest(model, u) is not { } near || near.Distance > Reach).ToList();
        var lines = unmatched.Take(LineLimit).Select(u => Unmatched(at, model, u)).ToList();
        lines.Add(string.Create(CultureInfo.InvariantCulture,
            $"{at} {model.Field}: {compared.Count} live units, {compared.Count - unmatched.Count} in the model, " +
            $"{unmatched.Count} not; the model has {model.Objects.Count} objects"));
        return lines;
    }

    /// <summary>The model kinds a live unit of <paramref name="kind"/> may be (none for a door).</summary>
    public static IReadOnlyList<string> KindsOf(FieldKind kind) => kind switch
    {
        FieldKind.Person => ["npc"],
        FieldKind.Enemy => ["enemy"],
        FieldKind.Chest => ["chest"],
        FieldKind.Pickup => ["gather"],
        // Not unknown: a field can hold a hundred unclassified objects, and one would stand near almost anything.
        FieldKind.Examinable => ["examine", "trigger"],
        _ => [],
    };

    private static string Unmatched(string at, WorldObjects model, FieldUnit u)
    {
        var line = string.Create(CultureInfo.InvariantCulture,
            $"{at} {model.Field}: live {u.Kind} {u.Id ?? u.Raw} at ({u.X:0.#}, {u.Y:0.#}, {u.Z:0.#}) not in the model");
        return Nearest(model, u) is { } near
            ? line + string.Create(CultureInfo.InvariantCulture,
                $"; nearest {near.Object.Kind} {near.Object.Name} at {near.Distance:0.#}")
            : line;
    }

    private static (WorldObject Object, float Distance)? Nearest(WorldObjects model, FieldUnit unit)
    {
        var kinds = KindsOf(unit.Kind);
        return model.Objects.Where(o => kinds.Contains(o.Kind))
            .Select(o => (Object: o, Distance: Vector2.Distance(new(o.At.X, o.At.Z), new(unit.X, unit.Z))))
            .OrderBy(o => o.Distance)
            .Select(o => ((WorldObject, float)?)o)
            .FirstOrDefault();
    }
}
