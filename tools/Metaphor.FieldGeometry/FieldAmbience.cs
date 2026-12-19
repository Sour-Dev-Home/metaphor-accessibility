using System.Buffers.Binary;
using System.Globalization;
using System.Numerics;
using System.Text;
using Metaphor.Core.Navigation;
using static Metaphor.FieldGeometry.GeometryJson;

namespace Metaphor.FieldGeometry;

/// <summary>A sound a placed object makes: the model's group and number, the file it came from (<c>asx</c> ambient or
/// <c>asu</c> animation), the cue id, its kind and whether it loops, where the model stands (null when a turned or
/// scaled prefab holds it), where the sound sits when the file offsets it from the model, the near and far distances,
/// and the file's mode and the animation slots it lists. A model placed twice gives two emitters. <paramref name="From"/>
/// is what placed the model: <c>scene</c> (the scene layout), <c>obj</c> or <c>gmk</c> (a record of that layout file,
/// whose raw type names the model).</summary>
public sealed record AmbientEmitter(int Kind, int Model, string Source, int Cue, string CueKind, bool Loops, Vector3? At,
    Vector3? Spot, float Near, float Far, int Mode, IReadOnlyList<int> Slots, string From = FieldAmbienceReader.Scene);

/// <summary>A crowd-chatter volume (<c>.ght</c> record <c>collision_gaya_NNN</c>): its id, centre, size, how many
/// rows of the field's <c>.ghttbl</c> name it, and the flag ids those rows list.</summary>
public sealed record CrowdVolume(int Id, Vector3 At, Vector3 Size, int Rows, IReadOnlyList<int> Flags);

/// <summary>A field's fixed sound sources and its ambience bed (null when the bed table has no row for it).</summary>
public sealed record FieldAmbience(string Field, IReadOnlyList<AmbientEmitter> Emitters, int Unplaced,
    IReadOnlyList<CrowdVolume> Crowds, AmbienceBed? Bed = null);

/// <summary>Fixed sound sources per field (#2196, docs/findings/field-ambient-sounds-static.md): each placed model of
/// the field's scene layout (and the prefabs it places, as <see cref="DoorPlaces"/> follows them) joined by its kind
/// and model number to <see cref="ModelSounds"/>' ambient file, and to its animation file for the cues that loop, plus
/// the crowd volumes of its <c>.ght</c>. The field's <c>.obj</c> and <c>.gmk</c> records join the same way, their raw
/// type read as the model's group (low <c>u16</c>) and number (high <c>u16</c>), as
/// docs/findings/world-model-objects-classified-static.md found (#2261). Each field also gets its ambience bed from
/// <see cref="AmbienceBeds"/>. On game build 548ddc95… (Steam build 18330018).</summary>
public static class FieldAmbienceReader
{
    /// <summary>The file's format version.</summary>
    public const int Format = 2;

    /// <summary>An emitter placed by the scene layout.</summary>
    public const string Scene = "scene";

    /// <summary>What the file is made by and from.</summary>
    public const string Source = "tools/Metaphor.FieldGeometry --ambient, docs/findings/field-ambient-sounds-static.md";

    /// <summary>The values the finding hasn't settled.</summary>
    public static IReadOnlyList<string> Unverified { get; } =
        ["at", "spot", "near", "far", "mode", "slots", "loops", "crowd size", "crowd flags", "bed flag", "bed kind"];

    private const string Collision = "COMMON/field/source/layout/collision/";
    private const int TableRow = 0xcc;
    private const int TableName = 0x8c;
    private const int TableNameSize = 0x20;
    private const int TableFlags = 0x14;
    private const int TableFlagCount = 14;

    /// <summary>Each field of <paramref name="fields"/> with at least one emitter or crowd volume, read through
    /// <paramref name="read"/> (null for a file the archive hasn't).</summary>
    public static IReadOnlyList<FieldAmbience> Build(Func<string, byte[]?> read, IEnumerable<string> fields)
    {
        ArgumentNullException.ThrowIfNull(read);
        ArgumentNullException.ThrowIfNull(fields);
        var beds = read(AmbienceBeds.Path) is { } bedBytes ? AmbienceBeds.Parse(bedBytes) : null;
        var maps = read(NavMapFiles.ArchivePath) is { } mapBytes ? NavMapFiles.Parse(mapBytes) : null;
        var result = new List<FieldAmbience>();
        foreach (var field in fields)
        {
            var (a, b) = (int.Parse(field[2..6], CultureInfo.InvariantCulture), int.Parse(field[7..], CultureInfo.InvariantCulture));
            var placed = new List<Placement>();
            Walk(DoorPlaces.ScenePath(a, b), Vector3.Zero, 0, read, placed);
            Records(read, a, b, placed);
            var emitters = new List<AmbientEmitter>();
            var unplaced = 0;
            foreach (var group in placed.GroupBy(p => (p.Kind, p.Model, p.From)))
            {
                var (kind, model, from) = group.Key;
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
                            first.Offset == Vector3.Zero ? null : one.At + Vector3.Transform(first.Offset, one.Rotation),
                            first.Near, first.Far, sound.Min(s => s.Sound.Mode), [.. sound.Select(s => s.Sound.Slot).Distinct().Order()], from));
                    }
                }
            }
            var crowds = Crowds(read, field);
            var bed = beds?.For(field, maps is null ? [] : Enumerable.Range(0, maps.Count).Where(m => maps.FileOf(m) == (a, b)));
            if (emitters.Count > 0 || crowds.Count > 0 || unplaced > 0 || bed is not null)
            {
                result.Add(new(field, [.. emitters.OrderBy(e => e.Kind).ThenBy(e => e.Model).ThenBy(e => e.Cue)
                    .ThenBy(e => e.From, StringComparer.Ordinal).ThenBy(e => e.At?.X).ThenBy(e => e.At?.Z)], unplaced, crowds, bed));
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

    // A placed model: its group and number, where it stands (null inside a turned or scaled scene), its turn, and
    // what placed it.
    private sealed record Placement(int Kind, int Model, Vector3? At, Quaternion Rotation, string From);

    // The field's .obj and .gmk records, their raw type split into the model's group and number. The record's turn,
    // in degrees at +0x50, is read as pitch, yaw and roll [NEEDS VERIFICATION].
    private static void Records(Func<string, byte[]?> read, int a, int b, List<Placement> placed)
    {
        foreach (var (from, magic, path) in new[] { ("obj", "OBJ", InteractablesBuilder.ObjectPath(a, b)), ("gmk", "GMK", InteractablesBuilder.GimmickPath(a, b)) })
        {
            if (read(path) is { } bytes && LayoutRecords.Parse(bytes, magic) is { } records)
            {
                placed.AddRange(records.Select(r => new Placement(r.Raw & 0xffff, (r.Raw >> 16) & 0xffff, r.Position,
                    Quaternion.CreateFromYawPitchRoll(Radians(r.Rotation.Y), Radians(r.Rotation.X), Radians(r.Rotation.Z)), from)));
            }
        }
    }

    private static float Radians(float degrees) => degrees * MathF.PI / 180f;

    // Every entry of the scene and its prefabs, with where it stands (null inside a turned or scaled scene).
    private static void Walk(string path, Vector3? offset, int depth, Func<string, byte[]?> read, List<Placement> placed)
    {
        if (depth > DoorPlaces.MaxDepth || read(path) is not { } bytes || LayoutScene.Parse(bytes) is not { } scene)
        {
            return;
        }
        var here = scene.Placed ? offset : null;
        placed.AddRange(scene.Entries.Select(e => new Placement(e.Kind, e.Model, here is { } shift ? e.At + shift : null, e.Rotation, Scene)));
        foreach (var prefab in scene.Prefabs)
        {
            if (prefab.Name.Length > 0 && !prefab.Name.Contains('/', StringComparison.Ordinal))
            {
                Walk(DoorPlaces.PrefabPath(prefab.Name), here + prefab.Offset, depth + 1, read, placed);
            }
        }
    }

    private static List<CrowdVolume> Crowds(Func<string, byte[]?> read, string field)
    {
        if (read($"{Collision}{field}.ght") is not { } bytes || LayoutRecords.Parse(bytes, "GCL") is not { } records)
        {
            return [];
        }
        var rows = new Dictionary<string, int>(StringComparer.Ordinal);
        var flags = new Dictionary<string, SortedSet<int>>(StringComparer.Ordinal);
        if (read($"{Collision}{field}.ghttbl") is { } table && table.Length >= 0x10 && Encoding.ASCII.GetString(table, 0, 7) == "GAYATBL")
        {
            for (var at = 0x10; at + TableRow <= table.Length; at += TableRow)
            {
                var name = table.AsSpan(at + TableName, TableNameSize);
                var end = name.IndexOf((byte)0);
                var key = Encoding.ASCII.GetString(end < 0 ? name : name[..end]);
                rows[key] = rows.GetValueOrDefault(key) + 1;
                var set = flags.TryGetValue(key, out var known) ? known : flags[key] = [];
                for (var f = 0; f < TableFlagCount; f++)
                {
                    var flag = BinaryPrimitives.ReadUInt16LittleEndian(table.AsSpan(at + TableFlags + (f * 2)));
                    if (flag != ushort.MaxValue)
                    {
                        set.Add(flag);
                    }
                }
            }
        }
        return [.. records.Select(r => new CrowdVolume(r.Id, r.Position, r.Extra, rows.GetValueOrDefault(r.Name),
            flags.TryGetValue(r.Name, out var set) ? [.. set] : []))];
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
                .Append(Int(field.Unplaced)).Append(", \"bed\": ").Append(Bed(field.Bed)).Append(", \"emitters\": [");
            text.AppendJoin(",", field.Emitters.Select(Emitter));
            text.Append(field.Emitters.Count == 0 ? "]" : "\n    ]").Append(", \"crowds\": [");
            text.AppendJoin(",", field.Crowds.Select(c =>
                $"\n      {{\"id\": {Int(c.Id)}, \"at\": {Vec(c.At)}, \"size\": {Vec(c.Size)}, \"rows\": {Int(c.Rows)}, " +
                $"\"flags\": [{string.Join(", ", c.Flags.Select(Int))}]}}"));
            text.Append(field.Crowds.Count == 0 ? "]}" : "\n    ]}");
        }
        text.Append(data.Count == 0 ? "]" : "\n  ]").Append("\n}\n");
        return text.ToString();
    }

    private static string Bed(AmbienceBed? bed) => bed is null ? "null" :
        $"{{\"key\": {Str(bed.Key)}, \"reverb\": {Str(bed.Reverb)}, \"open_air\": {Bool(bed.Cues.Count > 0 && bed.Cues.All(c => AmbienceBeds.OpenAir(c.Kind)))}, " +
        $"\"cues\": [{string.Join(", ", bed.Cues.Select(c => $"{{\"flag\": {(c.Flag is { } flag ? Int(flag) : "null")}, \"cue\": {Int(c.Cue)}, \"kind\": {Str(c.Kind)}}}"))}]}}";

    private static string Emitter(AmbientEmitter e) =>
        $"\n      {{\"model\": [{Int(e.Kind)}, {Int(e.Model)}], \"from\": {Str(e.From)}, \"src\": {Str(e.Source)}, \"cue\": {Int(e.Cue)}, " +
        $"\"kind\": {Str(e.CueKind)}, \"loops\": {Bool(e.Loops)}, \"at\": {(e.At is { } at ? Vec(at) : "null")}, " +
        $"\"spot\": {(e.Spot is { } spot ? Vec(spot) : "null")}, \"near\": {Num(e.Near)}, \"far\": {Num(e.Far)}, " +
        $"\"mode\": {Int(e.Mode)}, \"slots\": [{string.Join(", ", e.Slots.Select(Int))}]}}";
}
