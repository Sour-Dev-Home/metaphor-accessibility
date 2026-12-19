using System.Globalization;
using System.Numerics;
using System.Text.Json;

namespace Metaphor.Features.Field;

/// <summary>One mechanism of <c>data/fields/mechanisms.json</c> (#2192) that waits for something or sets what another
/// waits for: a lock, switch, lift, warp or walk-in trigger. Jumps, drops and unplaced ones are left out.</summary>
/// <param name="Field">Its field, such as <c>f_0153_010</c>.</param>
/// <param name="Kind">The data's kind: <c>lock</c>, <c>switch</c>, <c>lift</c>, <c>warp</c> or <c>trigger</c>.</param>
/// <param name="Name">The thing's own name in the field's data, such as <c>door_0005</c>.</param>
/// <param name="At">Where it stands, on the field units' axes.</param>
/// <param name="Flags">The flags its function tests; whether each is wanted on or off is [NEEDS VERIFICATION].</param>
/// <param name="Items">Whether it tests a bag item.</param>
/// <param name="Quests">Whether it tests a quest's status.</param>
/// <param name="Side">Whether it asks which side of a door the player is on.</param>
/// <param name="Sets">The flags its function turns on.</param>
/// <param name="Maps">For a lift, the maps it stops at, its own among them (#2224); none for another kind.</param>
public sealed record Mechanism(
    string Field, string Kind, string Name, Vector3 At, IReadOnlyList<int> Flags, bool Items, bool Quests, bool Side,
    IReadOnlyList<int> Sets, IReadOnlyList<int>? Maps = null);

/// <summary>The released fields' mechanisms (#2223), from <c>data/fields/mechanisms.json</c>, which
/// <c>tools/Metaphor.FieldGeometry --mechanisms</c> writes by reading the field scripts' constant calls on game build
/// 548ddc95… (Steam build 18330018; docs/findings/dungeon-mechanisms-static.md). Built into the assembly; ids, flags and
/// positions only.</summary>
public sealed class FieldMechanisms
{
    /// <summary>The file's name.</summary>
    public const string FileName = "mechanisms.json";

    private const string Resource = "Metaphor.Features.Field.mechanisms.json";

    private static readonly HashSet<string> Kept = ["lock", "switch", "lift", "warp", "trigger"];

    private readonly Dictionary<int, List<Mechanism>> byMap;
    private readonly Dictionary<int, IReadOnlyList<string>> setters;

    private FieldMechanisms(Dictionary<int, List<Mechanism>> byMap, Dictionary<int, IReadOnlyList<string>> setters)
    {
        this.byMap = byMap;
        this.setters = setters;
    }

    /// <summary>No mechanisms.</summary>
    public static FieldMechanisms Empty { get; } = new([], []);

    /// <summary>The mechanisms of the field on map <paramref name="map"/>; none for a map the file doesn't list.</summary>
    public IReadOnlyList<Mechanism> OnMap(int map) => byMap.TryGetValue(map, out var list) ? list : [];

    /// <summary>Every function the file says turns <paramref name="flag"/> on, as <c>script function</c>, or
    /// <c>helper (n scripts)</c> for a shared helper; none when it lists none.</summary>
    public IReadOnlyList<string> SettersOf(int flag) => setters.TryGetValue(flag, out var list) ? list : [];

    /// <summary>The file built into the assembly; empty when it breaks the schema, with its problem handed to
    /// <paramref name="problem"/>.</summary>
    public static FieldMechanisms Shipped(Action<string> problem)
    {
        ArgumentNullException.ThrowIfNull(problem);
        using var stream = typeof(FieldMechanisms).Assembly.GetManifestResourceStream(Resource);
        if (stream is null)
        {
            problem($"{FileName}: not built in");
            return Empty;
        }
        using var reader = new StreamReader(stream);
        try
        {
            return Parse(reader.ReadToEnd());
        }
        catch (FormatException e)
        {
            problem(e.Message);
            return Empty;
        }
    }

    /// <summary>The mechanisms in <paramref name="json"/>; throws a <see cref="FormatException"/> saying what breaks
    /// the schema.</summary>
    public static FieldMechanisms Parse(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            var byMap = new Dictionary<int, List<Mechanism>>();
            foreach (var field in root.GetProperty("fields").EnumerateArray())
            {
                var name = field.GetProperty("field").GetString() ?? throw Refused("a field without a name");
                var mechanisms = new List<Mechanism>();
                foreach (var row in field.GetProperty("mechanisms").EnumerateArray())
                {
                    // One the data doesn't place can't be found: chapter 7's map 222 has a door without a position, and
                    // maps 185 and 187 a "boss" switch at the origin, taken as unplaced ([NEEDS VERIFICATION]).
                    if (Kept.Contains(row.GetProperty("kind").GetString() ?? "") &&
                        row.GetProperty("at").ValueKind != JsonValueKind.Null &&
                        Read(name, row) is var mechanism && mechanism.At != Vector3.Zero)
                    {
                        mechanisms.Add(mechanism);
                    }
                }
                foreach (var map in field.GetProperty("maps").EnumerateArray())
                {
                    if (!byMap.TryAdd(map.GetInt32(), mechanisms))
                    {
                        throw Refused($"map {map.GetInt32().ToString(CultureInfo.InvariantCulture)} is listed twice");
                    }
                }
            }
            var setters = new Dictionary<int, IReadOnlyList<string>>();
            if (root.TryGetProperty("setters", out var listed))
            {
                foreach (var flag in listed.EnumerateObject())
                {
                    setters[Flag(flag.Name)] = [.. flag.Value.EnumerateArray().Select(setter => setter.GetString() ?? "")];
                }
            }
            return new FieldMechanisms(byMap, setters);
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or
            IndexOutOfRangeException)
        {
            throw Refused(e.Message);
        }
    }

    private static Mechanism Read(string field, JsonElement row)
    {
        var at = row.GetProperty("at");
        var needs = row.GetProperty("needs");
        return new Mechanism(
            field, row.GetProperty("kind").GetString()!, row.GetProperty("name").GetString() ?? "",
            new Vector3(at[0].GetSingle(), at[1].GetSingle(), at[2].GetSingle()), Flags(needs.GetProperty("flags")),
            needs.GetProperty("items").GetArrayLength() > 0, needs.GetProperty("quests").GetArrayLength() > 0,
            needs.GetProperty("side").GetBoolean(), Flags(row.GetProperty("sets")),
            [.. row.GetProperty("maps").EnumerateArray().Select(map => map.GetInt32())]);
    }

    private static int[] Flags(JsonElement list) => [.. list.EnumerateArray().Select(flag => Flag(flag.GetString()))];

    private static int Flag(string? hex) =>
        hex is ['0', 'x', .. var digits] &&
        int.TryParse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var flag)
            ? flag
            : throw Refused($"\"{hex}\" is not a flag such as 0x2b30");

    private static FormatException Refused(string why) => new($"{FileName}: {why}");
}
