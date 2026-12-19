using System.Text.Json;

namespace Metaphor.Features.Field;

/// <summary>The loud looping sounds a field places, by field: the looping fire and water emitters of
/// <c>data/fields/ambient/ambient.json</c> (format 2, #2196, docs/findings/field-ambient-sounds-static.md) where the
/// file gives them a position (<c>at</c>). Other kinds (machinery, cooking, a ship, magic) and one-shots are left out:
/// fire and water are the kinds a player can tell by ear. That an emitter sounds where <c>at</c> says, and how far it
/// carries, are [NEEDS VERIFICATION] (#2196's by-ear check). Data from game build 548ddc95… (Steam build
/// 18330018).</summary>
public sealed class SoundEmitters
{
    /// <summary>The ambient file's name, for problems.</summary>
    public const string FileName = "ambient.json";

    /// <summary>The kinds kept, as <c>tools/Metaphor.FieldGeometry</c>'s <c>AmbientCues</c> names them.</summary>
    public static IReadOnlyList<string> Loud { get; } = ["fire", "water"];

    private const string Resource = "Metaphor.Features.Field.ambient.json";

    private readonly Dictionary<string, List<(string Kind, float X, float Z)>> byField;

    private SoundEmitters(Dictionary<string, List<(string Kind, float X, float Z)>> byField) => this.byField = byField;

    /// <summary>No emitters.</summary>
    public static SoundEmitters Empty { get; } = new(new(StringComparer.Ordinal));

    /// <summary>The kinds of the emitters kept, each once.</summary>
    public IReadOnlyList<string> Kinds => [.. byField.Values.SelectMany(list => list.Select(e => e.Kind)).Distinct()];

    /// <summary>"the fire" or "the water": the kind of the nearest kept emitter on field <paramref name="field"/>
    /// within <paramref name="reach"/> game units of <paramref name="x"/>, <paramref name="z"/> across the ground, or
    /// null when there is none.</summary>
    public string? Near(string field, float x, float z, float reach)
    {
        // MinBy of an empty run of value tuples throws, so the in-reach ones are counted first.
        var near = byField.TryGetValue(field, out var list) ? list.Where(e => Ground(e.X, e.Z, x, z) <= reach * reach).ToList() : [];
        return near.Count == 0 ? null : "the " + near.MinBy(e => Ground(e.X, e.Z, x, z)).Kind;
    }

    /// <summary>The file built into the mod, or <see cref="Empty"/> with the reason told to <paramref name="problem"/>.
    /// </summary>
    public static SoundEmitters Shipped(Action<string> problem)
    {
        ArgumentNullException.ThrowIfNull(problem);
        using var stream = typeof(SoundEmitters).Assembly.GetManifestResourceStream(Resource);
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

    /// <summary>The kept emitters of <paramref name="json"/>; throws <see cref="FormatException"/> for a file that
    /// isn't format 2 or breaks its shape.</summary>
    public static SoundEmitters Parse(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.GetProperty("format").GetInt32() != 2)
            {
                throw Refused("format must be 2");
            }
            var byField = new Dictionary<string, List<(string Kind, float X, float Z)>>(StringComparer.Ordinal);
            foreach (var field in root.GetProperty("fields").EnumerateArray())
            {
                var name = field.GetProperty("field").GetString() ?? throw Refused("a field with no name");
                foreach (var emitter in field.GetProperty("emitters").EnumerateArray())
                {
                    var kind = emitter.GetProperty("kind").GetString();
                    var at = emitter.GetProperty("at");
                    if (at.ValueKind != JsonValueKind.Null && at.GetArrayLength() != 3)
                    {
                        throw Refused($"{name}: an emitter's \"at\" must be three numbers or null");
                    }
                    if (!emitter.GetProperty("loops").GetBoolean() || at.ValueKind == JsonValueKind.Null || !Loud.Contains(kind))
                    {
                        continue;
                    }
                    if (!byField.TryGetValue(name, out var list))
                    {
                        byField[name] = list = [];
                    }
                    list.Add((kind!, at[0].GetSingle(), at[2].GetSingle()));
                }
            }
            return new(byField);
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            throw Refused(e.Message);
        }
    }

    private static float Ground(float ax, float az, float bx, float bz) => ((ax - bx) * (ax - bx)) + ((az - bz) * (az - bz));

    private static FormatException Refused(string why) => new($"{FileName}: {why}");
}
