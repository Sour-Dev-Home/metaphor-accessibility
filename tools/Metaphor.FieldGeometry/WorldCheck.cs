using System.Globalization;
using System.Text.Json;

namespace Metaphor.FieldGeometry;

/// <summary>One thing the world model's files disagree on: the field, the check's name and what it found.</summary>
public sealed record Disagreement(string Field, string Check, string Detail)
{
    /// <summary>The line the check file and the on-demand run print.</summary>
    public override string ToString() => $"{Field} {Check}: {Detail}";
}

/// <summary>Checks the world model's files (#1869 items 3a and 3b, docs/findings/world-model-checks-static.md) against
/// each other: (a) every exit leads to a map in the index whose field has the arrival point it names, objects stand on
/// walkable ground, and nothing is listed twice; (b) the sources agree: a door has both a place in the scene layout and
/// a map its script loads, and a field an exit leads to has a way back. Reads only the JSON, never the archive.</summary>
public static class WorldCheck
{
    /// <summary>An exit to a map id the index doesn't have.</summary>
    public const string NoMap = "exit-no-map";

    /// <summary>An exit to a map whose field failed, so the model has nothing there.</summary>
    public const string FailedMap = "exit-failed-map";

    /// <summary>An exit naming an arrival point its target field doesn't have.</summary>
    public const string NoArrival = "exit-no-arrival";

    /// <summary>Objects of a kind that should stand on the ground but have no walkable area near.</summary>
    public const string OffGround = "off-ground";

    /// <summary>The same object or exit twice, two arrivals at one place, or a map id two fields claim.</summary>
    public const string Duplicate = "duplicate";

    /// <summary>A door the scene layout places but whose script loads no map, or the other way round.</summary>
    public const string DoorHalf = "door-half";

    /// <summary>An exit to a field with no exit back.</summary>
    public const string OneWay = "one-way";

    /// <summary>A field the caller named that the model has no file for.</summary>
    public const string NoFile = "no-file";

    /// <summary>The kinds an off-ground count looks at: the ones the player walks up to.</summary>
    public static IReadOnlySet<string> GroundKinds { get; } = new HashSet<string>(StringComparer.Ordinal)
    {
        PlacedObjects.Npc, PlacedObjects.Chest, PlacedObjects.Gather, PlacedObjects.Examine,
    };

    // An exit: the list it is in (volumes or doors), its name, destination and place (its "at" as written, "" when none).
    private sealed record Exit(string List, string Name, int Map, int Position, string At);

    private sealed record Field(string Name, IReadOnlyList<int> Maps, int Cells, int Arrivals, IReadOnlyList<Exit> Exits,
        IReadOnlyList<(string Kind, string Source, string Name, string At, bool Ground)> Objects,
        IReadOnlyList<(string Name, bool Placed, bool Leads)> Doors, IReadOnlyList<(int Index, string At)> Places);

    /// <summary>The disagreements of the fields named by <paramref name="fields"/> (every field when null), with
    /// <paramref name="index"/> the index's JSON and <paramref name="read"/> a field's file JSON by name (null when the
    /// model has no file for it). Sorted by field, check and detail.</summary>
    public static IReadOnlyList<Disagreement> Run(string index, Func<string, string?> read,
        IEnumerable<string>? fields = null)
    {
        ArgumentNullException.ThrowIfNull(index);
        ArgumentNullException.ThrowIfNull(read);
        var maps = new Dictionary<int, (string? Field, string Status)>();
        using (var document = JsonDocument.Parse(index))
        {
            foreach (var m in document.RootElement.GetProperty("maps").EnumerateArray())
            {
                maps[m.GetProperty("map").GetInt32()] = (m.GetProperty("field").GetString(),
                    m.GetProperty("status").GetString() ?? "");
            }
        }
        var cache = new Dictionary<string, Field?>(StringComparer.Ordinal);
        Field? Load(string name)
        {
            if (!cache.TryGetValue(name, out var field))
            {
                cache[name] = field = read(name) is { } json ? Parse(json) : null;
            }
            return field;
        }

        var names = fields?.ToList() ?? [.. maps.Values.Where(m => WorldModel.HasFile(m.Status)).Select(m => m.Field)
            .OfType<string>().Distinct(StringComparer.Ordinal)];
        var found = new List<Disagreement>();
        foreach (var name in names.Distinct(StringComparer.Ordinal))
        {
            if (Load(name) is not { } field)
            {
                // A named field with no file (a stale or mistyped name) would otherwise drop out of the check unseen.
                found.Add(new(name, NoFile, "the model has no file for it"));
                continue;
            }
            foreach (var exit in field.Exits)
            {
                if (!maps.TryGetValue(exit.Map, out var target))
                {
                    found.Add(new(name, NoMap, $"{exit.Name} to map {Int(exit.Map)}"));
                }
                else if (target.Field is not { } targetName || Load(targetName) is not { } to)
                {
                    found.Add(new(name, FailedMap, $"{exit.Name} to map {Int(exit.Map)} ({target.Field ?? "no field"})"));
                }
                else
                {
                    if (exit.Position < 0 || exit.Position >= to.Arrivals)
                    {
                        found.Add(new(name, NoArrival,
                            $"{exit.Name} to map {Int(exit.Map)} arrival {Int(exit.Position)} of {Int(to.Arrivals)}"));
                    }
                    // An exit into its own field is its own way back.
                    if (!to.Exits.Any(e => field.Maps.Contains(e.Map)))
                    {
                        found.Add(new(name, OneWay, $"{exit.Name} to {to.Name}, which has no exit back"));
                    }
                }
            }
            if (field.Cells > 0)
            {
                foreach (var group in field.Objects.Where(o => !o.Ground && GroundKinds.Contains(o.Kind))
                    .GroupBy(o => o.Kind).OrderBy(g => g.Key, StringComparer.Ordinal))
                {
                    var all = field.Objects.Count(o => o.Kind == group.Key);
                    found.Add(new(name, OffGround, $"{Int(group.Count())} of {Int(all)} {group.Key}"));
                }
            }
            foreach (var twice in field.Objects.GroupBy(o => (o.Kind, o.Source, o.Name, o.At)).Where(g => g.Count() > 1))
            {
                found.Add(new(name, Duplicate, $"{twice.Key.Kind} {twice.Key.Name} at {twice.Key.At} x{Int(twice.Count())}"));
            }
            // The same exit twice: in the same list, of one name, at one place, to one arrival.
            foreach (var twice in field.Exits.GroupBy(e => e).Where(g => g.Count() > 1))
            {
                var e = twice.Key;
                // "volume" or "door", from its list's name.
                found.Add(new(name, Duplicate, $"exit {e.List[..^1]} {e.Name} at {e.At} to map {Int(e.Map)} " +
                    $"arrival {Int(e.Position)} x{Int(twice.Count())}"));
            }
            foreach (var place in field.Places.GroupBy(p => p.At).Where(g => g.Count() > 1))
            {
                found.Add(new(name, Duplicate,
                    $"arrivals {string.Join(", ", place.Select(p => Int(p.Index)))} at {place.Key}"));
            }
            foreach (var door in field.Doors.Where(d => d.Placed != d.Leads))
            {
                found.Add(new(name, DoorHalf, door.Placed ? $"{door.Name} placed, loads no map" : $"{door.Name} loads a map, not placed"));
            }
        }
        // A map id two field files claim.
        foreach (var twice in names.Select(Load).OfType<Field>().SelectMany(f => f.Maps.Select(m => (Map: m, f.Name)))
            .GroupBy(x => x.Map).Where(g => g.Count() > 1))
        {
            found.Add(new(twice.First().Name, Duplicate,
                $"map {Int(twice.Key)} in {string.Join(", ", twice.Select(x => x.Name).Order(StringComparer.Ordinal))}"));
        }
        return [.. found.OrderBy(d => d.Field, StringComparer.Ordinal).ThenBy(d => d.Check, StringComparer.Ordinal)
            .ThenBy(d => d.Detail, StringComparer.Ordinal)];
    }

    /// <summary>The count of each object kind over <paramref name="fieldJsons"/>, by kind and source, in order.</summary>
    public static IReadOnlyList<(string Kind, string Source, int Count)> Counts(IEnumerable<string> fieldJsons)
    {
        ArgumentNullException.ThrowIfNull(fieldJsons);
        return [.. fieldJsons.Select(Parse).SelectMany(f => f.Objects).GroupBy(o => (o.Kind, o.Source))
            .OrderBy(g => g.Key.Kind, StringComparer.Ordinal).ThenBy(g => g.Key.Source, StringComparer.Ordinal)
            .Select(g => (g.Key.Kind, g.Key.Source, g.Count()))];
    }

    private static Field Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        var f = document.RootElement.GetProperty("fields")[0];
        var name = f.GetProperty("field").GetString() ?? "";
        var exits = new List<Exit>();
        foreach (var (list, label) in new[] { ("volumes", "name"), ("doors", "name") })
        {
            foreach (var item in Items(f, list))
            {
                if (item.GetProperty("to") is { ValueKind: JsonValueKind.Object } to)
                {
                    exits.Add(new(list, item.GetProperty(label).GetString() ?? "", to.GetProperty("map").GetInt32(),
                        to.GetProperty("position").GetInt32(), At(item)));
                }
            }
        }
        var objects = Items(f, "objects").Select(o => (o.GetProperty("kind").GetString() ?? "",
            o.GetProperty("source").GetString() ?? "", o.GetProperty("name").GetString() ?? "",
            o.GetProperty("at").GetRawText(), o.GetProperty("area").ValueKind == JsonValueKind.Number)).ToList();
        var doors = Items(f, "doors").Select(d => (d.GetProperty("name").GetString() ?? "",
            d.GetProperty("at").ValueKind == JsonValueKind.Array, d.GetProperty("to").ValueKind == JsonValueKind.Object))
            .ToList();
        return new(name, [.. f.GetProperty("maps").EnumerateArray().Select(m => m.GetInt32())],
            f.GetProperty("nav").GetProperty("cells").GetInt32(), Items(f, "arrivals").Count(), exits, objects, doors,
            [.. Items(f, "arrivals").Where(a => At(a).Length > 0)
                .Select(a => (a.GetProperty("index").GetInt32(), At(a)))]);
    }

    // An item's place as its file writes it, or "" when it has none.
    private static string At(JsonElement item) =>
        item.TryGetProperty("at", out var at) && at.ValueKind == JsonValueKind.Array ? at.GetRawText() : "";

    private static IEnumerable<JsonElement> Items(JsonElement field, string name) =>
        field.TryGetProperty(name, out var list) && list.ValueKind == JsonValueKind.Array
            ? [.. list.EnumerateArray().Select(e => e.Clone())]
            : [];

    private static string Int(int value) => value.ToString(CultureInfo.InvariantCulture);
}
