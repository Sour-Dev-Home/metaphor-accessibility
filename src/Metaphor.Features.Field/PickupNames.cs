using System.Globalization;
using System.Text.Json;

namespace Metaphor.Features.Field;

/// <summary>A pickup our data places (#1584): where its gather record stands, its taken bit, and the item its gather
/// table row gives, null for none (a bookshelf access point). <paramref name="Access"/> marks an access point (a row
/// with a prompt label, kind <c>"access"</c>), and <paramref name="Label"/> is its <c>AccessPointName.msg</c> label
/// hash.</summary>
public readonly record struct StaticPickup(
    float X, float Z, int? Bit, int? Item, bool Access = false, string? Label = null);

/// <summary>The pickups of <c>data/fields/*-interactables.json</c> (#1584), written by
/// <c>tools/Metaphor.FieldGeometry --interactables</c> from the game's gather table and layouts on game build
/// 548ddc95… (Steam build 18330018; docs/findings/field-items-chapter1-static.md), by field file name such as
/// <c>f_0150_002</c>. Only ids and positions, never game text.</summary>
public sealed class PickupTable
{
    /// <summary>A file larger than this is skipped, as the names table's (<see cref="NamesTable.MaxFileBytes"/>).</summary>
    public const long MaxFileBytes = 1024 * 1024;

    private readonly Dictionary<string, IReadOnlyList<StaticPickup>> fields;

    private PickupTable(Dictionary<string, IReadOnlyList<StaticPickup>> fields) => this.fields = fields;

    /// <summary>A table with no pickups.</summary>
    public static PickupTable Empty { get; } = new([]);

    /// <summary>Field <paramref name="field"/>'s pickups, empty when the data doesn't hold it.</summary>
    public IReadOnlyList<StaticPickup> In(string field) => fields.GetValueOrDefault(field) ?? [];

    /// <summary>Every <c>*-interactables.json</c> in <paramref name="folder"/>; a missing folder is no pickups, and a
    /// file too large or outside the format is skipped and told to <paramref name="problem"/>.</summary>
    public static PickupTable Load(string folder, Action<string> problem)
    {
        ArgumentNullException.ThrowIfNull(problem);
        if (!Directory.Exists(folder))
        {
            return Empty;
        }
        var all = new Dictionary<string, IReadOnlyList<StaticPickup>>(StringComparer.Ordinal);
        foreach (var path in Directory.EnumerateFiles(folder, "*-interactables.json").Order(StringComparer.Ordinal))
        {
            var name = Path.GetFileName(path);
            try
            {
                if (new FileInfo(path).Length > MaxFileBytes)
                {
                    problem($"{name}: larger than {MaxFileBytes} bytes, skipped");
                    continue;
                }
                foreach (var (field, pickups) in Parse(File.ReadAllText(path)))
                {
                    all[field] = pickups;
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or FormatException)
            {
                problem($"{name}: {e.Message}");
            }
        }
        return all.Count == 0 ? Empty : new(all);
    }

    /// <summary>The table of one file's <paramref name="json"/>.</summary>
    public static PickupTable From(string json) => new(Parse(json));

    private static Dictionary<string, IReadOnlyList<StaticPickup>> Parse(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var fields = new Dictionary<string, IReadOnlyList<StaticPickup>>(StringComparer.Ordinal);
            foreach (var field in document.RootElement.GetProperty("fields").EnumerateArray())
            {
                var pickups = new List<StaticPickup>();
                foreach (var pickup in field.GetProperty("pickups").EnumerateArray())
                {
                    var at = pickup.GetProperty("at");
                    pickups.Add(new(at[0].GetSingle(), at[2].GetSingle(), Number(pickup, "bit"), Item(pickup),
                        Text(pickup, "kind") == "access", Text(pickup, "label")));
                }
                fields[field.GetProperty("field").GetString() ?? throw new FormatException("a field has no name")] =
                    pickups;
            }
            return fields;
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException
            or IndexOutOfRangeException)
        {
            throw new FormatException("not the interactables format: " + e.Message, e);
        }
    }

    private static int? Number(JsonElement pickup, string name) =>
        pickup.GetProperty(name) is { ValueKind: JsonValueKind.Number } value ? value.GetInt32() : null;

    // An optional string, null when absent or not a string.
    private static string? Text(JsonElement pickup, string name) =>
        pickup.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    // "0x4001", or null for none.
    private static int? Item(JsonElement pickup) =>
        pickup.GetProperty("item") is { ValueKind: JsonValueKind.String } value &&
        value.GetString() is { } text && text.StartsWith("0x", StringComparison.Ordinal) &&
        int.TryParse(text.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var id)
            ? id
            : null;
}

/// <summary>The field reads with each pickup said by the item it gives (#1584): "Medicinal Herb, in reach" rather than
/// "Item", only while <see cref="FieldFeature.PickupNames"/> is on. The item is the nearest not-taken pickup of our data
/// (<see cref="PickupTable"/>) in the same field within <see cref="Reach"/> across the ground, and its name the item
/// tables' (the one source #1377's item tags use). No match, no item, or no name keeps "Item". The data's positions
/// stood within 5 units of 58 of 58 sightings on the 2026-12-04c trail (the finding's §3); the names said in play are
/// [NEEDS VERIFICATION] by ear. Testing. Whatever the setting, a pickup that matches an access point giving no item (the
/// study's bookshelves, #1664) is said as something to examine, by its label's words, and dropped when a thing to
/// examine already stands within <see cref="Reach"/>.</summary>
/// <param name="inner">The reads to name.</param>
/// <param name="fileOf">A map id's field file numbers, or null when unknown.</param>
/// <param name="pickups">The data's pickups.</param>
/// <param name="itemName">Item id's name, or null while the tables load or when there's none.</param>
/// <param name="taken">Whether a taken bit is set, or null when unread: a set one's pickup is skipped. The live unit's
/// own bit already drops it from the lists (<see cref="FieldUnit.Taken"/>); this reads a data pickup's bit by number
/// (<see cref="Metaphor.Core.GatherPoint.Taken"/>).</param>
/// <param name="on">Whether the setting is on, read on each read.</param>
/// <param name="labelWords">The words for an <c>AccessPointName.msg</c> label hash, or null when unknown.</param>
public sealed class PickupNamesGate(
    IFieldReads inner, Func<int, (int A, int B)?> fileOf, PickupTable pickups, Func<int, string?> itemName,
    Func<int, bool?> taken, Func<bool> on, Func<string, string?> labelWords) : IFieldReads
{
    /// <summary>How far across the ground, in world units, a pickup may be from the data's point: ten times the 5
    /// units every trail sighting stood within, and under half the gap between any two of a field's pickups in the
    /// shipped data where either gives an item (a test checks it; the study's bookshelves, which give none, stand
    /// closer).</summary>
    public const float Reach = 50f;

    public bool InFreeRoam() => inner.InFreeRoam();

    public bool InputLocked() => inner.InputLocked();

    public FieldView? Read() => inner.Read() is { } view ? Name(view) : null;

    public IReadOnlyList<FieldUnit> ReadOptIn(FieldView around, OptInLists lists) => inner.ReadOptIn(around, lists);

    public int? MapId() => inner.MapId();

    public FieldPose? ReadPose() => inner.ReadPose();

    public string? PlayerLocks() => inner.PlayerLocks();

    private FieldView Name(FieldView view)
    {
        if (!view.Units.Any(unit => unit.Kind == FieldKind.Pickup) || view.MapId is not { } map ||
            fileOf(map) is not { } file ||
            pickups.In(MapIconPoints.FieldName(file.A, file.B)) is not { Count: > 0 } found)
        {
            return view;
        }
        var naming = on();
        var units = new List<FieldUnit>(view.Units.Count);
        var changed = false;
        foreach (var unit in view.Units)
        {
            var match = unit.Kind == FieldKind.Pickup ? Nearest(found, unit) : null;
            if (match is { Access: true, Item: null } point)
            {
                // A bookshelf is read, not picked up (#1664): said as something to examine, unless a thing to examine
                // already stands on it, whatever the setting.
                changed = true;
                if (!view.Units.Any(other => other.Says == NearbyKind.Examine && Within(other, unit)))
                {
                    units.Add(unit with
                    {
                        Kind = FieldKind.Examinable,
                        Name = unit.Name ?? (point.Label is { } label ? labelWords(label) : null),
                    });
                }
                continue;
            }
            if (naming && unit.Name is null && match is { Item: { } item } && itemName(item) is { Length: > 0 } name)
            {
                changed = true;
                units.Add(unit with { Name = name });
                continue;
            }
            units.Add(unit);
        }
        return changed ? view with { Units = units } : view;
    }

    private static bool Within(FieldUnit a, FieldUnit b)
    {
        var dx = a.X - b.X;
        var dz = a.Z - b.Z;
        return (dx * dx) + (dz * dz) <= Reach * Reach;
    }

    private StaticPickup? Nearest(IReadOnlyList<StaticPickup> found, FieldUnit unit)
    {
        StaticPickup? best = null;
        var bestDistance = Reach * Reach;
        foreach (var pickup in found)
        {
            var dx = pickup.X - unit.X;
            var dz = pickup.Z - unit.Z;
            var distance = (dx * dx) + (dz * dz);
            if (distance <= bestDistance && !(pickup.Bit is { } bit && taken(bit) == true))
            {
                best = pickup;
                bestDistance = distance;
            }
        }
        return best;
    }
}
