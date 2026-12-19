using System.Globalization;
using System.Numerics;
using System.Text;
using static Metaphor.FieldGeometry.GeometryJson;

namespace Metaphor.FieldGeometry;

/// <summary>A sound a placed object makes: the model's group and number, the file it came from (<c>asx</c> ambient or
/// <c>asu</c> animation), the cue id, its kind and whether it loops, where the model stands (null when a turned or
/// scaled prefab holds it), where the sound sits when the file offsets it from the model, the near and far distances,
/// and the file's mode and the animation slots it lists. A model placed twice gives two emitters.</summary>
public sealed record AmbientEmitter(int Kind, int Model, string Source, int Cue, string CueKind, bool Loops, Vector3? At,
    Vector3? Spot, float Near, float Far, int Mode, IReadOnlyList<int> Slots);

/// <summary>A crowd-chatter volume (<c>.ght</c> record <c>collision_gaya_NNN</c>): its id, centre, size, and how many
/// rows of the field's <c>.ghttbl</c> name it.</summary>
public sealed record CrowdVolume(int Id, Vector3 At, Vector3 Size, int Rows);

/// <summary>A field's fixed sound sources.</summary>
public sealed record FieldAmbience(string Field, IReadOnlyList<AmbientEmitter> Emitters, int Unplaced,
    IReadOnlyList<CrowdVolume> Crowds);

/// <summary>Fixed sound sources per field (#2196, docs/findings/field-ambient-sounds-static.md): each placed model of
/// the field's scene layout (and the prefabs it places, as <see cref="DoorPlaces"/> follows them) joined by its kind
/// and model number to <see cref="ModelSounds"/>' ambient file, and to its animation file for the cues that loop, plus
/// the crowd volumes of its <c>.ght</c>. On game build 548ddc95… (Steam build 18330018).</summary>
public static class FieldAmbienceReader
{
    /// <summary>The file's format version.</summary>
    public const int Format = 1;

    /// <summary>What the file is made by and from.</summary>
    public const string Source = "tools/Metaphor.FieldGeometry --ambient, docs/findings/field-ambient-sounds-static.md";

    /// <summary>The values the finding hasn't settled.</summary>
    public static IReadOnlyList<string> Unverified { get; } =
        ["at", "spot", "near", "far", "mode", "slots", "loops", "crowd size"];

    private const string Collision = "COMMON/field/source/layout/collision/";
    private const int TableRow = 0xcc;
    private const int TableName = 0x8c;
    private const int TableNameSize = 0x20;

    /// <summary>Each field of <paramref name="fields"/> with at least one emitter or crowd volume, read through
    /// <paramref name="read"/> (null for a file the archive hasn't).</summary>
    public static IReadOnlyList<FieldAmbience> Build(Func<string, byte[]?> read, IEnumerable<string> fields)
    {
        ArgumentNullException.ThrowIfNull(read);
        ArgumentNullException.ThrowIfNull(fields);
        var result = new List<FieldAmbience>();
        foreach (var field in fields)
        {
            var (a, b) = (int.Parse(field[2..6], CultureInfo.InvariantCulture), int.Parse(field[7..], CultureInfo.InvariantCulture));
            var placed = new List<(SceneEntry Entry, Vector3? At)>();
            Walk(DoorPlaces.ScenePath(a, b), Vector3.Zero, 0, read, placed);
            var emitters = new List<AmbientEmitter>();
            var unplaced = 0;
            foreach (var group in placed.GroupBy(p => (p.Entry.Kind, p.Entry.Model)))
            {
                var (kind, model) = group.Key;
                var sounds = Sounds(read, kind, model);
                if (sounds.Count == 0)
                {
                    continue;
                }
                foreach (var sound in sounds.GroupBy(s => (s.Source, s.Sound.Cue, s.Sound.Near, s.Sound.Far, s.Sound.Offset)))
                {
                    unplaced += group.Count(g => g.At is null);
                    var first = sound.First().Sound;
                    foreach (var one in group.Where(g => g.At is not null))
                    {
                        emitters.Add(new(kind, model, sound.Key.Source, first.Cue, AmbientCues.Kind(first.Cue),
                            AmbientCues.Loops(first.Cue), one.At,
                            first.Offset == Vector3.Zero ? null : one.At + Vector3.Transform(first.Offset, one.Entry.Rotation),
                            first.Near, first.Far, sound.Min(s => s.Sound.Mode), [.. sound.Select(s => s.Sound.Slot).Distinct().Order()]));
                    }
                }
            }
            var crowds = Crowds(read, field, a, b);
            if (emitters.Count > 0 || crowds.Count > 0 || unplaced > 0)
            {
                result.Add(new(field, [.. emitters.OrderBy(e => e.Kind).ThenBy(e => e.Model).ThenBy(e => e.Cue)
                    .ThenBy(e => e.At?.X).ThenBy(e => e.At?.Z)], unplaced, crowds));
            }
        }
        return result;
    }

    // The ambient file's rows, and the animation file's rows that loop.
    private static List<(string Source, ModelSound Sound)> Sounds(Func<string, byte[]?> read, int kind, int model)
    {
        var sounds = new List<(string, ModelSound)>();
        if (read(ModelSounds.AmbientPath(kind, model)) is { } ambient && ModelSounds.Parse(ambient) is { } rows)
        {
            sounds.AddRange(rows.Select(r => ("asx", r)));
        }
        if (read(ModelSounds.AnimationPath(kind, model)) is { } animation && ModelSounds.Parse(animation) is { } moves)
        {
            sounds.AddRange(moves.Where(r => AmbientCues.Loops(r.Cue)).Select(r => ("asu", r)));
        }
        return sounds;
    }

    // Every entry of the scene and its prefabs, with where it stands (null inside a turned or scaled scene).
    private static void Walk(string path, Vector3? offset, int depth, Func<string, byte[]?> read,
        List<(SceneEntry, Vector3?)> placed)
    {
        if (depth > DoorPlaces.MaxDepth || read(path) is not { } bytes || LayoutScene.Parse(bytes) is not { } scene)
        {
            return;
        }
        var here = scene.Placed ? offset : null;
        placed.AddRange(scene.Entries.Select(e => (e, here is { } shift ? e.At + shift : (Vector3?)null)));
        foreach (var prefab in scene.Prefabs)
        {
            if (prefab.Name.Length > 0 && !prefab.Name.Contains('/', StringComparison.Ordinal))
            {
                Walk(DoorPlaces.PrefabPath(prefab.Name), here + prefab.Offset, depth + 1, read, placed);
            }
        }
    }

    private static List<CrowdVolume> Crowds(Func<string, byte[]?> read, string field, int a, int b)
    {
        if (read($"{Collision}{field}.ght") is not { } bytes || LayoutRecords.Parse(bytes, "GCL") is not { } records)
        {
            return [];
        }
        var rows = new Dictionary<string, int>(StringComparer.Ordinal);
        if (read($"{Collision}{field}.ghttbl") is { } table && table.Length >= 0x10 && Encoding.ASCII.GetString(table, 0, 7) == "GAYATBL")
        {
            for (var at = 0x10; at + TableRow <= table.Length; at += TableRow)
            {
                var name = table.AsSpan(at + TableName, TableNameSize);
                var end = name.IndexOf((byte)0);
                var key = Encoding.ASCII.GetString(end < 0 ? name : name[..end]);
                rows[key] = rows.GetValueOrDefault(key) + 1;
            }
        }
        return [.. records.Select(r => new CrowdVolume(r.Id, r.Position, r.Extra, rows.GetValueOrDefault(r.Name)))];
    }

    /// <summary>The data as our JSON: a line per emitter and per crowd volume.</summary>
    public static string Write(IReadOnlyList<FieldAmbience> data)
    {
        ArgumentNullException.ThrowIfNull(data);
        var text = new StringBuilder();
        text.Append("{\n  \"format\": ").Append(Int(Format)).Append(",\n  \"build\": ").Append(Str(GeometryJson.Build)).Append(",\n  \"source\": ")
            .Append(Str(Source)).Append(",\n  \"unverified\": [").AppendJoin(", ", Unverified.Select(Str)).Append("],\n  \"fields\": [");
        for (var f = 0; f < data.Count; f++)
        {
            var field = data[f];
            text.Append(f == 0 ? "\n" : ",\n").Append("    {\"field\": ").Append(Str(field.Field)).Append(", \"unplaced\": ")
                .Append(Int(field.Unplaced)).Append(", \"emitters\": [");
            text.AppendJoin(",", field.Emitters.Select(Emitter));
            text.Append(field.Emitters.Count == 0 ? "]" : "\n    ]").Append(", \"crowds\": [");
            text.AppendJoin(",", field.Crowds.Select(c =>
                $"\n      {{\"id\": {Int(c.Id)}, \"at\": {Vec(c.At)}, \"size\": {Vec(c.Size)}, \"rows\": {Int(c.Rows)}}}"));
            text.Append(field.Crowds.Count == 0 ? "]}" : "\n    ]}");
        }
        text.Append(data.Count == 0 ? "]" : "\n  ]").Append("\n}\n");
        return text.ToString();
    }

    private static string Emitter(AmbientEmitter e) =>
        $"\n      {{\"model\": [{Int(e.Kind)}, {Int(e.Model)}], \"src\": {Str(e.Source)}, \"cue\": {Int(e.Cue)}, " +
        $"\"kind\": {Str(e.CueKind)}, \"loops\": {Bool(e.Loops)}, \"at\": {(e.At is { } at ? Vec(at) : "null")}, " +
        $"\"spot\": {(e.Spot is { } spot ? Vec(spot) : "null")}, \"near\": {Num(e.Near)}, \"far\": {Num(e.Far)}, " +
        $"\"mode\": {Int(e.Mode)}, \"slots\": [{string.Join(", ", e.Slots.Select(Int))}]}}";
}
